using System.Collections.Concurrent;
using System.Globalization;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Logistica;

/// <summary>Ajustes de logística y del simulador. Se guardan en la tabla configuracion y los cambia administración.</summary>
public sealed record OpcionesLogistica(
    bool SimuladorActivo,
    int IntervaloSeg,
    double VelocidadSimuladaKmh,
    double Aceleracion,
    double DesvioMaxKm,
    double VelocidadMediaKmh,
    int MinutosPorParada)
{
    public static async Task<OpcionesLogistica> LeerAsync(AmasonContext bd, CancellationToken ct = default)
    {
        var v = await bd.Configuracion.AsNoTracking()
            .Where(c => c.Clave.StartsWith("simulador_") || c.Clave == "desvio_max_km" || c.Clave == "velocidad_media_kmh" || c.Clave == "minutos_por_parada")
            .ToDictionaryAsync(c => c.Clave, c => c.Valor, ct);
        double Num(string clave, double porDefecto, double min, double max) =>
            v.TryGetValue(clave, out var s) && double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var n)
                ? Math.Clamp(n, min, max) : porDefecto;
        return new OpcionesLogistica(
            v.GetValueOrDefault("simulador_activo") is "true" or "1",
            (int)Num("simulador_intervalo_seg", 5, 1, 60),
            Num("simulador_velocidad_kmh", 30, 5, 120),
            Num("simulador_aceleracion", 10, 1, 100),
            Num("desvio_max_km", 2, 0.1, 50),
            Num("velocidad_media_kmh", 25, 5, 120),
            (int)Num("minutos_por_parada", 5, 0, 60));
    }
}

/// <summary>Estado en memoria del seguimiento: lo que no tiene sitio en la base de datos y se puede reconstruir.</summary>
public sealed class EstadoSeguimiento
{
    /// <summary>Km recorridos de cada ruta.</summary>
    public ConcurrentDictionary<int, double> Progreso { get; } = new();
    /// <summary>Rutas desviadas con aviso ya enviado, para no repetirlo en cada posición.</summary>
    public ConcurrentDictionary<int, bool> Avisada { get; } = new();
    public ConcurrentDictionary<int, DateTime> UltimaEstimacion { get; } = new();
    public ConcurrentDictionary<int, DesvioSimulado> DesvioForzado { get; } = new();
}

/// <summary>
/// Guarda las posiciones de las furgonetas, vengan del simulador o de un dispositivo real, y con cada una
/// comprueba si se ha salido de la ruta y recalcula la hora estimada de sus paquetes.
/// </summary>
public sealed class ServicioPosiciones(AmasonContext bd, EstadoSeguimiento estado)
{
    public async Task RegistrarAsync(Ruta ruta, double lat, double lng, bool simulada, OpcionesLogistica op, CancellationToken ct = default)
    {
        var ahora = DateTime.Now;
        bd.PosicionVehiculo.Add(new PosicionVehiculo
        {
            IdVehiculo = ruta.IdVehiculo, IdRuta = ruta.IdRuta, FechaHora = ahora,
            Latitud = Math.Round((decimal)lat, 6), Longitud = Math.Round((decimal)lng, 6), Simulada = simulada,
        });

        if (Recorrido.DesdeJson(ruta.RecorridoPrevisto) is { } rec)
        {
            var progreso = estado.Progreso.GetValueOrDefault(ruta.IdRuta);
            var (km, distancia) = rec.Proyectar(lat, lng, Math.Max(0, progreso - 0.5));
            if (distancia <= op.DesvioMaxKm)
            {
                // De vuelta en la ruta: avanza y se podrá volver a avisar
                if (!simulada) estado.Progreso[ruta.IdRuta] = Math.Max(progreso, km);
                estado.Avisada.TryRemove(ruta.IdRuta, out _);
            }
            else if (estado.Avisada.TryAdd(ruta.IdRuta, true))
            {
                await AvisarDesvioAsync(ruta, distancia, ct);
            }
            // El mapa recibe muestras intermedias sin reescribir todos los paquetes cada segundo.
            if (!simulada || ahora - estado.UltimaEstimacion.GetValueOrDefault(ruta.IdRuta) >= TimeSpan.FromSeconds(op.IntervaloSeg))
            {
                await EstimarHorasAsync(ruta.IdRuta, rec, estado.Progreso.GetValueOrDefault(ruta.IdRuta), ahora, op, ct);
                if (simulada) estado.UltimaEstimacion[ruta.IdRuta] = ahora;
            }
        }
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Avisa al departamento de las alertas de reparto (configuracion "departamento_alertas_reparto"; logística).</summary>
    private async Task AvisarDesvioAsync(Ruta ruta, double distancia, CancellationToken ct)
    {
        var datos = await bd.Ruta.AsNoTracking().Where(r => r.IdRuta == ruta.IdRuta)
            .Select(r => new { r.IdVehiculoNavigation.Matricula, r.IdRepartidorNavigation.IdUsuarioNavigation.Nombre })
            .FirstAsync(ct);
        var departamento = await bd.Departamento
            .Where(d => bd.Configuracion.Any(c => c.Clave == "departamento_alertas_reparto" && c.Valor == d.Nombre))
            .Select(d => (int?)d.IdDepartamento).FirstOrDefaultAsync(ct);
        if (departamento is null) return;
        bd.Alerta.Add(new Alerta
        {
            IdDepartamento = departamento, Tipo = "desvio_ruta", Fecha = DateTime.Now,
            Mensaje = $"La furgoneta {datos.Matricula} (ruta {ruta.IdRuta}, {datos.Nombre}) se ha salido {distancia.ToString("0.0", new CultureInfo("es-ES"))} km de su ruta.",
        });
    }

    /// <summary>
    /// Hora estimada de cada paquete pendiente: lo que falta hasta su parada a la velocidad media,
    /// más el tiempo de las paradas anteriores. La parada de un paquete es el punto "orden_ruta" del recorrido.
    /// </summary>
    private async Task EstimarHorasAsync(int idRuta, Recorrido rec, double progreso, DateTime ahora, OpcionesLogistica op, CancellationToken ct)
    {
        var pendientes = await bd.Paquete
            .Where(p => p.IdRuta == idRuta && p.Estado == "en_reparto" && p.OrdenRuta != null)
            .OrderBy(p => p.OrdenRuta).ToListAsync(ct);
        var paradasAntes = 0;
        foreach (var p in pendientes)
        {
            // Si ya ha pasado por su parada y sigue sin entregar, la hora es ahora: no se deja una hora pasada
            var falta = Math.Max(0, rec.KmHastaParada(p.OrdenRuta!.Value) - progreso);
            var minutos = falta / op.VelocidadMediaKmh * 60 + paradasAntes * op.MinutosPorParada;
            p.HoraEstimada = TimeOnly.FromDateTime(ahora.AddMinutes(minutos));
            paradasAntes++;
        }
    }
}
