using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Logistica;

/// <summary>En qué punto está un paquete, visto desde logística.</summary>
public static class Situacion
{
    public const string SinPagar = "sin_pagar", PorConfirmar = "por_confirmar", SinRuta = "sin_ruta", Preparado = "preparado",
        EnCalle = "en_calle", EnPunto = "en_punto", Entregado = "entregado", Devuelto = "devuelto", Cancelado = "cancelado";
    public static readonly string[] Todas = [PorConfirmar, SinRuta, Preparado, EnCalle, EnPunto, Entregado, Devuelto, Cancelado, SinPagar];
}

public sealed record RutaDeEnvio(int Id, string Estado, DateOnly Fecha, int IdRepartidor, string Repartidor, string? Telefono, string Matricula);

/// <param name="Tipo">compra (de la tienda), envio (contratado por un cliente) o empresa (de una empresa colaboradora, sin pedido).</param>
public sealed record EnvioLogistica(
    int Id, string Numero, string Tipo, string Situacion, string Estado, int? IdPedido, DateTime? Fecha, string Empresa, string Destinatario,
    string? Telefono, string Direccion, string TipoEntrega, string? Punto, string? TelefonoPunto, string? Origen, DateOnly? FechaRecogida, string? Franja,
    decimal PesoKg, RutaDeEnvio? Ruta, int Incidencias);

public sealed record LineaEnvio(string Producto, int Cantidad);
public sealed record EventoEnvio(string Estado, DateTime Fecha, string? Quien);

/// <param name="Siguiente">Lo que toca: confirmar, ruta, cargar, salir, entregar, dejar, terminar o nada (null).</param>
public sealed record EnvioDetalle(EnvioLogistica Envio, string? Siguiente, string? Cliente, List<LineaEnvio> Lineas, List<EventoEnvio> Eventos, List<IncidenciaVista> Incidencias);

public sealed record EnviosPagina(PaginaDe<EnvioLogistica> Lista, Dictionary<string, int> Conteo);

public sealed record PeticionRecogida(DateOnly? Fecha, string? Franja);

/// <summary>
/// Los pedidos y envíos que lleva logística, de principio a fin y con una sola sesión: confirmar, poner en una ruta, cargar, sacar
/// y entregar. Las reglas son las mismas que para la oficina y el repartidor; aquí solo cambia quién lo hace, y queda registrado.
/// </summary>
public sealed class ServicioEnviosLogistica(AmasonContext bd, ServicioPedidosAdmin pedidos, ServicioRutas rutas, ServicioReparto reparto)
{
    private sealed class Fila
    {
        public required Paquete P { get; init; }
        public required string Situacion { get; init; }
    }

    private IQueryable<Fila> Filas() => bd.Paquete.AsNoTracking().Select(p => new Fila
    {
        P = p,
        Situacion = p.Estado == "entregado" ? "entregado" : p.Estado == "devuelto" ? "devuelto" : p.Estado == "cancelado" ? "cancelado"
            : p.Estado == "en_punto_recogida" ? "en_punto"
            : p.IdRuta != null && p.IdRutaNavigation!.Estado == "en_curso" ? "en_calle"
            : p.Estado == "en_preparacion" && p.IdPedido != null && p.IdPedidoNavigation!.Estado == "pendiente"
                ? (p.IdPedidoNavigation.FormaPago == "tarjeta" && !p.IdPedidoNavigation.Pago.Any(g => g.Estado == "pagado") ? "sin_pagar" : "por_confirmar")
            : p.IdRuta != null && p.IdRutaNavigation!.Estado == "planificada" ? "preparado"
            : "sin_ruta",
    });

