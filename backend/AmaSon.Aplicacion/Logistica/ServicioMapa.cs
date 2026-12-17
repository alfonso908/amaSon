using AmaSon.Aplicacion.Comun;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Geo;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Logistica;

public sealed record PosicionMapa(decimal Latitud, decimal Longitud, DateTime FechaHora, bool Simulada);

public sealed record ParadaMapa(
    int Orden, string NumeroSeguimiento, string Estado, string Empresa, string Destinatario, string Direccion,
    TimeOnly? HoraEstimada, double? Latitud, double? Longitud);

public sealed record RutaMapa(
    int Id, string Estado, string Repartidor, string Matricula, string TipoVehiculo, TimeOnly? HoraInicio, TimeOnly? HoraFin,
    double? DistanciaKm, double[][] RecorridoPrevisto, List<PosicionMapa> Recorrido, PosicionMapa? Ultima,
    double? DesvioKm, bool Desviada, List<ParadaMapa> Paradas);

public sealed record VehiculoMapa(int Id, string Matricula, string Tipo, string Estado, decimal CapacidadKg);

public sealed record Mapa(DateOnly Fecha, double DesvioMaxKm, List<RutaMapa> Rutas, List<VehiculoMapa> Vehiculos);

/// <summary>Panel de logística: dónde está cada furgoneta, qué le queda por entregar y si se ha salido de su ruta.</summary>
public sealed class ServicioMapa(AmasonContext bd, ServicioPosiciones posiciones, TrazadoCalles calles)
{
    public async Task<Mapa> DelDiaAsync(DateOnly fecha, CancellationToken ct = default)
    {
        var op = await OpcionesLogistica.LeerAsync(bd, ct);
        var rutas = await bd.Ruta.AsNoTracking()
            .Where(r => r.Fecha == fecha)
            .OrderBy(r => r.IdRuta)
            .Select(r => new
            {
                r.IdRuta, r.Estado, r.HoraInicio, r.HoraFin, r.DistanciaKm, r.RecorridoPrevisto,
                Repartidor = r.IdRepartidorNavigation.IdUsuarioNavigation.Nombre + " " + (r.IdRepartidorNavigation.IdUsuarioNavigation.Apellidos ?? ""),
                r.IdVehiculoNavigation.Matricula, TipoVehiculo = r.IdVehiculoNavigation.Tipo,
                Posiciones = r.PosicionVehiculo.OrderBy(p => p.FechaHora).ThenBy(p => p.IdPosicion)
                    .Select(p => new PosicionMapa(p.Latitud, p.Longitud, p.FechaHora, p.Simulada)).ToList(),
                Paquetes = r.Paquete.Where(p => p.OrdenRuta != null).OrderBy(p => p.OrdenRuta)
                    .Select(p => new { Orden = p.OrdenRuta!.Value, p.NumeroSeguimiento, p.Estado, Empresa = p.IdEmpresaNavigation.Nombre,
                        p.NombreDestinatario, p.DireccionDestino, p.CpDestino, p.HoraEstimada }).ToList(),
            })
            .ToListAsync(ct);

        var lista = rutas.Select(r =>
        {
            var rec = Recorrido.DesdeJson(r.RecorridoPrevisto);
            var ultima = r.Posiciones.LastOrDefault();
            double? desvio = rec is not null && ultima is not null
                ? Math.Round(rec.Proyectar((double)ultima.Latitud, (double)ultima.Longitud).DistanciaKm, 2) : null;
            return new RutaMapa(
                r.IdRuta, r.Estado, r.Repartidor.Trim(), r.Matricula, r.TipoVehiculo, r.HoraInicio, r.HoraFin, (double?)r.DistanciaKm,
                rec?.Puntos.Select(p => new[] { p.Lat, p.Lng }).ToArray() ?? [],
                r.Posiciones, ultima, desvio, r.Estado == "en_curso" && desvio > op.DesvioMaxKm,
                [.. r.Paquetes.Select(p =>
                {
                    var parada = rec is not null && p.Orden < rec.Paradas ? rec.Puntos[p.Orden] : ((double, double)?)null;
                    return new ParadaMapa(p.Orden, p.NumeroSeguimiento, p.Estado, p.Empresa, p.NombreDestinatario,
                        $"{p.DireccionDestino}, {p.CpDestino}", p.HoraEstimada, parada?.Item1, parada?.Item2);
                })]);
        }).ToList();
        // La línea de cada ruta, por las calles (como en la app del repartidor)
        lista = [.. await Task.WhenAll(lista.Select(async r => r with { RecorridoPrevisto = await calles.PorCallesAsync(r.RecorridoPrevisto, ct) }))];

        var vehiculos = await bd.Vehiculo.AsNoTracking().OrderBy(v => v.IdVehiculo)
            .Select(v => new VehiculoMapa(v.IdVehiculo, v.Matricula, v.Tipo, v.Estado, v.CapacidadKg)).ToListAsync(ct);
        return new Mapa(fecha, op.DesvioMaxKm, lista, vehiculos);
    }

    /// <summary>Sale una ruta planificada de hoy: necesita su furgoneta libre y al repartidor disponible.</summary>
    public async Task IniciarRutaAsync(int idRuta, CancellationToken ct = default)
    {
        var ruta = await bd.Ruta.Include(r => r.IdVehiculoNavigation).Include(r => r.IdRepartidorNavigation)
                       .FirstOrDefaultAsync(r => r.IdRuta == idRuta, ct)
                   ?? throw new ExcepcionNegocio(404, "No existe esa ruta.");
        if (ruta.Estado != "planificada")
            throw new ExcepcionNegocio(409, "Esta ruta ya ha salido o está finalizada.");
        if (ruta.Fecha > DateOnly.FromDateTime(DateTime.Now))
            throw new ExcepcionNegocio(409, "Esta ruta es de otro día: todavía no se puede iniciar.");
        if (ruta.IdVehiculoNavigation.Estado != "disponible")
            throw new ExcepcionNegocio(409, $"La furgoneta {ruta.IdVehiculoNavigation.Matricula} no está disponible: cambia el vehículo de la ruta.");
        if (ruta.IdRepartidorNavigation.Disponibilidad is { } d && d != "disponible")
            throw new ExcepcionNegocio(409, "El repartidor de esta ruta no está disponible hoy: cambia el repartidor de la ruta.");
        if (Recorrido.DesdeJson(ruta.RecorridoPrevisto) is not { } rec)
            throw new ExcepcionNegocio(409, "La ruta no tiene recorrido previsto.");

        ruta.Estado = "en_curso";
        ruta.HoraInicio = TimeOnly.FromDateTime(DateTime.Now);
        ruta.IdVehiculoNavigation.Estado = "en_ruta";
        var (lat, lng) = rec.Puntos[0];
        await posiciones.RegistrarAsync(ruta, lat, lng, simulada: true, await OpcionesLogistica.LeerAsync(bd, ct), ct);
    }
}
