using System.Globalization;
using System.Text.Json;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Geo;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Logistica;

public static class TipoParada
{
    public const string Paquete = "paquete";
    public const string Devolucion = "devolucion";
    /// <summary>Pasar a por un paquete que no está en el almacén: en el de un vendedor o en casa de quien lo envía. Su id es el del paquete.</summary>
    public const string Recogida = "recogida";
}

/// <param name="Tipo">paquete (entregar), devolucion (recoger en casa del cliente) o recogida (en el almacén de un vendedor o en casa de quien lo envía).</param>
/// <param name="Franja">De una recogida a domicilio: manana o tarde.</param>
/// <param name="Empresa">La empresa cliente de la que es el paquete (amaSón u otra).</param>
public sealed record ParadaPlan(
    string Tipo, int Id, int Orden, string Numero, string Estado, string TipoEntrega, string Destinatario, string Direccion,
    TimeOnly? HoraEstimada, decimal PesoKg, double? Latitud, double? Longitud, string? Franja = null, string? Empresa = null);

/// <param name="CargaKg">Lo que entrega más lo que recoge: nunca pasa de la capacidad del vehículo.</param>
/// <param name="Minutos">Lo que se calcula que dura, ida y vuelta al almacén, con el tiempo de cada parada.</param>
/// <param name="HoraVuelta">Hora a la que se calcula que vuelve al almacén.</param>
public sealed record RutaPlan(
    int Id, string Estado, int IdRepartidor, string Repartidor, int IdVehiculo, string Matricula, decimal CapacidadKg,
    decimal CargaKg, double? DistanciaKm, string? RevisadaPor, List<ParadaPlan> Paradas, double[][] Recorrido,
    int? Minutos = null, TimeOnly? HoraVuelta = null, DateOnly Fecha = default);

/// <param name="Origen">Dónde hay que recogerlo antes. Null si sale del almacén de amaSón.</param>
/// <param name="FechaRecogida">Con su franja, si el cliente ha contratado la recogida para un día.</param>
/// <param name="LoTrae">Lo lleva el cliente al almacén: puede que todavía no haya llegado.</param>
/// <param name="Empresa">La empresa cliente de la que es el paquete (amaSón u otra).</param>
/// <param name="Aviso">Por qué no se va a poder repartir así: demasiado_pesado si no cabe en ningún vehículo.</param>
public sealed record PendientePlan(string Tipo, int Id, string Numero, string Estado, string Destinatario, string Direccion, decimal PesoKg,
    string? Origen = null, DateOnly? FechaRecogida = null, string? Franja = null, bool LoTrae = false, string? Empresa = null,
    string? Aviso = null);

public sealed record RepartidorPlan(int Id, string Nombre, string? Disponibilidad, bool Ausente, int? IdRuta);

public sealed record VehiculoPlan(int Id, string Matricula, string Tipo, string Estado, decimal CapacidadKg, int Kilometros, int? IdRuta, string? MotivoTaller);

/// <summary>Todo lo que logística necesita para preparar un día: rutas, lo que falta por repartir, repartidores y vehículos.</summary>
/// <param name="HoraInicio">A la que salen las rutas.</param>
/// <param name="JornadaMinutos">Lo que puede durar una ruta.</param>
public sealed record Planificacion(
    DateOnly Fecha, double[]? Almacen, List<RutaPlan> Rutas, List<PendientePlan> SinRuta, List<RepartidorPlan> Repartidores, List<VehiculoPlan> Vehiculos,
    TimeOnly HoraInicio = default, int JornadaMinutos = 480);

/// <param name="Motivo">Ver MotivoSinRuta: sin_mapa, demasiado_pesado, sin_sitio o sin_vehiculos.</param>
public sealed record NoAsignada(string Tipo, int Id, string Numero, decimal PesoKg, string Motivo);

/// <param name="SinSitio">Paradas que no caben (no hay más repartidores o vehículos, o se pasan de peso).</param>
/// <param name="SinCoordenadas">Paradas cuya dirección no se ha encontrado en el mapa.</param>
/// <param name="NoAsignadas">Todo lo que se queda sin ruta, con su motivo.</param>
/// <param name="DistanciaKm">Km de las rutas nuevas y de las que han cambiado.</param>
/// <param name="RepartidoresLibres">Repartidores con vehículo que siguen libres ese día.</param>
public sealed record ResultadoPropuesta(int Rutas, int Paradas, List<string> SinSitio, List<string> SinCoordenadas,
    List<NoAsignada>? NoAsignadas = null, double DistanciaKm = 0, int RepartidoresLibres = 0);

/// <summary>Km del recorrido antes y después de reordenar una ruta.</summary>
public sealed record ResultadoOrden(double KmAntes, double KmDespues);

public sealed record PeticionCambioRuta(int IdRepartidor, int IdVehiculo);
public sealed record PeticionParada(string Tipo, int Id);
/// <summary>Una ruta hecha a mano: quién la hace, con qué vehículo y sus primeros paquetes.</summary>
public sealed record PeticionRutaNueva(DateOnly? Fecha, int IdRepartidor, int IdVehiculo, List<int>? Paquetes);
public sealed record PeticionMoverParada(string Tipo, int Id, int IdRutaDestino);
public sealed record PeticionTaller(string? Motivo);
public sealed record PeticionSalidaTaller(int? Kilometros);
public sealed record PeticionDisponibilidad(string Disponibilidad);

public sealed record EventoPrueba(DateTime Fecha, string Estado, string Origen, string? Quien);

/// <summary>Prueba de entrega: quién lo recogió, cuándo y dónde, con su firma.</summary>
public sealed record PruebaEntrega(
    int Id, string Numero, string Estado, string Destinatario, DateTime? FechaEntrega, string? EntregadoEn,
    string? DniReceptor, bool TieneFirma, string? Repartidor, List<EventoPrueba> Eventos, List<IncidenciaVista> Incidencias);

public sealed record IncidenciaVista(int Id, DateTime Fecha, string Tipo, string? Descripcion, bool TieneFoto, string? Quien);

/// <summary>
/// Rutas del día: se proponen solas con los repartidores y vehículos disponibles, logística las revisa y las retoca
/// mientras están planificadas. Las direcciones se sitúan en el mapa con Nominatim al proponer o añadir una parada;
/// las coordenadas de cada parada quedan en ruta.recorrido_previsto (punto 0 el almacén, punto i la parada i).
/// </summary>
public sealed class ServicioRutas(AmasonContext bd, GeocodificadorNominatim geo, AlmacenAdjuntos almacen, TrazadoCalles calles)
{
    private static readonly string[] Disponibilidades = ["disponible", "baja", "vacaciones"];

