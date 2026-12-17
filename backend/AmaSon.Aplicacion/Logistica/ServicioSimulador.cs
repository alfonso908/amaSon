using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Logistica;

public sealed record EstadoSimulador(bool Activo, int IntervaloSeg, double VelocidadKmh, double Aceleracion, double DesvioMaxKm);

/// <summary>
/// Simulador de furgonetas: mueve por su recorrido previsto las rutas de hoy que están en curso y guarda
/// cada posición como simulada. Usa el mismo camino que usará un dispositivo real (ServicioPosiciones),
/// así que avisos y horas estimadas se comportan igual con datos de verdad.
/// </summary>
public sealed class ServicioSimulador(AmasonContext bd, EstadoSeguimiento estado, ServicioPosiciones posiciones)
{
    /// <summary>Posiciones que pasa fuera de la ruta una furgoneta cuando se fuerza un desvío.</summary>
    public const int PosicionesDesviadas = 6;
    /// <summary>Unos 3,4 km hacia el este en Madrid: más que el desvío permitido por defecto.</summary>
    private const double DesplazamientoDesvio = 0.04;

    public async Task<EstadoSimulador> EstadoAsync(CancellationToken ct = default)
    {
        var op = await OpcionesLogistica.LeerAsync(bd, ct);
        return new EstadoSimulador(op.SimuladorActivo, op.IntervaloSeg, op.VelocidadSimuladaKmh, op.Aceleracion, op.DesvioMaxKm);
    }

    /// <summary>Un paso del simulador. Lo llama el servicio en segundo plano cada "simulador_intervalo_seg".</summary>
    public async Task<int> AvanzarAsync(CancellationToken ct = default)
    {
        var op = await OpcionesLogistica.LeerAsync(bd, ct);
        if (!op.SimuladorActivo) return 0;
        var hoy = DateOnly.FromDateTime(DateTime.Now);
        var rutas = await bd.Ruta.Where(r => r.Fecha == hoy && r.Estado == "en_curso" && r.RecorridoPrevisto != null).ToListAsync(ct);
        var avance = op.VelocidadSimuladaKmh * op.Aceleracion * op.IntervaloSeg / 3600;
        var movidas = 0;
        foreach (var ruta in rutas)
        {
            if (Recorrido.DesdeJson(ruta.RecorridoPrevisto) is not { } rec) continue;
            var progreso = await ProgresoAsync(ruta, rec, ct);
            if (progreso >= rec.LongitudKm) continue;   // ha vuelto al almacén: espera a que se cierre la ruta

            progreso = Math.Min(rec.LongitudKm, progreso + avance);
            estado.Progreso[ruta.IdRuta] = progreso;
            var (lat, lng) = rec.PuntoEn(progreso);
            if (estado.DesvioForzado.TryGetValue(ruta.IdRuta, out var quedan) && quedan > 0)
            {
                lng += DesplazamientoDesvio;
                estado.DesvioForzado[ruta.IdRuta] = quedan - 1;
            }
            await posiciones.RegistrarAsync(ruta, lat, lng, simulada: true, op, ct);
            movidas++;
        }
        return movidas;
    }

    public async Task ActivarAsync(bool activo, int idUsuario, CancellationToken ct = default)
    {
        var fila = await bd.Configuracion.FirstOrDefaultAsync(c => c.Clave == "simulador_activo", ct);
        if (fila is null)
            bd.Configuracion.Add(fila = new Configuracion { Clave = "simulador_activo", Descripcion = "Si el simulador de furgonetas está en marcha" });
        fila.Valor = activo ? "true" : "false";
        fila.ModificadoPor = idUsuario;
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Saca la furgoneta de su ruta unas cuantas posiciones, para probar el aviso de desvío.</summary>
    public async Task ForzarDesvioAsync(int idRuta, CancellationToken ct = default)
    {
        await RutaEnCursoAsync(idRuta, ct);
        estado.DesvioForzado[idRuta] = PosicionesDesviadas;
    }

    /// <summary>Vuelve a poner la furgoneta en la salida.</summary>
    public async Task ReiniciarAsync(int idRuta, CancellationToken ct = default)
    {
        await RutaEnCursoAsync(idRuta, ct);
        estado.Progreso[idRuta] = 0;
        estado.DesvioForzado.TryRemove(idRuta, out _);
        estado.Avisada.TryRemove(idRuta, out _);
    }

    private async Task RutaEnCursoAsync(int idRuta, CancellationToken ct)
    {
        var ruta = await bd.Ruta.AsNoTracking().FirstOrDefaultAsync(r => r.IdRuta == idRuta, ct)
                   ?? throw new ExcepcionNegocio(404, "No existe esa ruta.");
        if (ruta.Estado != "en_curso" || ruta.Fecha != DateOnly.FromDateTime(DateTime.Now))
            throw new ExcepcionNegocio(409, "Solo se pueden simular las rutas de hoy que están en curso.");
    }

    /// <summary>Tras reiniciar la API, retoma cada ruta desde su última posición guardada.</summary>
    private async Task<double> ProgresoAsync(Ruta ruta, Recorrido rec, CancellationToken ct)
    {
        if (estado.Progreso.TryGetValue(ruta.IdRuta, out var km)) return km;
        var ultima = await bd.PosicionVehiculo.AsNoTracking().Where(p => p.IdRuta == ruta.IdRuta)
            .OrderByDescending(p => p.FechaHora).ThenByDescending(p => p.IdPosicion).FirstOrDefaultAsync(ct);
        km = ultima is null ? 0 : rec.Proyectar((double)ultima.Latitud, (double)ultima.Longitud).Km;
        estado.Progreso[ruta.IdRuta] = km;
        return km;
    }
}
