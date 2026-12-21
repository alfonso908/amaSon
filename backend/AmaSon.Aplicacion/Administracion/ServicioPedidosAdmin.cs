using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AmaSon.Aplicacion.Administracion;

public sealed record PaginaDe<T>(List<T> Elementos, int Total, int Pagina, int Paginas);

public sealed record FiltroPedidosAdmin(string? Estado, string? Canal, string? Q, int Pagina = 1);

public sealed record PedidoAdmin(
    int Id, DateTime Fecha, int IdCliente, string Cliente, string Canal, string Estado, string FormaPago, decimal Total, string EstadoPago,
    string? Albaran, string? Factura);

public sealed record ClienteBreve(int Id, string Nombre, string NifCif, string Email, string? Telefono, bool TieneCuenta);

public sealed record DocumentoBreve(int Id, string Numero, DateOnly Fecha, string? Estado);

public sealed record PedidoAdminDetalle(
    PedidoAdmin Resumen, ClienteBreve Cliente, decimal Subtotal, decimal CosteEnvio, decimal Impuestos,
    List<LineaPedidoVista> Lineas, List<PaqueteVista> Paquetes, List<PagoVista> Pagos,
    string? RegistradoPor, string? RevisadoPor, DocumentoBreve? Albaran, DocumentoBreve? Factura,
    bool PuedeConfirmar, bool PuedeCancelar, bool PuedeHacerAlbaran, bool PuedeEnviarEnlacePago);

public sealed record LineaNueva(int IdProducto, int Cantidad);

public sealed record PeticionPedidoTelefono(int IdCliente, List<LineaNueva>? Lineas, PeticionPedido Pedido);

public sealed record AlbaranAdmin(int Id, string Numero, DateOnly Fecha, int IdPedido, string Cliente, string EstadoPedido, DocumentoBreve? Factura, bool PuedeFacturar);

public sealed record LineaAlbaranVista(int IdProducto, string Sku, string Nombre, int Cantidad);

public sealed record AlbaranDetalle(AlbaranAdmin Resumen, string? Observaciones, List<LineaAlbaranVista> Lineas, PaqueteVista? Entrega);

/// <summary>
/// Pedidos, desde la oficina: se revisan y confirman a mano (al confirmar sale el stock, por trigger), se registran
/// los que llegan por teléfono y se hace el albarán. Un albarán por pedido, con todo lo pedido.
/// </summary>
public sealed class ServicioPedidosAdmin(AmasonContext bd, ServicioPedidos pedidos, CorreoSistema correo, ILogger<ServicioPedidosAdmin> log)
{
    public const int PorPagina = 25;

    public async Task<PaginaDe<PedidoAdmin>> ListaAsync(FiltroPedidosAdmin f, CancellationToken ct = default)
    {
        var q = Consulta();
        if (Validaciones.Limpio(f.Estado) is { } estado) q = q.Where(x => x.Estado == estado);
        if (Validaciones.Limpio(f.Canal) is { } canal) q = q.Where(x => x.Canal == canal);
        if (Validaciones.Limpio(f.Q) is { } texto)
            q = int.TryParse(texto, out var id)
                ? q.Where(x => x.IdPedido == id)
                : q.Where(x => x.IdClienteNavigation.Nombre.Contains(texto) || x.IdClienteNavigation.NifCif == texto.ToUpper());
        return await PaginarAsync(q.OrderByDescending(x => x.Fecha), f.Pagina, Resumen, ct);
    }