    /// <param name="atrasadas">Hoy, añade las rutas de días anteriores que nadie ha terminado.</param>
    public async Task<Planificacion> PlanificacionAsync(DateOnly fecha, CancellationToken ct = default, bool atrasadas = false)
    {
        var central = await AlmacenAsync(ct);
        var parametros = await ParametrosAsync(CriterioReparto.Optimizar, ct);
        var inicio = await HoraInicioAsync(ct);
        var rutas = await bd.Ruta.AsNoTracking().AsSplitQuery()
            .Include(r => r.IdRepartidorNavigation).ThenInclude(e => e.IdUsuarioNavigation)
            .Include(r => r.IdVehiculoNavigation)
            .Include(r => r.RevisadaPorNavigation).ThenInclude(e => e!.IdUsuarioNavigation)
            .Include(r => r.Paquete).ThenInclude(p => p.IdPuntoNavigation)
            .Include(r => r.Paquete).ThenInclude(p => p.IdEmpresaNavigation)
            .Include(r => r.Devolucion).ThenInclude(d => d.IdPaqueteNavigation).ThenInclude(p => p.IdEmpresaNavigation)
            .Include(r => r.Devolucion).ThenInclude(d => d.IdPuntoNavigation)
            .Where(r => r.Fecha == fecha || (atrasadas && fecha == Hoy && r.Fecha < fecha && r.Estado != "finalizada")).OrderBy(r => r.IdRuta).ToListAsync(ct);

        var lista = rutas.Select(r =>
        {
            var rec = Recorrido.DesdeJson(r.RecorridoPrevisto);
            var paradas = Paradas(r).Select(p =>
            {
                var punto = rec is not null && p.Orden < rec.Paradas ? rec.Puntos[p.Orden] : ((double, double)?)null;
                return p with { Latitud = punto?.Item1, Longitud = punto?.Item2 };
            }).ToList();
            int? minutos = rec is null ? null : PlanificadorReparto.Minutos(rec.LongitudKm, paradas.Count, parametros);
            return new RutaPlan(r.IdRuta, r.Estado, r.IdRepartidor, Nombre(r.IdRepartidorNavigation.IdUsuarioNavigation),
                r.IdVehiculo, r.IdVehiculoNavigation.Matricula, r.IdVehiculoNavigation.CapacidadKg,
                r.Paquete.Sum(p => p.PesoKg) + r.Devolucion.Sum(d => d.IdPaqueteNavigation.PesoKg), (double?)r.DistanciaKm,
                r.RevisadaPorNavigation is { } rev ? Nombre(rev.IdUsuarioNavigation) : null, paradas,
                rec?.Puntos.Select(x => new[] { x.Lat, x.Lng }).ToArray() ?? [],
                minutos, minutos is { } m ? (r.HoraInicio ?? inicio).AddMinutes(m) : null, r.Fecha);
        }).ToList();
        lista = [.. await Task.WhenAll(lista.Select(async r => r with { Recorrido = await calles.PorCallesAsync(r.Recorrido, ct) }))];

        var paquetes = await PaquetesSinRuta(fecha).AsNoTracking().Include(p => p.IdEmpresaNavigation).OrderBy(p => p.IdPaquete).ToListAsync(ct);
        var devoluciones = await DevolucionesSinRuta(fecha).AsNoTracking().Include(d => d.IdPaqueteNavigation).ThenInclude(p => p.IdEmpresaNavigation)
            .Include(d => d.IdPuntoNavigation)
            .OrderBy(d => d.IdDevolucion).ToListAsync(ct);
        var mayor = await bd.Vehiculo.Where(v => v.Estado != "baja").MaxAsync(v => (decimal?)v.CapacidadKg, ct) ?? 0;
        string? Aviso(decimal peso) => peso > mayor ? MotivoSinRuta.DemasiadoPesado : null;
        var sinRuta = paquetes.Select(p => new PendientePlan(TipoParada.Paquete, p.IdPaquete, p.NumeroSeguimiento, p.Estado,
                p.NombreDestinatario, $"{p.DireccionDestino}, {p.CpDestino}", p.PesoKg, HayQueRecoger(p) ? Origen(p) : null,
                p.Estado == "en_preparacion" ? p.FechaRecogida : null, p.FranjaRecogida, p.Contenido is not null && p.FechaRecogida is null && p.Estado == "en_preparacion",
                p.IdEmpresaNavigation?.Nombre, Aviso(p.PesoKg)))
            .Concat(devoluciones.Select(d => new PendientePlan(TipoParada.Devolucion, d.IdDevolucion, d.IdPaqueteNavigation.NumeroSeguimiento,
                d.Estado, d.IdPaqueteNavigation.NombreDestinatario, Donde(d.IdPaqueteNavigation, d.IdPuntoNavigation), d.IdPaqueteNavigation.PesoKg,
                FechaRecogida: d.IdPunto is null ? d.IdPaqueteNavigation.FechaRecogida : null, Franja: FranjaDe(d),
                Empresa: d.IdPaqueteNavigation.IdEmpresaNavigation?.Nombre, Aviso: Aviso(d.IdPaqueteNavigation.PesoKg))))
            .ToList();

        var repartidores = await bd.Empleado.AsNoTracking().Where(e => e.Disponibilidad != null && e.IdUsuarioNavigation.Activo != false)
            .OrderBy(e => e.IdUsuarioNavigation.Nombre)
            .Select(e => new
            {
                e.IdUsuario, e.IdUsuarioNavigation.Nombre, e.IdUsuarioNavigation.Apellidos, e.Disponibilidad,
                Ausente = e.AusenciaEmpleadoIdUsuarioNavigation.Any(a => a.FechaInicio <= fecha && (a.FechaFin == null || a.FechaFin >= fecha)),
            }).ToListAsync(ct);
        var vehiculos = await bd.Vehiculo.AsNoTracking().OrderBy(v => v.IdVehiculo)
            .Select(v => new
            {
                v.IdVehiculo, v.Matricula, v.Tipo, v.Estado, v.CapacidadKg, v.Kilometros,
                Taller = v.MantenimientoVehiculo.Where(m => m.FechaSalida == null).Select(m => m.Motivo).FirstOrDefault(),
            }).ToListAsync(ct);

        return new Planificacion(fecha,
            central is null ? null : [(double)central.Latitud!.Value, (double)central.Longitud!.Value],
            lista, sinRuta,
            repartidores.Select(e => new RepartidorPlan(e.IdUsuario, $"{e.Nombre} {e.Apellidos}".Trim(), e.Disponibilidad, e.Ausente,
                rutas.FirstOrDefault(r => r.IdRepartidor == e.IdUsuario && r.Estado != "finalizada")?.IdRuta)).ToList(),
            vehiculos.Select(v => new VehiculoPlan(v.IdVehiculo, v.Matricula, v.Tipo, v.Estado, v.CapacidadKg, v.Kilometros,
                rutas.FirstOrDefault(r => r.IdVehiculo == v.IdVehiculo && r.Estado != "finalizada")?.IdRuta, v.Taller)).ToList(),
            inicio, parametros.JornadaMinutos);
    }