    /// <param name="situacion">Una de Situacion.Todas, o vacío para todas.</param>
    /// <param name="q">Número de seguimiento, destinatario, dirección o empresa.</param>
    public async Task<EnviosPagina> ListarAsync(string? situacion, string? q, int pagina, CancellationToken ct = default)
    {
        if (!string.IsNullOrEmpty(situacion) && !Situacion.Todas.Contains(situacion)) throw new ExcepcionNegocio(400, "Esa situación no existe.");
        var filas = Filas();
        if (Validaciones.Limpio(q) is { } texto)
            filas = filas.Where(f => f.P.NumeroSeguimiento.Contains(texto) || f.P.NombreDestinatario.Contains(texto)
                                     || f.P.DireccionDestino.Contains(texto) || f.P.IdEmpresaNavigation.Nombre.Contains(texto));
        var conteo = await filas.GroupBy(f => f.Situacion).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.N, ct);
        if (!string.IsNullOrEmpty(situacion)) filas = filas.Where(f => f.Situacion == situacion);
        const int porPagina = 25;
        var total = await filas.CountAsync(ct);
        var paginas = Math.Max(1, (int)Math.Ceiling(total / (double)porPagina));
        pagina = Math.Clamp(pagina, 1, paginas);
        var lista = await Vista(filas.OrderByDescending(f => f.P.IdPaquete).Skip((pagina - 1) * porPagina).Take(porPagina)).ToListAsync(ct);
        return new EnviosPagina(new PaginaDe<EnvioLogistica>(lista, total, pagina, paginas), conteo);
    }

    public async Task<EnvioDetalle> DetalleAsync(string numero, CancellationToken ct = default)
    {
        var texto = numero.Trim();
        var arriba = texto.ToUpperInvariant();
        var filas = Filas().Where(f => f.P.NumeroSeguimiento == arriba || f.P.CodigoQr == texto);
        var e = await Vista(filas).FirstOrDefaultAsync(ct) ?? throw new ExcepcionNegocio(404, "No hay ningún envío con ese número. Revisa que esté bien escrito.");
        var mas = await bd.Paquete.AsNoTracking().AsSplitQuery().Where(p => p.IdPaquete == e.Id).Select(p => new
        {
            Cliente = p.IdPedidoNavigation == null ? null : p.IdPedidoNavigation.IdClienteNavigation.Nombre,
            p.OrdenRecogida,
            Revisada = p.IdRutaNavigation != null && p.IdRutaNavigation.RevisadaPor != null,
            Lineas = p.LineaPedido.Select(l => new LineaEnvio(l.IdProductoNavigation.Nombre, l.Cantidad)).ToList(),
            // Por orden de registro: la hora del primero la pone la base de datos y la de los demás, la API
            Eventos = p.EventoSeguimiento.OrderBy(x => x.IdEvento)
                .Select(x => new EventoEnvio(x.Estado, x.Fecha, x.IdUsuarioNavigation == null ? null : x.IdUsuarioNavigation.Nombre + " " + (x.IdUsuarioNavigation.Apellidos ?? ""))).ToList(),
            Incidencias = p.IncidenciaPaquete.OrderByDescending(i => i.Fecha).Select(i => new IncidenciaVista(i.IdIncidenciaPaquete, i.Fecha, i.Tipo, i.Descripcion, i.FotoUrl != null,
                i.IdUsuarioNavigation == null ? null : i.IdUsuarioNavigation.Nombre + " " + (i.IdUsuarioNavigation.Apellidos ?? ""))).ToList(),
        }).FirstAsync(ct);
        return new EnvioDetalle(e, Siguiente(e, mas.OrdenRecogida is not null), mas.Cliente, mas.Lineas, mas.Eventos, mas.Incidencias);
    }

    /// <summary>Lo único que tiene sentido hacer ahora con el paquete.</summary>
    internal static string? Siguiente(EnvioLogistica e, bool seRecogePorElCamino) => e.Situacion switch
    {
        Situacion.PorConfirmar => "confirmar",
        Situacion.SinRuta => "ruta",
        Situacion.Preparado when e.Ruta!.Fecha > DateOnly.FromDateTime(DateTime.Now) => null,   // sale otro día
        Situacion.Preparado => e.Estado == "en_preparacion" && !seRecogePorElCamino ? "cargar" : "salir",
        Situacion.EnCalle when e.Estado != "en_reparto" => "cargar",
        Situacion.EnCalle => e.TipoEntrega == "punto_recogida" ? "dejar" : "entregar",
        Situacion.Entregado or Situacion.EnPunto when e.Ruta?.Estado == "en_curso" => "terminar",
        _ => null,
    };

    private static IQueryable<EnvioLogistica> Vista(IQueryable<Fila> filas) => filas.Select(f => new EnvioLogistica(
        f.P.IdPaquete, f.P.NumeroSeguimiento,
        f.P.IdPedidoNavigation == null ? "empresa" : f.P.IdPedidoNavigation.Tipo, f.Situacion, f.P.Estado, f.P.IdPedido,
        f.P.IdPedidoNavigation == null ? null : f.P.IdPedidoNavigation.Fecha, f.P.IdEmpresaNavigation.Nombre, f.P.NombreDestinatario, f.P.TelefonoDestino,
        f.P.TipoEntrega == "punto_recogida" && f.P.IdPuntoNavigation != null
            ? f.P.IdPuntoNavigation.Direccion + ", " + f.P.IdPuntoNavigation.CodigoPostal : f.P.DireccionDestino + ", " + f.P.CpDestino,
        f.P.TipoEntrega, f.P.IdPuntoNavigation == null ? null : f.P.IdPuntoNavigation.NombreComercial,
        f.P.IdPuntoNavigation == null ? null : f.P.IdPuntoNavigation.Telefono,
        f.P.DireccionOrigen == null || (f.P.Contenido != null && f.P.FechaRecogida == null) ? null : f.P.DireccionOrigen + ", " + f.P.CpOrigen,
        f.P.FechaRecogida, f.P.FranjaRecogida, f.P.PesoKg,
        f.P.IdRutaNavigation == null ? null : new RutaDeEnvio(f.P.IdRutaNavigation.IdRuta, f.P.IdRutaNavigation.Estado, f.P.IdRutaNavigation.Fecha,
            f.P.IdRutaNavigation.IdRepartidor,
            f.P.IdRutaNavigation.IdRepartidorNavigation.IdUsuarioNavigation.Nombre + " " + (f.P.IdRutaNavigation.IdRepartidorNavigation.IdUsuarioNavigation.Apellidos ?? ""),
            f.P.IdRutaNavigation.IdRepartidorNavigation.IdUsuarioNavigation.Telefono, f.P.IdRutaNavigation.IdVehiculoNavigation.Matricula),
        f.P.IncidenciaPaquete.Count));

    // ---------------------------------------------------------------------

    /// <summary>Confirma la compra del paquete: sale el stock y ya se puede repartir. Una con tarjeta tiene que estar pagada.</summary>
    public async Task ConfirmarAsync(int yo, int id, CancellationToken ct = default)
    {
        var situacion = await Filas().Where(f => f.P.IdPaquete == id).Select(f => new { f.Situacion, f.P.IdPedido }).FirstOrDefaultAsync(ct) ?? throw NoExiste();
        if (situacion.Situacion == Situacion.SinPagar) throw new ExcepcionNegocio(409, "El cliente todavía no ha pagado este pedido.");
        if (situacion.Situacion != Situacion.PorConfirmar) throw new ExcepcionNegocio(409, "Este pedido ya está confirmado.");
        await pedidos.ConfirmarAsync(yo, situacion.IdPedido!.Value, ct);
    }

    /// <summary>Cancela el pedido entero del paquete. Lo cobrado con tarjeta se devuelve al cliente.</summary>
    public async Task CancelarAsync(int yo, int id, CancellationToken ct = default)
    {
        var p = await bd.Paquete.AsNoTracking().Where(x => x.IdPaquete == id).Select(x => new { x.IdPedido, x.Estado }).FirstOrDefaultAsync(ct) ?? throw NoExiste();
        if (p.IdPedido is not { } idPedido) throw new ExcepcionNegocio(409, "Este paquete es de una empresa y no tiene pedido que cancelar.");
        await pedidos.CancelarAsync(yo, idPedido, ct);
    }

    /// <summary>Cambia el día o la franja de una recogida que todavía no está en ninguna ruta. Desde hoy, no como el cliente, que elige desde mañana.</summary>
    public async Task CambiarRecogidaAsync(int id, PeticionRecogida p, CancellationToken ct = default)
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        if (p.Fecha is not { } dia || dia < hoy || dia > hoy.AddDays(ServicioEnvios.DiasParaRecoger))
            throw new ExcepcionNegocio(400, $"Elige un día entre hoy y dentro de {ServicioEnvios.DiasParaRecoger} días.");
        if (p.Franja is null || !ServicioEnvios.Franjas.ContainsKey(p.Franja)) throw new ExcepcionNegocio(400, "Elige la franja: por la mañana o por la tarde.");
        if (await bd.Paquete.Where(x => x.IdPaquete == id && x.FechaRecogida != null && x.IdRuta == null && x.Estado == "en_preparacion")
                .ExecuteUpdateAsync(x => x.SetProperty(y => y.FechaRecogida, dia).SetProperty(y => y.FranjaRecogida, p.Franja), ct) == 0)
            throw new ExcepcionNegocio(409, "Este envío no tiene una recogida que se pueda cambiar.");
    }

    /// <summary>Carga en la furgoneta un paquete (o lo recoge, si va por el camino). Si va a un punto y ya está en reparto, lo deja allí.</summary>
    public async Task<ResultadoEscaneo> EscanearAsync(int yo, int id, CancellationToken ct = default)
    {
        var numero = await bd.Paquete.Where(p => p.IdPaquete == id).Select(p => p.NumeroSeguimiento).FirstOrDefaultAsync(ct) ?? throw NoExiste();
        return await reparto.EscanearAsync(new PeticionEscaneo(numero), yo, ct, oficina: true);
    }

    /// <summary>Carga de una vez todo lo que sale del almacén en esa ruta. Devuelve cuántos ha cargado.</summary>
    public async Task<int> CargarRutaAsync(int yo, int idRuta, CancellationToken ct = default)
    {
        if (!await bd.Ruta.AnyAsync(r => r.IdRuta == idRuta, ct)) throw new ExcepcionNegocio(404, "No existe esa ruta.");
        var numeros = await bd.Paquete.Where(p => p.IdRuta == idRuta && p.Estado == "en_preparacion" && p.OrdenRecogida == null)
            .OrderBy(p => p.OrdenRuta).Select(p => p.NumeroSeguimiento).ToListAsync(ct);
        foreach (var numero in numeros) await reparto.EscanearAsync(new PeticionEscaneo(numero), yo, ct, oficina: true);
        return numeros.Count;
    }

    /// <summary>Saca la ruta a la calle. Si nadie la había revisado, la revisa quien la saca.</summary>
    public async Task<ResultadoInicio> SalirAsync(int yo, int idRuta, CancellationToken ct = default)
    {
        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        if (await bd.Ruta.AnyAsync(r => r.IdRuta == idRuta && r.Estado == "planificada" && r.RevisadaPor == null, ct)) await rutas.RevisarAsync(idRuta, yo, ct);
        var resultado = await reparto.EmpezarAsync(idRuta, yo, ct, oficina: true);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
        return resultado;
    }

    private static ExcepcionNegocio NoExiste() => new(404, "No existe ese envío.");
}