    public async Task<PedidoAdminDetalle> DetalleAsync(int id, CancellationToken ct = default)
    {
        var x = await Consulta().Include(p => p.RegistradoPorNavigation!).ThenInclude(e => e.IdUsuarioNavigation)
                    .Include(p => p.RevisadoPorNavigation!).ThenInclude(e => e.IdUsuarioNavigation)
                    .AsSplitQuery().FirstOrDefaultAsync(p => p.IdPedido == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese pedido.");
        var paquetes = await bd.Paquete.AsNoTracking().Where(p => p.IdPedido == id).Include(p => p.IdPuntoNavigation).ToListAsync(ct);
        var albaran = x.Albaran.FirstOrDefault();
        var c = x.IdClienteNavigation;
        var activo = x.Estado != "cancelado";
        return new PedidoAdminDetalle(
            Resumen(x), new ClienteBreve(c.IdCliente, c.Nombre, c.NifCif, c.Email, c.Telefono, c.IdUsuario is not null),
            x.Subtotal, x.CosteEnvio, x.Impuestos,
            x.LineaPedido.Select(l =>
            {
                var precio = ServicioCatalogo.ConIva(l.PrecioUnitario, l.IdProductoNavigation.IvaPorcentaje);
                return new LineaPedidoVista(l.IdProducto, l.IdProductoNavigation.Nombre, l.Cantidad, precio, precio * l.Cantidad);
            }).ToList(),
            paquetes.Select(Entrega).ToList(),
            x.Pago.OrderBy(p => p.NumeroPlazo ?? 0).ThenBy(p => p.IdPago)
                .Select(p => new PagoVista(p.IdPago, p.Importe, p.Metodo, p.Estado, p.NumeroPlazo, p.FechaPrevista, p.Fecha)).ToList(),
            Nombre(x.RegistradoPorNavigation?.IdUsuarioNavigation), Nombre(x.RevisadoPorNavigation?.IdUsuarioNavigation),
            albaran is null ? null : new DocumentoBreve(albaran.IdAlbaran, albaran.Numero, albaran.Fecha, null),
            albaran?.Factura is { } fa ? new DocumentoBreve(fa.IdFactura, fa.Numero, fa.FechaEmision, fa.Estado) : null,
            x.Estado == "pendiente",
            x.Estado is "pendiente" or "en_curso",
            albaran is null && x.Tipo == "compra" && x.Estado is "en_curso" or "entregado",
            activo && c.IdUsuario is not null && ServicioPedidos.PagoQueToca(x.Pago) is not null);
    }

    public Task<int> CrearPorTelefonoAsync(int idEmpleado, PeticionPedidoTelefono p, CancellationToken ct = default) =>
        pedidos.CrearPorTelefonoAsync(idEmpleado, p.IdCliente,
            (p.Lineas ?? []).Select(l => (l.IdProducto, l.Cantidad)).ToList(), p.Pedido, ct);

    /// <summary>Revisado y confirmado: pasa a "en curso" y el trigger saca el stock (si no hay bastante, la base de datos lo para).</summary>
    public async Task ConfirmarAsync(int idEmpleado, int id, CancellationToken ct = default)
    {
        var x = await bd.Pedido.FirstOrDefaultAsync(p => p.IdPedido == id, ct) ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese pedido.");
        if (x.Estado != "pendiente")
            throw new ExcepcionNegocio(409, "Solo se confirman los pedidos pendientes de revisar.");
        var stock = await Tienda.AvisosEmpresa.StockDePedidoAsync(bd, id, ct);
        x.Estado = "en_curso";
        x.RevisadoPor = idEmpleado;
        await bd.SaveChangesAsync(ct);
        // Aviso a las empresas cuyos productos se han agotado o quedan pocos. El pedido ya está confirmado: si el aviso falla, solo se anota
        try
        {
            await Tienda.AvisosEmpresa.StockAsync(bd, stock, ct);
            await bd.SaveChangesAsync(ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning(e, "No se ha podido avisar del stock a las empresas del pedido {Pedido}", id);
        }
    }

    /// <summary>Cancela un pedido pendiente o en curso. Si estaba en curso, el stock vuelve (trigger). Lo cobrado con tarjeta se devuelve.</summary>
    public async Task CancelarAsync(int idEmpleado, int id, CancellationToken ct = default)
    {
        var x = await pedidos.Pedidos().FirstOrDefaultAsync(p => p.IdPedido == id, ct) ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese pedido.");
        if (x.Estado is not ("pendiente" or "en_curso"))
            throw new ExcepcionNegocio(409, x.Estado == "cancelado" ? "Este pedido ya está cancelado." : "Un pedido entregado no se cancela: se hace una devolución.");
        x.RevisadoPor ??= idEmpleado;
        await pedidos.CancelarPedidoAsync(x, idEmpleado, ct);
    }

    /// <summary>
    /// Manda al cliente un correo con el enlace a su pedido en Mis pedidos, donde paga con tarjeta. Solo para clientes con cuenta:
    /// no hay forma de pagar sin iniciar sesión.
    /// </summary>
    public async Task EnviarEnlacePagoAsync(int id, CancellationToken ct = default)
    {
        var x = await pedidos.Pedidos().Include(p => p.IdClienteNavigation).FirstOrDefaultAsync(p => p.IdPedido == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese pedido.");
        var pago = (x.Estado == "cancelado" ? null : ServicioPedidos.PagoQueToca(x.Pago))
                   ?? throw new ExcepcionNegocio(409, "Este pedido no tiene ningún pago con tarjeta pendiente ahora.");
        var c = x.IdClienteNavigation;
        if (c.IdUsuario is null)
            throw new ExcepcionNegocio(409, "Este cliente no tiene cuenta en la web, así que no puede pagar con un enlace. Registra el pago a mano cuando pague.");
        var enlace = $"{correo.UrlWeb}/cuenta/pedidos/{id}";
        try
        {
            await correo.EnviarAsync(c.Email, $"Pago pendiente de tu pedido {id} en amaSón",
                $"Hola, {c.Nombre}:\n\nTienes un pago pendiente de {pago.Importe:0.00} € del pedido {id}. " +
                $"Para pagarlo con tarjeta, entra en tu cuenta con este enlace y pulsa «Pagar ahora»:\n\n{enlace}\n\n" +
                "Si ya lo has pagado, ignora este correo.\n\namaSón", ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "No se ha podido enviar el enlace de pago del pedido {Pedido}", id);
            throw new ExcepcionNegocio(502, "No se ha podido enviar el correo. Inténtalo de nuevo en unos minutos.");
        }
    }

    // ---- Albaranes ----

    /// <summary>El albarán de un pedido confirmado, con todo lo pedido. Solo uno por pedido.</summary>
    public async Task<int> CrearAlbaranAsync(int idPedido, string? observaciones, CancellationToken ct = default)
    {
        var x = await bd.Pedido.Include(p => p.LineaPedido).Include(p => p.Albaran).FirstOrDefaultAsync(p => p.IdPedido == idPedido, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese pedido.");
        if (x.Albaran.Count > 0) throw new ExcepcionNegocio(409, "Este pedido ya tiene albarán.");
        if (x.Tipo != "compra" || x.Estado is not ("en_curso" or "entregado"))
            throw new ExcepcionNegocio(409, "El albarán se hace cuando el pedido está confirmado.");
        var notas = Validaciones.Limpio(observaciones);
        if (notas?.Length > 2000) throw new ExcepcionNegocio(400, "Las observaciones pueden tener como mucho 2000 caracteres.");

        var albaran = new Albaran
        {
            Numero = await Cobros.SiguienteNumeroAsync(bd.Albaran.Select(a => a.Numero), "ALB", ct),
            IdPedido = idPedido, Fecha = DateOnly.FromDateTime(DateTime.Today), Observaciones = notas,
        };
        foreach (var l in x.LineaPedido)
            albaran.LineaAlbaran.Add(new LineaAlbaran { IdProducto = l.IdProducto, Cantidad = l.Cantidad });
        bd.Albaran.Add(albaran);
        await bd.SaveChangesAsync(ct);
        return albaran.IdAlbaran;
    }

    public async Task<PaginaDe<AlbaranAdmin>> AlbaranesAsync(string? texto, string? pendientes, int pagina, CancellationToken ct = default)
    {
        var q = Albaranes();
        if (Validaciones.Limpio(texto) is { } t)
            q = int.TryParse(t, out var id)
                ? q.Where(a => a.IdPedido == id)
                : q.Where(a => a.Numero.Contains(t) || a.IdPedidoNavigation.IdClienteNavigation.Nombre.Contains(t));
        if (pendientes == "facturar") q = q.Where(a => a.Factura == null && a.IdPedidoNavigation.Estado == "entregado");
        return await PaginarAsync(q.OrderByDescending(a => a.Fecha).ThenByDescending(a => a.IdAlbaran), pagina, ResumenAlbaran, ct);
    }

    public async Task<AlbaranDetalle> AlbaranAsync(int id, CancellationToken ct = default)
    {
        var a = await Albaranes().Include(x => x.LineaAlbaran).ThenInclude(l => l.IdProductoNavigation)
                    .FirstOrDefaultAsync(x => x.IdAlbaran == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese albarán.");
        var paquete = await bd.Paquete.AsNoTracking().Include(p => p.IdPuntoNavigation).FirstOrDefaultAsync(p => p.IdPedido == a.IdPedido, ct);
        return new AlbaranDetalle(ResumenAlbaran(a), a.Observaciones,
            a.LineaAlbaran.OrderBy(l => l.IdProductoNavigation.Nombre)
                .Select(l => new LineaAlbaranVista(l.IdProducto, l.IdProductoNavigation.Sku, l.IdProductoNavigation.Nombre, l.Cantidad)).ToList(),
            paquete is null ? null : Entrega(paquete));
    }

    // ---- Comunes ----

    internal static async Task<PaginaDe<TVista>> PaginarAsync<TEntidad, TVista>(IQueryable<TEntidad> q, int pagina, Func<TEntidad, TVista> vista, CancellationToken ct)
    {
        var total = await q.CountAsync(ct);
        var paginas = Math.Max(1, (int)Math.Ceiling(total / (double)PorPagina));
        pagina = Math.Clamp(pagina, 1, paginas);
        var elementos = await q.Skip((pagina - 1) * PorPagina).Take(PorPagina).ToListAsync(ct);
        return new PaginaDe<TVista>(elementos.Select(vista).ToList(), total, pagina, paginas);
    }

    internal static string? Nombre(Usuario? u) => u is null ? null : $"{u.Nombre} {u.Apellidos}".Trim();

    /// <summary>La entrega del paquete, con el QR de su etiqueta y sin el código de recogida (la oficina no lo necesita).</summary>
    internal static PaqueteVista Entrega(Paquete p) => new(p.NumeroSeguimiento, p.Estado, p.TipoEntrega,
        p.IdPuntoNavigation is { } pt ? $"{pt.NombreComercial}, {pt.Direccion}, {pt.Ciudad}" : $"{p.NombreDestinatario}, {p.DireccionDestino} ({p.CpDestino})",
        null, p.FechaEstimada, CodigoQr: p.Estado is "cancelado" or "devuelto" ? null : p.CodigoQr, Origen: ServicioPedidos.OrigenDe(p));

    private IQueryable<Pedido> Consulta() =>
        pedidos.Pedidos().AsNoTracking().Include(p => p.IdClienteNavigation).Include(p => p.Albaran).ThenInclude(a => a.Factura).AsSplitQuery();

    private IQueryable<Albaran> Albaranes() =>
        bd.Albaran.AsNoTracking().Include(a => a.Factura).Include(a => a.IdPedidoNavigation).ThenInclude(p => p.IdClienteNavigation);

    private static PedidoAdmin Resumen(Pedido x)
    {
        var a = x.Albaran.FirstOrDefault();
        return new PedidoAdmin(x.IdPedido, x.Fecha, x.IdCliente, x.IdClienteNavigation.Nombre, x.Canal, x.Estado, x.FormaPago, x.Total,
            ServicioPedidos.EstadoPago(x), a?.Numero, a?.Factura?.Numero);
    }

    private static AlbaranAdmin ResumenAlbaran(Albaran a) => new(a.IdAlbaran, a.Numero, a.Fecha, a.IdPedido,
        a.IdPedidoNavigation.IdClienteNavigation.Nombre, a.IdPedidoNavigation.Estado,
        a.Factura is { } f ? new DocumentoBreve(f.IdFactura, f.Numero, f.FechaEmision, f.Estado) : null,
        a.Factura is null && a.IdPedidoNavigation.Estado == "entregado");
}