    /// <summary>
    /// Reparte lo que no tiene ruta. Lo que está cerca de una ruta de ese día que aún no ha salido se añade a ella, si cabe; lo demás
    /// lo reparte PlanificadorReparto entre los repartidores y vehículos libres según el criterio: con Optimizar, los menos vehículos
    /// y km posibles sin pasar de la jornada; con Equilibrar, entre todos. Nunca se pasa de la carga de un vehículo.
    /// Las rutas quedan planificadas y sin revisar. Lo que se queda sin ruta vuelve con su motivo.
    /// </summary>
    public async Task<ResultadoPropuesta> ProponerAsync(DateOnly fecha, CriterioReparto criterio = CriterioReparto.Optimizar, CancellationToken ct = default)
    {
        if (fecha < Hoy) throw new ExcepcionNegocio(400, "No se pueden proponer rutas de un día que ya ha pasado.");
        var central = await AlmacenAsync(ct) ?? throw new ExcepcionNegocio(409, "No hay un almacén activo con su posición en el mapa.");
        var origen = ((double)central.Latitud!.Value, (double)central.Longitud!.Value);

        // Quien tiene una ruta atrasada la hace antes: se elige primero a los demás, y a las furgonetas que no la esperan
        var atrasadas = RutasAtrasadas();
        var repartidores = await RepartidoresLibres(fecha).OrderBy(e => atrasadas.Any(r => r.IdRepartidor == e.IdUsuario)).ThenBy(e => e.IdUsuario)
            .Select(e => e.IdUsuario).ToListAsync(ct);
        var vehiculos = await VehiculosLibres(fecha).OrderBy(v => atrasadas.Any(r => r.IdVehiculo == v.IdVehiculo))
            .ThenByDescending(v => v.CapacidadKg).ThenBy(v => v.IdVehiculo).ToListAsync(ct);
        var huecos = Math.Min(repartidores.Count, vehiculos.Count);

        var paquetes = await PaquetesSinRuta(fecha).Include(p => p.IdPuntoNavigation).OrderBy(p => p.IdPaquete).ToListAsync(ct);
        var devoluciones = await DevolucionesSinRuta(fecha).Include(d => d.IdPaqueteNavigation).Include(d => d.IdPuntoNavigation)
            .OrderBy(d => d.IdDevolucion).ToListAsync(ct);
        if (paquetes.Count + devoluciones.Count == 0) throw new ExcepcionNegocio(409, "No hay paquetes ni devoluciones sin ruta.");

        var noAsignadas = new List<NoAsignada>();
        var paradas = new List<Parada>();
        var recogidas = new Dictionary<int, Parada>();   // por paquete: antes de entregarlo hay que pasar a por él
        foreach (var p in paquetes)
        {
            if (HayQueRecoger(p))
            {
                if (await RecogidaAsync(p, ct) is not { } recogida)
                {
                    noAsignadas.Add(new NoAsignada(TipoParada.Paquete, p.IdPaquete, p.NumeroSeguimiento, p.PesoKg, MotivoSinRuta.SinMapa));
                    continue;
                }
                recogidas[p.IdPaquete] = recogida;
            }
            if (await CoordenadasAsync(p, null, ct) is { } c) paradas.Add(new Parada(TipoParada.Paquete, p.IdPaquete, c, p.PesoKg, p.NumeroSeguimiento,
                Atrasada: p.IdRuta is not null || p.Estado == "en_reparto"));
            else noAsignadas.Add(new NoAsignada(TipoParada.Paquete, p.IdPaquete, p.NumeroSeguimiento, p.PesoKg, MotivoSinRuta.SinMapa));
        }
        foreach (var d in devoluciones)
        {
            var peso = d.IdPaqueteNavigation.PesoKg;
            if (await CoordenadasAsync(d.IdPaqueteNavigation, d.IdPuntoNavigation, ct) is { } c)
                paradas.Add(new Parada(TipoParada.Devolucion, d.IdDevolucion, c, peso, d.IdPaqueteNavigation.NumeroSeguimiento, FranjaDe(d)));
            else noAsignadas.Add(new NoAsignada(TipoParada.Devolucion, d.IdDevolucion, d.IdPaqueteNavigation.NumeroSeguimiento, peso, MotivoSinRuta.SinMapa));
        }

        var op = await OpcionesLogistica.LeerAsync(bd, ct);
        var inicio = await HoraInicioAsync(ct);
        var parametros = await ParametrosAsync(criterio, ct);

        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        var total = paradas.Count;
        var kmCambiadas = await AnadirCercanasAsync(fecha, paradas, recogidas, op, inicio, ct);
        var anadidas = total - paradas.Count;
        if (huecos == 0 && anadidas == 0) throw new ExcepcionNegocio(409, "Ese día no quedan repartidores disponibles con un vehículo libre.");

        var libres = vehiculos.Take(huecos).Select(v => new VehiculoLibre(v.IdVehiculo, v.CapacidadKg)).ToList();
        var propuesta = PlanificadorReparto.Repartir(origen, [.. paradas, .. recogidas.Where(r => paradas.Any(p => p.Tipo == TipoParada.Paquete && p.Id == r.Key)).Select(r => r.Value)],
            libres, parametros);

        var creadas = 0;
        foreach (var r in propuesta.Rutas)
        {
            var ruta = new Ruta { IdAlmacen = central.IdAlmacen, IdRepartidor = repartidores[creadas], IdVehiculo = r.Vehiculo.Id, Fecha = fecha, Estado = "planificada" };
            bd.Ruta.Add(ruta);
            await bd.SaveChangesAsync(ct);   // el trigger comprueba repartidor y vehículo
            await GuardarRecorridoAsync(ruta, origen, r.Paradas, op, inicio, ct);
            creadas++;
        }
        await bd.SaveChangesAsync(ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);

        noAsignadas.AddRange(propuesta.SinRuta.Where(x => x.Parada.Tipo != TipoParada.Recogida)
            .Select(x => new NoAsignada(x.Parada.Tipo, x.Parada.Id, x.Parada.Numero, x.Parada.PesoKg, x.Motivo)));
        return new ResultadoPropuesta(creadas, propuesta.Rutas.Sum(r => r.Paradas.Count(p => p.Tipo != TipoParada.Recogida)) + anadidas,
            noAsignadas.Where(x => x.Motivo != MotivoSinRuta.SinMapa).Select(x => x.Numero).Distinct().ToList(),
            noAsignadas.Where(x => x.Motivo == MotivoSinRuta.SinMapa).Select(x => x.Numero).Distinct().ToList(),
            noAsignadas, Math.Round(propuesta.Rutas.Sum(r => r.DistanciaKm) + kmCambiadas, 1), huecos - creadas);
    }

    /// <summary>Reordena una ruta planificada por el camino más corto, con las mismas reglas que al proponerla. Queda sin revisar si cambia.</summary>
    public async Task<ResultadoOrden> OptimizarAsync(int idRuta, CancellationToken ct = default)
    {
        var ruta = await PlanificadaAsync(idRuta, ct);
        var (origen, paradas) = await ParadasDeAsync(ruta, ct);
        if (paradas.Count == 0) throw new ExcepcionNegocio(409, "La ruta no tiene paradas.");
        var orden = PlanificadorReparto.Ordenar(origen, paradas);
        var antes = PlanificadorReparto.LongitudKm(origen, paradas);
        var despues = PlanificadorReparto.LongitudKm(origen, orden);
        if (despues < antes - 0.001)
        {
            ruta.RevisadaPor = null;
            await GuardarRecorridoAsync(ruta, origen, orden, await OpcionesLogistica.LeerAsync(bd, ct), await HoraInicioAsync(ct), ct);
            await bd.SaveChangesAsync(ct);
        }
        else despues = antes;
        return new ResultadoOrden(Math.Round(antes, 2), Math.Round(despues, 2));
    }

