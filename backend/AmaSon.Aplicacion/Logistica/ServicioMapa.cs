using AmaSon.Aplicacion.Comun;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Geo;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Logistica;

public sealed record ActualizacionMapa(int Id, PosicionMapa Ultima, double? DesvioKm, bool Desviada);
public sealed record PosicionMapa(decimal Latitud, decimal Longitud, DateTime FechaHora, bool Simulada);

/// <summary>Dónde y cuándo se dejó un paquete. Aproximada: no se guardó la posición y es la de la parada.</summary>
public sealed record EntregaMapa(double Latitud, double Longitud, DateTime FechaHora, bool Aproximada);

/// <summary>Punto: el nombre del punto de recogida, si se entrega en uno. Entrega: solo si ya se ha dejado.</summary>
public sealed record ParadaMapa(
    int Orden, string NumeroSeguimiento, string Estado, string Empresa, string Destinatario, string Direccion,
    TimeOnly? HoraEstimada, double? Latitud, double? Longitud, string? Punto = null, EntregaMapa? Entrega = null);

/// <summary>Atrasada: es de un día anterior y todavía le queda algo por hacer.</summary>
public sealed record RutaMapa(
    int Id, string Estado, string Repartidor, string Matricula, string TipoVehiculo, TimeOnly? HoraInicio, TimeOnly? HoraFin,
    double? DistanciaKm, double[][] RecorridoPrevisto, List<PosicionMapa> Recorrido, PosicionMapa? Ultima,
    double? DesvioKm, bool Desviada, List<ParadaMapa> Paradas,
    DateOnly Fecha = default, bool Atrasada = false, int IdRepartidor = 0, string? Telefono = null);

public sealed record VehiculoMapa(int Id, string Matricula, string Tipo, string Estado, decimal CapacidadKg);

/// <summary>Un punto de recogida abierto, con los paquetes que tiene y los que le van a llegar.</summary>
public sealed record PuntoMapa(
    int Id, string Nombre, string Direccion, string? Horario, string? Telefono, double Latitud, double Longitud, int EnElPunto, int EnCamino);

public sealed record Mapa(
    DateOnly Fecha, double DesvioMaxKm, List<RutaMapa> Rutas, List<VehiculoMapa> Vehiculos, List<PuntoMapa>? Puntos = null, double[]? Almacen = null);

/// <summary>Panel de logística: dónde está cada furgoneta, qué le queda por entregar y si se ha salido de su ruta.</summary>
public sealed class ServicioMapa(AmasonContext bd, ServicioPosiciones posiciones, TrazadoCalles calles)
{
    private static double? Distancia(Recorrido? rec, PosicionMapa? p) => rec == null || p == null
        ? null : rec.Proyectar((double)p.Latitud, (double)p.Longitud).DistanciaKm;

    // Solo la última coordenada por ruta. Evita transferir paquetes, historial y trazados en cada pulso.
    public async Task<ActualizacionMapa[]> PosicionesAsync(CancellationToken ct)
    {
        var hoy = DateOnly.FromDateTime(DateTime.Now);
        var op = await OpcionesLogistica.LeerAsync(bd, ct);
        var filas = await bd.Ruta.AsNoTracking().Where(r => r.Fecha <= hoy && r.Estado == "en_curso")
            .Select(r => new
            {
                r.IdRuta, r.RecorridoPrevisto,
                Ultima = r.PosicionVehiculo.OrderByDescending(p => p.FechaHora).ThenByDescending(p => p.IdPosicion)
                    .Select(p => new PosicionMapa(p.Latitud, p.Longitud, p.FechaHora, p.Simulada)).FirstOrDefault()
            }).ToListAsync(ct);
        return filas.Where(r => r.Ultima != null).Select(r =>
        {
            var p = r.Ultima!;
            var km = Distancia(Recorrido.DesdeJson(r.RecorridoPrevisto), p);
            return new ActualizacionMapa(r.IdRuta, p, km, km > op.DesvioMaxKm);
        }).ToArray();
    }

