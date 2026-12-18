using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Logistica;

public sealed record EstadoSimulador(bool Activo, double IntervaloSeg, double VelocidadKmh, double Aceleracion, double DesvioMaxKm);

/// <summary>
/// Simulador de furgonetas: mueve por su recorrido previsto las rutas de hoy que están en curso y guarda
/// cada posición como simulada. Usa el mismo camino que usará un dispositivo real (ServicioPosiciones),
/// así que avisos y horas estimadas se comportan igual con datos de verdad.
/// </summary>
public sealed class ServicioSimulador(AmasonContext bd, EstadoSeguimiento estado, ServicioPosiciones posiciones)
{
    public const double SegundosPorMuestra = 0.5;

    public async Task<EstadoSimulador> EstadoAsync(CancellationToken ct = default)
    {
        var op = await OpcionesLogistica.LeerAsync(bd, ct);
        return new EstadoSimulador(op.SimuladorActivo, SegundosPorMuestra, op.VelocidadSimuladaKmh, op.Aceleracion, op.DesvioMaxKm);
    }

    public async Task<int> AvanzarAsync(CancellationToken ct = default) =>
        await AvanzarAsync(await OpcionesLogistica.LeerAsync(bd, ct), ct);

    public async Task<int> AvanzarAsync(OpcionesLogistica op, CancellationToken ct)
    {
        if (!op.SimuladorActivo) return 0;
        var hoy = DateOnly.FromDateTime(DateTime.Now);
        var rutas = await bd.Ruta.Where(r => r.Fecha == hoy && r.Estado == "en_curso" && r.RecorridoPrevisto != null
            && !r.PosicionVehiculo.Any(p => !p.Simulada)).ToListAsync(ct);
        var avance = op.VelocidadSimuladaKmh * op.Aceleracion * SegundosPorMuestra / 3600;
        var movidas = 0;
        foreach (var ruta in rutas)
        {
            if (Recorrido.DesdeJson(ruta.RecorridoPrevisto) is not { } rec) continue;
            var progreso = await ProgresoAsync(ruta, rec, ct);
            if (progreso >= rec.LongitudKm) continue;   // ha vuelto al almacén: espera a que se cierre la ruta

            double lat, lng;
            if (estado.DesvioForzado.TryGetValue(ruta.IdRuta, out var desvio))
            {
                (lat, lng) = desvio.Paso(rec, progreso, avance, op.DesvioMaxKm);
                if (desvio.Terminado) estado.DesvioForzado.TryRemove(new(ruta.IdRuta, desvio));
            }
            else
            {
                progreso = Math.Min(rec.LongitudKm, progreso + avance);
                estado.Progreso[ruta.IdRuta] = progreso;
                (lat, lng) = rec.PuntoEn(progreso);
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
        estado.DesvioForzado.TryAdd(idRuta, new DesvioSimulado());
    }

    /// <summary>Vuelve a poner la furgoneta en la salida.</summary>
    public async Task ReiniciarAsync(int idRuta, CancellationToken ct = default)
    {
        await RutaEnCursoAsync(idRuta, ct);
        estado.Progreso[idRuta] = 0;
        estado.UltimaEstimacion.TryRemove(idRuta, out _);
        estado.DesvioForzado.TryRemove(idRuta, out _);
        estado.Avisada.TryRemove(idRuta, out _);
    }

    private async Task RutaEnCursoAsync(int idRuta, CancellationToken ct)
    {
        var ruta = await bd.Ruta.AsNoTracking().FirstOrDefaultAsync(r => r.IdRuta == idRuta, ct)
                   ?? throw new ExcepcionNegocio(404, "No existe esa ruta.");
        if (await bd.PosicionVehiculo.AnyAsync(p => p.IdRuta == idRuta && !p.Simulada, ct))
            throw new ExcepcionNegocio(409, "La ruta tiene posiciones reales y no se puede simular.");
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

// Maniobra de ida y vuelta. Se mide contra todos los segmentos, no solo el de salida.
public sealed class DesvioSimulado
{
    private double _norte, _este, _distancia, _objetivo;
    private bool _regreso;
    public bool Terminado => _regreso && _distancia == 0;

    public (double Lat, double Lng) Paso(Recorrido ruta, double km, double avance, double limite)
    {
        var origen = ruta.PuntoEn(km);
        var escala = 111.32 * Math.Cos(origen.Lat * Math.PI / 180);
        if (_objetivo == 0)
        {
            var siguiente = ruta.PuntoEn(km + .01);
            var rumbo = Math.Atan2((siguiente.Lng - origen.Lng) * escala, (siguiente.Lat - origen.Lat) * 110.574);
            _objetivo = limite + Math.Max(.15, avance * 3);
            // En una vuelta cerrada puede haber otra calle justo al lado.
            for (var intento = 0; intento < 5; intento++)
            {
                var mejor = -1.0;
                foreach (var giro in new[] { 90, -90, 60, -60, 120, -120 })
                {
                    var angulo = rumbo + giro * Math.PI / 180;
                    var norte = Math.Cos(angulo) / 110.574;
                    var este = Math.Sin(angulo) / escala;
                    var separacion = ruta.Proyectar(origen.Lat + norte * _objetivo, origen.Lng + este * _objetivo).DistanciaKm;
                    if (separacion > mejor) (mejor, _norte, _este) = (separacion, norte, este);
                }
                if (mejor > limite + .05 || intento == 4) break;
                _objetivo *= 1.5;
            }
        }
        _distancia = Math.Clamp(_distancia + (_regreso ? -avance : avance), 0, _objetivo);
        if (_distancia >= _objetivo) _regreso = true;
        return (origen.Lat + _norte * _distancia, origen.Lng + _este * _distancia);
    }
}