    /// <summary>Pasa una parada (un paquete con su recogida, o una devolución) a otra ruta planificada del mismo día, si cabe.</summary>
    public async Task MoverParadaAsync(int idRuta, PeticionMoverParada p, CancellationToken ct = default)
    {
        if (p.IdRutaDestino == idRuta) throw new ExcepcionNegocio(400, "Elige otra ruta.");
        var origen = await PlanificadaAsync(idRuta, ct);
        var destino = await PlanificadaAsync(p.IdRutaDestino, ct);
        if (destino.Fecha != origen.Fecha) throw new ExcepcionNegocio(409, "Las dos rutas tienen que ser del mismo día.");
        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        await QuitarParadaAsync(idRuta, new PeticionParada(p.Tipo, p.Id), ct);
        await AnadirParadaAsync(p.IdRutaDestino, new PeticionParada(p.Tipo, p.Id), ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
    }

    /// <summary>
    /// Las paradas que están cerca de otra de una ruta de ese día que aún no ha salido van en esa misma ruta, si caben:
    /// se quitan de la lista y la ruta se vuelve a ordenar y queda sin revisar. Devuelve los km de las rutas que han cambiado.
    /// </summary>
    private async Task<double> AnadirCercanasAsync(DateOnly fecha, List<Parada> paradas, Dictionary<int, Parada> recogidas,
        OpcionesLogistica op, TimeOnly inicio, CancellationToken ct)
    {
        var rutas = await bd.Ruta.Include(r => r.IdVehiculoNavigation).Where(r => r.Fecha == fecha && r.Estado == "planificada")
            .OrderBy(r => r.IdRuta).ToListAsync(ct);
        var abiertas = new List<(Ruta Ruta, (double, double) Origen, List<Parada> Paradas)>();
        foreach (var r in rutas)
        {
            var (salida, suyas) = await ParadasDeAsync(r, ct);
            if (suyas.Count > 0) abiertas.Add((r, salida, suyas));
        }
        var cambiadas = new HashSet<int>();
        // Cada parada que entra puede acercar a otra: se sigue hasta que no entre ninguna más
        while (true)
        {
            var mejor = abiertas.SelectMany(a => paradas
                    .Where(p => PlanificadorReparto.Carga(a.Paradas) + p.PesoKg <= a.Ruta.IdVehiculoNavigation.CapacidadKg)
                    .Select(p => (Abierta: a, Parada: p, Distancia: a.Paradas.Min(x => ZonasReparto.DistanciaKm(x, p)))))
                .Where(x => x.Distancia <= ZonasReparto.CercaKm)
                .OrderByDescending(x => x.Parada.Atrasada).ThenBy(x => x.Distancia).FirstOrDefault();
            if (mejor.Parada is null) break;
            if (mejor.Parada.Tipo == TipoParada.Paquete && recogidas.TryGetValue(mejor.Parada.Id, out var recogida)) mejor.Abierta.Paradas.Add(recogida);
            mejor.Abierta.Paradas.Add(mejor.Parada);
            paradas.Remove(mejor.Parada);
            cambiadas.Add(mejor.Abierta.Ruta.IdRuta);
        }
        var km = 0.0;
        foreach (var (ruta, salida, suyas) in abiertas.Where(a => cambiadas.Contains(a.Ruta.IdRuta)))
        {
            ruta.RevisadaPor = null;
            var orden = PlanificadorReparto.Ordenar(salida, suyas);
            km += PlanificadorReparto.LongitudKm(salida, orden);
            await GuardarRecorridoAsync(ruta, salida, orden, op, inicio, ct);
        }
        await bd.SaveChangesAsync(ct);
        return km;
    }

    /// <summary>Cambia el repartidor o el vehículo de una ruta planificada. Vuelve a quedar sin revisar.</summary>
    public async Task CambiarAsync(int idRuta, PeticionCambioRuta p, CancellationToken ct = default)
    {
        var ruta = await PlanificadaAsync(idRuta, ct);
        if (p.IdRepartidor != ruta.IdRepartidor && !await RepartidoresLibres(ruta.Fecha).AnyAsync(e => e.IdUsuario == p.IdRepartidor, ct))
            throw new ExcepcionNegocio(409, "Ese repartidor no está disponible ese día o ya tiene otra ruta.");
        if (p.IdVehiculo != ruta.IdVehiculo)
        {
            var vehiculo = await VehiculosLibres(ruta.Fecha).FirstOrDefaultAsync(v => v.IdVehiculo == p.IdVehiculo, ct)
                           ?? throw new ExcepcionNegocio(409, "Ese vehículo no está disponible ese día o ya tiene otra ruta.");
            var carga = await CargaAsync(idRuta, ct);
            if (carga > vehiculo.CapacidadKg)
                throw new ExcepcionNegocio(409, $"La ruta lleva {carga.ToString("0.##", CultureInfo.InvariantCulture)} kg y ese vehículo admite {vehiculo.CapacidadKg.ToString("0.##", CultureInfo.InvariantCulture)} kg.");
        }
        ruta.IdRepartidor = p.IdRepartidor;
        ruta.IdVehiculo = p.IdVehiculo;
        ruta.RevisadaPor = null;
        await bd.SaveChangesAsync(ct);
    }

    public async Task RevisarAsync(int idRuta, int yo, CancellationToken ct = default)
    {
        var ruta = await PlanificadaAsync(idRuta, ct);
        if (!await bd.Paquete.AnyAsync(p => p.IdRuta == idRuta, ct) && !await bd.Devolucion.AnyAsync(d => d.IdRuta == idRuta, ct))
            throw new ExcepcionNegocio(409, "La ruta no tiene paradas.");
        ruta.RevisadaPor = yo;
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Borra una ruta planificada: sus paquetes y devoluciones vuelven a quedar sin ruta.</summary>
    public async Task BorrarAsync(int idRuta, CancellationToken ct = default)
    {
        var ruta = await PlanificadaAsync(idRuta, ct);
        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        await bd.Paquete.Where(p => p.IdRuta == idRuta).ExecuteUpdateAsync(p => p
            .SetProperty(x => x.IdRuta, (int?)null).SetProperty(x => x.OrdenRuta, (short?)null).SetProperty(x => x.OrdenRecogida, (short?)null)
            .SetProperty(x => x.HoraEstimada, (TimeOnly?)null), ct);
        await bd.Devolucion.Where(d => d.IdRuta == idRuta).ExecuteUpdateAsync(d => d
            .SetProperty(x => x.IdRuta, (int?)null).SetProperty(x => x.OrdenRuta, (short?)null), ct);
        await bd.PosicionVehiculo.Where(p => p.IdRuta == idRuta).ExecuteDeleteAsync(ct);
        bd.Ruta.Remove(ruta);
        await bd.SaveChangesAsync(ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
    }

    /// <summary>Añade al final de una ruta planificada un paquete o una devolución que no tiene ruta.</summary>
    public async Task AnadirParadaAsync(int idRuta, PeticionParada p, CancellationToken ct = default)
    {
        var ruta = await PlanificadaAsync(idRuta, ct);
        var (origen, paradas) = await ParadasDeAsync(ruta, ct);
        Parada nueva;
        if (p.Tipo == TipoParada.Paquete)
        {
            var paquete = await PaquetesSinRuta(ruta.Fecha).Include(x => x.IdPuntoNavigation).FirstOrDefaultAsync(x => x.IdPaquete == p.Id, ct)
                          ?? throw new ExcepcionNegocio(409, "Ese paquete ya tiene ruta o no se puede repartir.");
            await ComprobarSitioAsync(ruta, paquete.PesoKg, ct);
            if (HayQueRecoger(paquete)) paradas.Add(await RecogidaAsync(paquete, ct) ?? throw SinMapa(paquete.NumeroSeguimiento));
            nueva = new Parada(TipoParada.Paquete, paquete.IdPaquete, await CoordenadasAsync(paquete, null, ct) ?? throw SinMapa(paquete.NumeroSeguimiento),
                paquete.PesoKg, paquete.NumeroSeguimiento);
        }
        else if (p.Tipo == TipoParada.Devolucion)
        {
            var d = await DevolucionesSinRuta(ruta.Fecha).Include(x => x.IdPaqueteNavigation).Include(x => x.IdPuntoNavigation)
                        .FirstOrDefaultAsync(x => x.IdDevolucion == p.Id, ct)
                    ?? throw new ExcepcionNegocio(409, "Esa devolución ya tiene ruta o no está pendiente de recoger.");
            await ComprobarSitioAsync(ruta, d.IdPaqueteNavigation.PesoKg, ct);
            nueva = new Parada(TipoParada.Devolucion, d.IdDevolucion,
                await CoordenadasAsync(d.IdPaqueteNavigation, d.IdPuntoNavigation, ct) ?? throw SinMapa(d.IdPaqueteNavigation.NumeroSeguimiento),
                d.IdPaqueteNavigation.PesoKg, d.IdPaqueteNavigation.NumeroSeguimiento, FranjaDe(d));
        }
        else throw new ExcepcionNegocio(400, "Solo se pueden añadir paquetes o devoluciones.");

        paradas.Add(nueva);
        ruta.RevisadaPor = null;
        await GuardarRecorridoAsync(ruta, origen, paradas, await OpcionesLogistica.LeerAsync(bd, ct), await HoraInicioAsync(ct), ct);
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Quita una parada de una ruta planificada: vuelve a quedar sin ruta.</summary>
    public async Task QuitarParadaAsync(int idRuta, PeticionParada p, CancellationToken ct = default)
    {
        if (p.Tipo == TipoParada.Recogida) throw new ExcepcionNegocio(400, "La recogida va con su paquete: quita el paquete.");
        var ruta = await PlanificadaAsync(idRuta, ct);
        var (origen, paradas) = await ParadasDeAsync(ruta, ct);
        if (paradas.RemoveAll(x => x.Id == p.Id && (x.Tipo == p.Tipo || (p.Tipo == TipoParada.Paquete && x.Tipo == TipoParada.Recogida))) == 0)
            throw new ExcepcionNegocio(404, "Esa parada no está en la ruta.");
        if (p.Tipo == TipoParada.Paquete)
            await bd.Paquete.Where(x => x.IdPaquete == p.Id).ExecuteUpdateAsync(x => x
                .SetProperty(y => y.IdRuta, (int?)null).SetProperty(y => y.OrdenRuta, (short?)null).SetProperty(y => y.OrdenRecogida, (short?)null)
                .SetProperty(y => y.HoraEstimada, (TimeOnly?)null), ct);
        else
            await bd.Devolucion.Where(x => x.IdDevolucion == p.Id).ExecuteUpdateAsync(x => x
                .SetProperty(y => y.IdRuta, (int?)null).SetProperty(y => y.OrdenRuta, (short?)null), ct);
        ruta.RevisadaPor = null;
        await GuardarRecorridoAsync(ruta, origen, paradas, await OpcionesLogistica.LeerAsync(bd, ct), await HoraInicioAsync(ct), ct);
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>El vehículo entra en el taller: el trigger lo pone en "taller" y ya no se le asignan rutas.</summary>
    public async Task EntrarTallerAsync(int idVehiculo, PeticionTaller p, int yo, CancellationToken ct = default)
    {
        var motivo = p.Motivo?.Trim();
        if (string.IsNullOrEmpty(motivo)) throw new ExcepcionNegocio(400, "Escribe el motivo.");
        if (motivo.Length > 255) throw new ExcepcionNegocio(400, "El motivo puede tener como mucho 255 caracteres.");
        var vehiculo = await bd.Vehiculo.AsNoTracking().FirstOrDefaultAsync(v => v.IdVehiculo == idVehiculo, ct)
                       ?? throw new ExcepcionNegocio(404, "No existe ese vehículo.");
        if (vehiculo.Estado is "en_ruta" or "taller" or "baja")
            throw new ExcepcionNegocio(409, vehiculo.Estado == "en_ruta" ? "El vehículo está en ruta: espera a que vuelva." : "El vehículo ya no está disponible.");
        if (await bd.Ruta.AnyAsync(r => r.IdVehiculo == idVehiculo && r.Estado == "planificada" && r.Fecha >= Hoy, ct))
            throw new ExcepcionNegocio(409, "El vehículo tiene rutas planificadas: cámbialo en ellas antes.");
        bd.MantenimientoVehiculo.Add(new MantenimientoVehiculo
        {
            IdVehiculo = idVehiculo, FechaEntrada = Hoy, Motivo = motivo, Kilometros = vehiculo.Kilometros, RegistradoPor = yo,
        });
        await bd.SaveChangesAsync(ct);
    }

    public async Task SalirTallerAsync(int idVehiculo, PeticionSalidaTaller p, CancellationToken ct = default)
    {
        var abierto = await bd.MantenimientoVehiculo.Where(m => m.IdVehiculo == idVehiculo && m.FechaSalida == null)
                          .OrderByDescending(m => m.IdMantenimientoVehiculo).FirstOrDefaultAsync(ct)
                      ?? throw new ExcepcionNegocio(409, "Ese vehículo no está en el taller.");
        if (p.Kilometros is < 0) throw new ExcepcionNegocio(400, "Los kilómetros no pueden ser negativos.");
        abierto.FechaSalida = Hoy;
        if (p.Kilometros is { } km) abierto.Kilometros = km;
        await bd.SaveChangesAsync(ct);
    }

    public async Task CambiarDisponibilidadAsync(int idRepartidor, PeticionDisponibilidad p, CancellationToken ct = default)
    {
        if (!Disponibilidades.Contains(p.Disponibilidad)) throw new ExcepcionNegocio(400, "La disponibilidad no es válida.");
        var empleado = await bd.Empleado.FirstOrDefaultAsync(e => e.IdUsuario == idRepartidor && e.Disponibilidad != null, ct)
                       ?? throw new ExcepcionNegocio(404, "No existe ese repartidor.");
        if (p.Disponibilidad != "disponible" && await bd.Ruta.AnyAsync(r => r.IdRepartidor == idRepartidor && r.Estado == "en_curso", ct))
            throw new ExcepcionNegocio(409, "Está haciendo una ruta ahora mismo: espera a que la termine.");
        empleado.Disponibilidad = p.Disponibilidad;
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Prueba de entrega de un paquete, por su número de seguimiento.</summary>
    public async Task<PruebaEntrega> PruebaAsync(string numero, CancellationToken ct = default)
    {
        numero = numero.Trim().ToUpperInvariant();
        var p = await bd.Paquete.AsNoTracking().AsSplitQuery()
                    .Include(x => x.IdRutaNavigation).ThenInclude(r => r!.IdRepartidorNavigation).ThenInclude(e => e.IdUsuarioNavigation)
                    .Include(x => x.EventoSeguimiento).ThenInclude(e => e.IdUsuarioNavigation)
                    .Include(x => x.IncidenciaPaquete).ThenInclude(i => i.IdUsuarioNavigation)
                    .FirstOrDefaultAsync(x => x.NumeroSeguimiento == numero, ct)
                ?? throw new ExcepcionNegocio(404, "No hay ningún paquete con ese número de seguimiento.");
        return new PruebaEntrega(p.IdPaquete, p.NumeroSeguimiento, p.Estado, p.NombreDestinatario, p.FechaEntrega, p.EntregadoEn,
            p.DniReceptor, p.FirmaUrl is not null && await almacen.ExisteAsync(p.FirmaUrl, ct),
            p.IdRutaNavigation?.IdRepartidorNavigation.IdUsuarioNavigation is { } u ? Nombre(u) : null,
            p.EventoSeguimiento.OrderBy(e => e.Fecha).ThenBy(e => e.IdEvento)
                .Select(e => new EventoPrueba(e.Fecha, e.Estado, e.Origen, e.IdUsuarioNavigation is { } q ? Nombre(q) : null)).ToList(),
            p.IncidenciaPaquete.OrderByDescending(i => i.Fecha).Select(i => new IncidenciaVista(i.IdIncidenciaPaquete, i.Fecha, i.Tipo, i.Descripcion,
                i.FotoUrl is not null, i.IdUsuarioNavigation is { } q ? Nombre(q) : null)).ToList());
    }

    public async Task<(byte[] Contenido, string Tipo)> FotoIncidenciaAsync(int id, CancellationToken ct = default)
    {
        var ruta = await bd.IncidenciaPaquete.Where(i => i.IdIncidenciaPaquete == id).Select(i => i.FotoUrl).FirstOrDefaultAsync(ct);
        var foto = (ruta is null ? null : await almacen.LeerAsync(ruta, ct)) ?? throw new ExcepcionNegocio(404, "Esta incidencia no tiene foto.");
        return (foto, ruta!.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg");
    }

    public async Task<byte[]> FirmaAsync(int idPaquete, CancellationToken ct = default)
    {
        var ruta = await bd.Paquete.Where(p => p.IdPaquete == idPaquete).Select(p => p.FirmaUrl).FirstOrDefaultAsync(ct);
        return (ruta is null ? null : await almacen.LeerAsync(ruta, ct)) ?? throw new ExcepcionNegocio(404, "Este paquete no tiene firma.");
    }

    // ---------------------------------------------------------------------

    private static DateOnly Hoy => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>
    /// Lo que se puede repartir ese día. Una compra entra cuando se confirma y un envío, cuando está pagado; si lleva recogida, desde su día
    /// (y los siguientes, si no se llegó a pasar a por él). También lo que volvió al almacén sin entregar al terminar su ruta
    /// o se quitó de una ruta que aún no había salido.
    /// </summary>
    private IQueryable<Paquete> PaquetesSinRuta(DateOnly fecha) =>
        bd.Paquete.Where(p => (p.IdRuta != null && p.IdRutaNavigation!.Estado == "finalizada" && (p.Estado == "enviado" || p.Estado == "en_reparto"))
            || p.IdRuta == null && (p.Estado == "enviado" || p.Estado == "en_reparto" || (p.Estado == "en_preparacion"
            && (p.FechaRecogida == null || p.FechaRecogida <= fecha) && (p.IdPedido == null || p.IdPedidoNavigation!.Estado == "en_curso"))));

    /// <summary>Crea una ruta con el repartidor y el vehículo que elija logística. O entran todos los paquetes, o no se crea.</summary>
    public async Task<int> CrearAsync(PeticionRutaNueva p, CancellationToken ct = default)
    {
        var fecha = p.Fecha ?? Hoy;
        if (fecha < Hoy) throw new ExcepcionNegocio(400, "No se puede crear una ruta de un día que ya ha pasado.");
        if (p.Paquetes is not { Count: > 0 }) throw new ExcepcionNegocio(400, "Elige al menos un paquete.");
        var central = await AlmacenAsync(ct) ?? throw new ExcepcionNegocio(409, "No hay un almacén activo con su posición en el mapa.");
        if (!await RepartidoresLibres(fecha).AnyAsync(e => e.IdUsuario == p.IdRepartidor, ct))
            throw new ExcepcionNegocio(409, "Ese repartidor no está disponible ese día o ya tiene otra ruta.");
        if (!await VehiculosLibres(fecha).AnyAsync(v => v.IdVehiculo == p.IdVehiculo, ct))
            throw new ExcepcionNegocio(409, "Ese vehículo no está disponible ese día o ya tiene otra ruta.");
        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        var ruta = new Ruta { IdAlmacen = central.IdAlmacen, IdRepartidor = p.IdRepartidor, IdVehiculo = p.IdVehiculo, Fecha = fecha, Estado = "planificada" };
        bd.Ruta.Add(ruta);
        await bd.SaveChangesAsync(ct);
        foreach (var id in p.Paquetes.Distinct()) await AnadirParadaAsync(ruta.IdRuta, new PeticionParada(TipoParada.Paquete, id), ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
        return ruta.IdRuta;
    }

    /// <summary>De un día anterior y con algo por entregar o recoger.</summary>
    private IQueryable<Ruta> RutasAtrasadas() => bd.Ruta.Where(r => r.Fecha < Hoy && r.Estado != "finalizada"
        && (r.Paquete.Any(p => p.Estado == "en_preparacion" || p.Estado == "enviado" || p.Estado == "en_reparto")
            || r.Devolucion.Any(d => d.Estado == "pendiente")));

    /// <summary>Las que ya están en un punto, y las que hay que recoger en casa desde su día. Sin día ni punto, el cliente aún no la ha llevado.</summary>
    private IQueryable<Devolucion> DevolucionesSinRuta(DateOnly fecha) => bd.Devolucion.Where(d => d.IdRuta == null && d.Estado == "pendiente"
        && (d.IdPunto != null || d.IdPaqueteNavigation.FechaRecogida <= fecha));

    /// <summary>La franja que eligió el cliente, si se recoge en su casa.</summary>
    private static string? FranjaDe(Devolucion d) => d.IdPunto is null ? d.IdPaqueteNavigation.FranjaRecogida : null;

    /// <summary>Quien ya ha terminado su ruta de ese día puede hacer otra.</summary>
    private IQueryable<Empleado> RepartidoresLibres(DateOnly fecha) => bd.Empleado.Where(e =>
        e.Disponibilidad == "disponible" && e.IdUsuarioNavigation.Activo != false
        && !e.AusenciaEmpleadoIdUsuarioNavigation.Any(a => a.FechaInicio <= fecha && (a.FechaFin == null || a.FechaFin >= fecha))
        && !e.RutaIdRepartidorNavigation.Any(r => r.Fecha == fecha && r.Estado != "finalizada"));

    /// <summary>Hoy, solo los que están en el almacén; otro día, también los que hoy están en ruta.</summary>
    private IQueryable<Vehiculo> VehiculosLibres(DateOnly fecha)
    {
        var hoy = fecha == Hoy;
        return bd.Vehiculo.Where(v => (v.Estado == "disponible" || (!hoy && v.Estado == "en_ruta")) && !v.Ruta.Any(r => r.Fecha == fecha && r.Estado != "finalizada"));
    }

    private Task<Almacen?> AlmacenAsync(CancellationToken ct) => bd.Almacen.AsNoTracking()
        .Where(a => a.Activo != false && a.Latitud != null && a.Longitud != null).OrderBy(a => a.IdAlmacen).FirstOrDefaultAsync(ct);

    private async Task<Ruta> PlanificadaAsync(int idRuta, CancellationToken ct)
    {
        var ruta = await bd.Ruta.FirstOrDefaultAsync(r => r.IdRuta == idRuta, ct) ?? throw new ExcepcionNegocio(404, "No existe esa ruta.");
        if (ruta.Estado != "planificada") throw new ExcepcionNegocio(409, "Solo se pueden cambiar las rutas que todavía no han salido.");
        return ruta;
    }

    /// <summary>Lo que lleva una ruta: los paquetes que entrega (o recoge para entregar) y las devoluciones que recoge.</summary>
    private async Task<decimal> CargaAsync(int idRuta, CancellationToken ct) =>
        await bd.Paquete.Where(x => x.IdRuta == idRuta).SumAsync(x => x.PesoKg, ct)
        + await bd.Devolucion.Where(d => d.IdRuta == idRuta).SumAsync(d => d.IdPaqueteNavigation.PesoKg, ct);

    /// <summary>La capacidad del vehículo es un límite estricto: con lo nuevo, la ruta no puede pasar de ella.</summary>
    private async Task ComprobarSitioAsync(Ruta ruta, decimal pesoKg, CancellationToken ct)
    {
        var capacidad = await bd.Vehiculo.Where(v => v.IdVehiculo == ruta.IdVehiculo).Select(v => v.CapacidadKg).FirstAsync(ct);
        var carga = await CargaAsync(ruta.IdRuta, ct);
        if (carga + pesoKg > capacidad)
            throw new ExcepcionNegocio(409, $"No cabe: la ruta lleva {Kg(carga)} kg, esto pesa {Kg(pesoKg)} kg y el vehículo admite {Kg(capacidad)} kg.");
    }

    private static string Kg(decimal kg) => kg.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Velocidad, tiempo por parada y jornada (configuracion.jornada_reparto_horas, 8 si no está).</summary>
    private async Task<ParametrosReparto> ParametrosAsync(CriterioReparto criterio, CancellationToken ct)
    {
        var op = await OpcionesLogistica.LeerAsync(bd, ct);
        var valor = await bd.Configuracion.Where(c => c.Clave == "jornada_reparto_horas").Select(c => c.Valor).FirstOrDefaultAsync(ct);
        var horas = double.TryParse(valor?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var h) ? Math.Clamp(h, 1, 24) : 8;
        return new ParametrosReparto(op.VelocidadMediaKmh, op.MinutosPorParada, (int)Math.Round(horas * 60), criterio);
    }

    private async Task<TimeOnly> HoraInicioAsync(CancellationToken ct) =>
        TimeOnly.TryParse(await bd.Configuracion.Where(c => c.Clave == "hora_inicio_reparto").Select(c => c.Valor).FirstOrDefaultAsync(ct),
            CultureInfo.InvariantCulture, out var h) ? h : new TimeOnly(8, 0);

    /// <summary>Las paradas de una ruta en su orden, con las coordenadas que guarda su recorrido.</summary>
    private async Task<((double, double) Origen, List<Parada> Paradas)> ParadasDeAsync(Ruta ruta, CancellationToken ct)
    {
        var rec = Recorrido.DesdeJson(ruta.RecorridoPrevisto);
        var central = await AlmacenAsync(ct);
        var origen = rec?.Puntos[0] ?? (central is null ? throw new ExcepcionNegocio(409, "No hay un almacén activo con su posición en el mapa.")
            : ((double)central.Latitud!.Value, (double)central.Longitud!.Value));
        var paquetes = await bd.Paquete.AsNoTracking().Where(p => p.IdRuta == ruta.IdRuta)
            .Select(p => new { p.IdPaquete, p.Estado, p.OrdenRuta, p.OrdenRecogida, p.FranjaRecogida, p.PesoKg, p.NumeroSeguimiento }).ToListAsync(ct);
        var devoluciones = await bd.Devolucion.AsNoTracking().Where(d => d.IdRuta == ruta.IdRuta)
            .Select(d => new { d.IdDevolucion, d.OrdenRuta, d.IdPaqueteNavigation.PesoKg, d.IdPaqueteNavigation.NumeroSeguimiento }).ToListAsync(ct);
        (double, double) Punto(short? orden) => rec is not null && orden is > 0 && orden < rec.Paradas ? rec.Puntos[orden.Value] : origen;
        var paradas = paquetes.Select(p => (p.OrdenRuta, new Parada(TipoParada.Paquete, p.IdPaquete, Punto(p.OrdenRuta), p.PesoKg, p.NumeroSeguimiento,
                Atrasada: ruta.Estado == "planificada" && p.Estado == "en_reparto")))   // ya salió otro día y volvió
            .Concat(devoluciones.Select(d => (d.OrdenRuta, new Parada(TipoParada.Devolucion, d.IdDevolucion, Punto(d.OrdenRuta), d.PesoKg, d.NumeroSeguimiento))))
            .Concat(paquetes.Where(p => p.OrdenRecogida is not null)
                .Select(p => (OrdenRuta: p.OrdenRecogida, new Parada(TipoParada.Recogida, p.IdPaquete, Punto(p.OrdenRecogida), p.PesoKg, p.NumeroSeguimiento, p.FranjaRecogida))))
            .OrderBy(x => x.OrdenRuta ?? short.MaxValue).Select(x => x.Item2).ToList();
        return (origen, paradas);
    }

    /// <summary>Numera las paradas, calcula su hora estimada y guarda el recorrido (almacén, paradas, almacén).</summary>
    private async Task GuardarRecorridoAsync(Ruta ruta, (double Lat, double Lng) origen, List<Parada> paradas, OpcionesLogistica op,
        TimeOnly inicio, CancellationToken ct)
    {
        var puntos = new List<(double Lat, double Lng)> { origen };
        puntos.AddRange(paradas.Select(p => p.Punto));
        puntos.Add(origen);
        var rec = new Recorrido(puntos);
        ruta.RecorridoPrevisto = JsonSerializer.Serialize(puntos.Select(p => new[] { Math.Round(p.Lat, 6), Math.Round(p.Lng, 6) }));
        ruta.DistanciaKm = Math.Round((decimal)rec.LongitudKm, 2);

        var ids = paradas.Where(p => p.Tipo == TipoParada.Paquete).Select(p => p.Id).ToList();
        var idsDev = paradas.Where(p => p.Tipo == TipoParada.Devolucion).Select(p => p.Id).ToList();
        var paquetes = await bd.Paquete.Where(p => ids.Contains(p.IdPaquete)).ToListAsync(ct);
        var devoluciones = await bd.Devolucion.Where(d => idsDev.Contains(d.IdDevolucion)).ToListAsync(ct);
        var espera = 0.0;   // minutos: si se llega a una recogida antes de que empiece su franja, hay que esperar
        for (var i = 0; i < paradas.Count; i++)
        {
            var orden = (short)(i + 1);
            var minutos = rec.KmHastaParada(orden) / op.VelocidadMediaKmh * 60 + i * op.MinutosPorParada + espera;
            if (paradas[i].Franja is { } franja && ServicioEnvios.Franjas.TryGetValue(franja, out var horas))
            {
                var falta = (horas.Desde.ToTimeSpan() - inicio.ToTimeSpan()).TotalMinutes - minutos;
                if (falta > 0) { espera += falta; minutos += falta; }
            }
            if (paradas[i].Tipo == TipoParada.Paquete)
            {
                var p = paquetes.First(x => x.IdPaquete == paradas[i].Id);
                p.IdRuta = ruta.IdRuta;
                p.OrdenRuta = orden;
                p.HoraEstimada = inicio.AddMinutes(minutos);
            }
            else if (paradas[i].Tipo == TipoParada.Recogida)
            {
                paquetes.First(x => x.IdPaquete == paradas[i].Id).OrdenRecogida = orden;
            }
            else
            {
                var d = devoluciones.First(x => x.IdDevolucion == paradas[i].Id);
                d.IdRuta = ruta.IdRuta;
                d.OrdenRuta = orden;
            }
        }
    }

    /// <summary>Dónde se entrega (o se recoge): el punto de recogida si lo hay, si no la dirección del destinatario.</summary>
    private async Task<(double, double)?> CoordenadasAsync(Paquete p, PuntoColaborador? puntoDevolucion, CancellationToken ct)
    {
        var punto = puntoDevolucion ?? (p.TipoEntrega == "punto_recogida" ? p.IdPuntoNavigation : null);
        if (punto is { Latitud: { } lat, Longitud: { } lng }) return ((double)lat, (double)lng);
        var c = punto is not null
            ? await geo.BuscarAsync(punto.Direccion, punto.CodigoPostal, punto.Ciudad, ct)
            : await geo.BuscarAsync(p.DireccionDestino, p.CpDestino, "", ct);
        return c is null ? null : ((double)c.Latitud, (double)c.Longitud);
    }

    /// <summary>Nadie ha pasado todavía a por él y no está en el almacén: es de un vendedor o de un cliente que ha contratado la recogida.</summary>
    private static bool HayQueRecoger(Paquete p) =>
        p.DireccionOrigen is not null && p.Estado == "en_preparacion" && (p.Contenido is null || p.FechaRecogida is not null);

    /// <summary>Quién lo entrega al recogerlo: el cliente que lo envía o la empresa vendedora.</summary>
    internal static string QuienLoDa(Paquete p) => p.NombreOrigen ?? p.IdEmpresaNavigation.Nombre;

    private static string Origen(Paquete p) => $"{p.DireccionOrigen}, {p.CpOrigen}";

    private async Task<Parada?> RecogidaAsync(Paquete p, CancellationToken ct) =>
        await geo.BuscarAsync(p.DireccionOrigen!, p.CpOrigen ?? "", "", ct) is { } c
            ? new Parada(TipoParada.Recogida, p.IdPaquete, ((double)c.Latitud, (double)c.Longitud), p.PesoKg, p.NumeroSeguimiento, p.FranjaRecogida)
            : null;

    private static ExcepcionNegocio SinMapa(string numero) =>
        new(409, $"No se ha encontrado en el mapa la dirección de {numero}. Revísala y vuelve a intentarlo.");

    private static List<ParadaPlan> Paradas(Ruta r) =>
        r.Paquete.Select(p => new ParadaPlan(TipoParada.Paquete, p.IdPaquete, p.OrdenRuta ?? 0, p.NumeroSeguimiento, p.Estado, p.TipoEntrega,
                p.NombreDestinatario, Donde(p, p.TipoEntrega == "punto_recogida" ? p.IdPuntoNavigation : null), p.HoraEstimada, p.PesoKg, null, null,
                Empresa: p.IdEmpresaNavigation?.Nombre))
            .Concat(r.Devolucion.Select(d => new ParadaPlan(TipoParada.Devolucion, d.IdDevolucion, d.OrdenRuta ?? 0,
                d.IdPaqueteNavigation.NumeroSeguimiento, d.Estado, "recogida", d.IdPaqueteNavigation.NombreDestinatario,
                Donde(d.IdPaqueteNavigation, d.IdPuntoNavigation), null, d.IdPaqueteNavigation.PesoKg, null, null,
                Empresa: d.IdPaqueteNavigation.IdEmpresaNavigation?.Nombre)))
            .Concat(r.Paquete.Where(p => p.OrdenRecogida is not null).Select(p => new ParadaPlan(TipoParada.Recogida, p.IdPaquete, p.OrdenRecogida!.Value,
                p.NumeroSeguimiento, EstadoRecogida(p), "recogida", QuienLoDa(p), Origen(p), null, p.PesoKg, null, null, p.FranjaRecogida,
                p.IdEmpresaNavigation?.Nombre)))
            .OrderBy(p => p.Orden).ToList();

    /// <summary>Se da por recogido al escanear su QR, que es cuando deja de estar en preparación.</summary>
    internal static string EstadoRecogida(Paquete p) => p.Estado switch { "en_preparacion" => "pendiente", "cancelado" => "cancelado", _ => "recogida" };

    private static string Nombre(Usuario u) => $"{u.Nombre} {u.Apellidos}".Trim();

    /// <summary>Dirección de la parada: la del punto de recogida si se entrega o se recoge allí.</summary>
    private static string Donde(Paquete p, PuntoColaborador? punto) => punto is null
        ? $"{p.DireccionDestino}, {p.CpDestino}"
        : $"{punto.NombreComercial}, {punto.Direccion}, {punto.CodigoPostal}";
}