    /// <summary>Las rutas de ese día. Si es hoy, también las atrasadas: hay que terminarlas hoy.</summary>
    public async Task<Mapa> DelDiaAsync(DateOnly fecha, CancellationToken ct = default)
    {
        var op = await OpcionesLogistica.LeerAsync(bd, ct);
        var hoy = DateOnly.FromDateTime(DateTime.Now);
        var esHoy = fecha == hoy;
        var rutas = await bd.Ruta.AsNoTracking()
            .Where(r => r.Fecha == fecha || (esHoy && r.Fecha < hoy && r.Estado != "finalizada"
                && (r.Estado == "en_curso" || r.Paquete.Any(p => p.Estado == "en_preparacion" || p.Estado == "enviado" || p.Estado == "en_reparto")
                    || r.Devolucion.Any(d => d.Estado == "pendiente" || d.Estado == "recogida"))))
            .OrderBy(r => r.Fecha).ThenBy(r => r.IdRuta)
            .Select(r => new
            {
                r.IdRuta, r.Fecha, r.Estado, r.HoraInicio, r.HoraFin, r.DistanciaKm, r.RecorridoPrevisto,
                QuedanDevoluciones = r.Devolucion.Any(d => d.Estado == "pendiente" || d.Estado == "recogida"),
                Repartidor = r.IdRepartidorNavigation.IdUsuarioNavigation.Nombre + " " + (r.IdRepartidorNavigation.IdUsuarioNavigation.Apellidos ?? ""),
                r.IdRepartidor, r.IdRepartidorNavigation.IdUsuarioNavigation.Telefono,
                r.IdVehiculoNavigation.Matricula, TipoVehiculo = r.IdVehiculoNavigation.Tipo,
                Posiciones = r.PosicionVehiculo.OrderBy(p => p.FechaHora).ThenBy(p => p.IdPosicion)
                    .Select(p => new PosicionMapa(p.Latitud, p.Longitud, p.FechaHora, p.Simulada)).ToList(),
                Paquetes = r.Paquete.Where(p => p.OrdenRuta != null).OrderBy(p => p.OrdenRuta)
                    .Select(p => new { Orden = p.OrdenRuta!.Value, p.NumeroSeguimiento, p.Estado, Empresa = p.IdEmpresaNavigation.Nombre,
                        p.NombreDestinatario, p.DireccionDestino, p.CpDestino, p.HoraEstimada,
                        Punto = p.TipoEntrega == "punto_recogida" && p.IdPuntoNavigation != null ? p.IdPuntoNavigation.NombreComercial : null,
                        p.TipoEntrega,
                        Entregas = p.EventoSeguimiento.Where(e => e.Estado == "en_punto_recogida" || e.Estado == "entregado")
                            .OrderBy(e => e.Fecha).ThenBy(e => e.IdEvento)
                            .Select(e => new { e.Estado, e.Fecha, e.Latitud, e.Longitud }).ToList() }).ToList(),
            })
            .ToListAsync(ct);

        var lista = rutas.Select(r =>
        {
            var rec = Recorrido.DesdeJson(r.RecorridoPrevisto);
            var ultima = r.Posiciones.LastOrDefault();
            var desvio = Distancia(rec, ultima);
            return new RutaMapa(
                r.IdRuta, r.Estado, r.Repartidor.Trim(), r.Matricula, r.TipoVehiculo, r.HoraInicio, r.HoraFin, (double?)r.DistanciaKm,
                rec?.Puntos.Select(p => new[] { p.Lat, p.Lng }).ToArray() ?? [],
                r.Posiciones, ultima, desvio, r.Estado == "en_curso" && desvio > op.DesvioMaxKm,
                [.. r.Paquetes.Select(p =>
                {
                    var parada = rec is not null && p.Orden < rec.Paradas ? rec.Puntos[p.Orden] : ((double, double)?)null;
                    // En un punto, cuando lo dejó la furgoneta (no cuando lo recogió el cliente)
                    var estadoEntrega = p.TipoEntrega == "punto_recogida" ? "en_punto_recogida" : "entregado";
                    var entrega = p.Entregas.FirstOrDefault(x => x.Estado == estadoEntrega) is not { } e || p.Estado is not ("entregado" or "en_punto_recogida") ? null
                        : e is { Latitud: { } lat, Longitud: { } lng } ? new EntregaMapa((double)lat, (double)lng, e.Fecha, false)
                        : parada is { } sitio ? new EntregaMapa(sitio.Item1, sitio.Item2, e.Fecha, true) : null;
                    return new ParadaMapa(p.Orden, p.NumeroSeguimiento, p.Estado, p.Empresa, p.NombreDestinatario,
                        $"{p.DireccionDestino}, {p.CpDestino}", p.HoraEstimada, parada?.Item1, parada?.Item2, p.Punto, entrega);
                })],
                r.Fecha, r.Fecha < hoy && r.Estado != "finalizada" && (r.Estado == "en_curso" || r.QuedanDevoluciones
                    || r.Paquetes.Any(p => p.Estado is "en_preparacion" or "enviado" or "en_reparto")), r.IdRepartidor, r.Telefono);
        }).ToList();
        // Todas salen del almacén: es el primer punto del recorrido
        var almacen = lista.Select(r => r.RecorridoPrevisto.FirstOrDefault()).FirstOrDefault(p => p is not null);
        // La línea de cada ruta, por las calles (como en la app del repartidor)
        lista = [.. await Task.WhenAll(lista.Select(async r => r with { RecorridoPrevisto = await calles.PorCallesAsync(r.RecorridoPrevisto, ct) }))];

        var vehiculos = await bd.Vehiculo.AsNoTracking().OrderBy(v => v.IdVehiculo)
            .Select(v => new VehiculoMapa(v.IdVehiculo, v.Matricula, v.Tipo, v.Estado, v.CapacidadKg)).ToListAsync(ct);
        var puntos = await bd.PuntoColaborador.AsNoTracking()
            .Where(p => p.Estado == "aprobada" && p.Activo != false && p.Latitud != null && p.Longitud != null)
            .OrderBy(p => p.IdUsuario)
            .Select(p => new PuntoMapa(p.IdUsuario, p.NombreComercial, p.Direccion + ", " + p.CodigoPostal, p.Horario, p.Telefono,
                (double)p.Latitud!, (double)p.Longitud!, p.Paquete.Count(x => x.Estado == "en_punto_recogida"),
                p.Paquete.Count(x => x.Estado == "en_preparacion" || x.Estado == "enviado" || x.Estado == "en_reparto"))).ToListAsync(ct);
        return new Mapa(fecha, op.DesvioMaxKm, lista, vehiculos, puntos, almacen);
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
