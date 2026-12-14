using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Administracion;

public sealed record FacturaAdmin(
    int Id, string Numero, DateOnly FechaEmision, int IdCliente, string Cliente, int IdPedido, string Albaran, string FormaPago,
    decimal Total, string Estado, DateOnly? FechaVencimiento);

public sealed record LineaFacturaVista(string Concepto, decimal Cantidad, decimal PrecioUnitario, decimal IvaPorcentaje, decimal Importe);

public sealed record PagoAdmin(
    int Id, DateTime Fecha, decimal Importe, string Metodo, string Estado, string Origen, int? IdPedido, int? IdFactura, string? Factura,
    string? Cliente, int? NumeroPlazo, DateOnly? FechaPrevista, bool PuedeMarcarCobrado);

public sealed record FacturaDetalle(
    FacturaAdmin Resumen, ClienteBreve Cliente, decimal BaseImponible, decimal Iva, List<LineaFacturaVista> Lineas,
    List<PagoAdmin> Pagos, decimal Cobrado, decimal Pendiente, bool PuedeAnular, bool PuedeRegistrarPago);

public sealed record PeticionPagoFactura(decimal Importe, string? Metodo);

public sealed record FiltroPagos(string? Estado, string? Metodo, string? Origen, int Pagina = 1);

/// <summary>
/// Facturas y pagos. La factura solo se hace con el pedido entregado (también lo comprueba un trigger) y va con su albarán.
/// Cuenta lo cobrado en el pedido (tienda) y en la propia factura (pagos registrados en la oficina).
/// </summary>
public sealed class ServicioFacturas(AmasonContext bd)
{
    public static readonly string[] MetodosManuales = ["efectivo", "transferencia", "tarjeta"];

    public async Task<PaginaDe<FacturaAdmin>> ListaAsync(string? estado, string? texto, int pagina, CancellationToken ct = default)
    {
        var q = Facturas();
        if (Validaciones.Limpio(estado) is { } e)
            q = e == "sin_pagar" ? q.Where(f => f.Estado == "pendiente" || f.Estado == "vencida") : q.Where(f => f.Estado == e);
        if (Validaciones.Limpio(texto) is { } t)
            q = q.Where(f => f.Numero.Contains(t) || f.IdClienteNavigation.Nombre.Contains(t) || f.IdClienteNavigation.NifCif == t.ToUpper());
        return await ServicioPedidosAdmin.PaginarAsync(q.OrderByDescending(f => f.FechaEmision).ThenByDescending(f => f.IdFactura), pagina, Resumen, ct);
    }

    public async Task<FacturaDetalle> DetalleAsync(int id, CancellationToken ct = default)
    {
        var f = await Facturas().Include(x => x.LineaFactura).FirstOrDefaultAsync(x => x.IdFactura == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa factura.");
        var idPedido = f.IdAlbaranNavigation.IdPedido;
        var pagos = await Pagos().Where(p => p.IdFactura == id || p.IdPedido == idPedido).OrderBy(p => p.Fecha).ToListAsync(ct);
        var cobrado = pagos.Where(p => p.Estado == "pagado").Sum(p => p.Importe);
        var c = f.IdClienteNavigation;
        var abierta = f.Estado is "pendiente" or "vencida";
        return new FacturaDetalle(Resumen(f), new ClienteBreve(c.IdCliente, c.Nombre, c.NifCif, c.Email, c.Telefono, c.IdUsuario is not null),
            f.BaseImponible, f.Iva,
            f.LineaFactura.OrderBy(l => l.IdProducto is null).ThenBy(l => l.IdLineaFactura)
                .Select(l => new LineaFacturaVista(l.Concepto, l.Cantidad, l.PrecioUnitario, l.IvaPorcentaje, l.Importe)).ToList(),
            pagos.Select(VistaPago).ToList(), cobrado, Math.Max(0, f.Total - cobrado), abierta, abierta && cobrado < f.Total);
    }

    /// <summary>
    /// Factura del albarán de un pedido entregado, con los importes del pedido (productos, envío e IVA).
    /// Si lo cobrado ya cubre el total, nace pagada; si no, vence a 30 días o, con cobro acumulado, el próximo día de cobro.
    /// </summary>
    public async Task<int> CrearAsync(int idAlbaran, CancellationToken ct = default)
    {
        var a = await bd.Albaran.Include(x => x.Factura).Include(x => x.LineaAlbaran)
                    .Include(x => x.IdPedidoNavigation).ThenInclude(p => p.LineaPedido).ThenInclude(l => l.IdProductoNavigation)
                    .Include(x => x.IdPedidoNavigation).ThenInclude(p => p.IdClienteNavigation)
                    .Include(x => x.IdPedidoNavigation).ThenInclude(p => p.Paquete)
                    .AsSplitQuery().FirstOrDefaultAsync(x => x.IdAlbaran == idAlbaran, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese albarán.");
        if (a.Factura is not null) throw new ExcepcionNegocio(409, "Este albarán ya tiene factura.");
        var pedido = a.IdPedidoNavigation;
        if (pedido.Estado != "entregado") throw new ExcepcionNegocio(409, "Solo se factura un pedido entregado.");

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var cliente = pedido.IdClienteNavigation;
        var cobrado = await Cobros.CobradoAsync(bd, pedido.IdPedido, null, ct);
        var pagada = cobrado >= pedido.Total;
        var factura = new Factura
        {
            Numero = await Cobros.SiguienteNumeroAsync(bd.Factura.Select(f => f.Numero), "FAC", ct),
            IdAlbaran = idAlbaran, IdCliente = pedido.IdCliente, FechaEmision = hoy,
            BaseImponible = pedido.Subtotal + pedido.CosteEnvio, Iva = pedido.Impuestos, Total = pedido.Total,
            FormaPago = pedido.FormaPago, Estado = pagada ? "pagada" : "pendiente",
            FechaVencimiento = pagada ? null
                : cliente.ModalidadPago == "acumulado" && cliente.DiaCobro is { } dia ? Cobros.ProximoDiaCobro(hoy, dia) : hoy.AddDays(30),
        };
        foreach (var la in a.LineaAlbaran)
        {
            var lp = pedido.LineaPedido.First(l => l.IdProducto == la.IdProducto);
            factura.LineaFactura.Add(new LineaFactura
            {
                IdProducto = la.IdProducto, Concepto = lp.IdProductoNavigation.Nombre, Cantidad = la.Cantidad,
                PrecioUnitario = lp.PrecioUnitario, IvaPorcentaje = lp.IdProductoNavigation.IvaPorcentaje, Importe = lp.PrecioUnitario * la.Cantidad,
            });
        }
        if (pedido.CosteEnvio > 0)
        {
            var iva = decimal.TryParse(await bd.Configuracion.Where(c => c.Clave == "iva_general").Select(c => c.Valor).FirstOrDefaultAsync(ct),
                System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 21m;
            var aPunto = pedido.Paquete.Any(p => p.TipoEntrega == "punto_recogida");
            factura.LineaFactura.Add(new LineaFactura
            {
                Concepto = aPunto ? "Envío a un punto de recogida" : "Envío a domicilio", Cantidad = 1,
                PrecioUnitario = pedido.CosteEnvio, IvaPorcentaje = iva, Importe = pedido.CosteEnvio,
            });
        }
        bd.Factura.Add(factura);
        await bd.SaveChangesAsync(ct);
        return factura.IdFactura;
    }

    /// <summary>Anula una factura sin cobrar. Una pagada no se anula: el dinero se devuelve con un reembolso.</summary>
    public async Task AnularAsync(int id, CancellationToken ct = default)
    {
        var f = await bd.Factura.FirstOrDefaultAsync(x => x.IdFactura == id, ct) ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa factura.");
        if (f.Estado is not ("pendiente" or "vencida"))
            throw new ExcepcionNegocio(409, f.Estado == "anulada" ? "Esta factura ya está anulada." : "Una factura pagada no se anula. Si hay que devolver el dinero, hazlo con un reembolso.");
        f.Estado = "anulada";
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Pago cobrado en la oficina (en efectivo, por transferencia o con el datáfono) de una factura sin pagar.</summary>
    public async Task<int> RegistrarPagoAsync(int idFactura, PeticionPagoFactura p, CancellationToken ct = default)
    {
        var f = await bd.Factura.Include(x => x.IdAlbaranNavigation).FirstOrDefaultAsync(x => x.IdFactura == idFactura, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa factura.");
        if (f.Estado is not ("pendiente" or "vencida")) throw new ExcepcionNegocio(409, "Esta factura no tiene nada pendiente de cobro.");
        if (!MetodosManuales.Contains(p.Metodo ?? "")) throw new ExcepcionNegocio(400, "Elige cómo se ha pagado.");
        var pendiente = f.Total - await Cobros.CobradoAsync(bd, f.IdAlbaranNavigation.IdPedido, f.IdFactura, ct);
        if (p.Importe <= 0 || decimal.Round(p.Importe, 2) != p.Importe)
            throw new ExcepcionNegocio(400, "Escribe un importe mayor que 0, con dos decimales como mucho.");
        if (p.Importe > pendiente)
            throw new ExcepcionNegocio(400, $"El importe no puede ser mayor que lo pendiente ({pendiente:0.00} €).");

        var pago = new Pago { IdFactura = idFactura, Importe = p.Importe, Metodo = p.Metodo!, Estado = "pagado", Fecha = DateTime.Now };
        bd.Pago.Add(pago);
        await bd.SaveChangesAsync(ct);
        await Cobros.CerrarFacturaSiPagadaAsync(bd, f.IdAlbaranNavigation.IdPedido, ct);
        return pago.IdPago;
    }

    public async Task<PaginaDe<PagoAdmin>> PagosAsync(FiltroPagos filtro, CancellationToken ct = default)
    {
        var q = Pagos();
        if (Validaciones.Limpio(filtro.Estado) is { } e) q = q.Where(p => p.Estado == e);
        if (Validaciones.Limpio(filtro.Metodo) is { } m) q = q.Where(p => p.Metodo == m);
        q = filtro.Origen switch
        {
            "pedido" => q.Where(p => p.IdPedido != null),
            "factura" => q.Where(p => p.IdFactura != null),
            "devolucion" => q.Where(p => p.IdDevolucion != null),
            _ => q,
        };
        return await ServicioPedidosAdmin.PaginarAsync(q.OrderByDescending(p => p.Fecha).ThenByDescending(p => p.IdPago), filtro.Pagina, VistaPago, ct);
    }

    /// <summary>
    /// Un pago del pedido que se cobra fuera de la web (en efectivo al recibirlo, o la transferencia de la fecha indicada).
    /// Los pagos con tarjeta solo se cobran por REDSYS.
    /// </summary>
    public async Task MarcarCobradoAsync(int idPago, CancellationToken ct = default)
    {
        var p = await bd.Pago.Include(x => x.IdPedidoNavigation).FirstOrDefaultAsync(x => x.IdPago == idPago, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese pago.");
        if (!PuedeMarcarCobrado(p))
            throw new ExcepcionNegocio(409, p.Metodo == "tarjeta"
                ? "Los pagos con tarjeta se cobran por la pasarela: manda al cliente un enlace de pago."
                : "Solo se marcan como cobrados los pagos pendientes de un pedido activo.");
        p.Estado = "pagado";
        p.Fecha = DateTime.Now;
        await bd.SaveChangesAsync(ct);
        await Cobros.CerrarFacturaSiPagadaAsync(bd, p.IdPedido!.Value, ct);
    }

    private static bool PuedeMarcarCobrado(Pago p) =>
        p.IdPedido is not null && p.Estado == "pendiente" && p.Metodo != "tarjeta" && p.IdPedidoNavigation?.Estado is not ("cancelado" or null);

    private IQueryable<Factura> Facturas() =>
        bd.Factura.AsNoTracking().Include(f => f.IdClienteNavigation).Include(f => f.IdAlbaranNavigation);

    private IQueryable<Pago> Pagos() =>
        bd.Pago.AsNoTracking().Include(p => p.IdPedidoNavigation!).ThenInclude(x => x.IdClienteNavigation)
            .Include(p => p.IdFacturaNavigation!).ThenInclude(x => x.IdClienteNavigation);

    private static FacturaAdmin Resumen(Factura f) => new(f.IdFactura, f.Numero, f.FechaEmision, f.IdCliente, f.IdClienteNavigation.Nombre,
        f.IdAlbaranNavigation.IdPedido, f.IdAlbaranNavigation.Numero, f.FormaPago, f.Total, f.Estado, f.FechaVencimiento);

    private static PagoAdmin VistaPago(Pago p) => new(p.IdPago, p.Fecha, p.Importe, p.Metodo, p.Estado,
        p.IdPedido is not null ? "pedido" : p.IdFactura is not null ? "factura" : "devolucion",
        p.IdPedido, p.IdFactura, p.IdFacturaNavigation?.Numero,
        p.IdPedidoNavigation?.IdClienteNavigation.Nombre ?? p.IdFacturaNavigation?.IdClienteNavigation.Nombre,
        p.NumeroPlazo, p.FechaPrevista, PuedeMarcarCobrado(p));
}
