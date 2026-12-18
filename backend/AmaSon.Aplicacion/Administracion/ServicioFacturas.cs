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
    string? Cliente, int? NumeroPlazo, DateOnly? FechaPrevista, bool PuedeMarcarCobrado, bool PuedeDevolver);

public sealed record FacturaDetalle(
    FacturaAdmin Resumen, ClienteBreve Cliente, decimal BaseImponible, decimal Iva, List<LineaFacturaVista> Lineas,
    List<PagoAdmin> Pagos, decimal Cobrado, decimal Pendiente, bool PuedeAnular, bool PuedeRegistrarPago,
    Oficina.SitioArchivo? Archivo = null);

public sealed record PeticionPagoFactura(decimal Importe, string? Metodo);

public sealed record LineaManual(string? Concepto, decimal Cantidad, decimal PrecioUnitario, decimal? IvaPorcentaje);

/// <summary>Lo que se puede poner en una línea de factura: un producto, una tarifa de envío o un concepto ya usado.</summary>
/// <param name="Tipo">producto, envio o anterior.</param>
/// <param name="Precio">Sin IVA.</param>
public sealed record ConceptoFactura(string Tipo, string Concepto, string? Detalle, decimal Precio, decimal IvaPorcentaje);

/// <param name="Archivo">Dónde guardar el PDF, si no se quiere en la carpeta de siempre.</param>
public sealed record PeticionFacturaManual(int IdCliente, string FormaPago, List<LineaManual>? Lineas, string? Observaciones, Oficina.PeticionArchivar? Archivo = null);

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

    public static readonly string[] FormasPagoFactura = ["tarjeta", "efectivo", "plazos", "fecha_indicada", "fraccionado"];

    /// <summary>Busca en la base de datos qué poner en una línea: productos (nombre o SKU), tarifas de envío y conceptos ya facturados.</summary>
    public async Task<List<ConceptoFactura>> BuscarConceptosAsync(string? texto, CancellationToken ct = default)
    {
        var t = Validaciones.Limpio(texto);
        if (t is null || t.Length < 2) return [];
        var productos = await bd.Producto.AsNoTracking()
            .Where(p => p.Activo != false && p.Precio != null && (p.Nombre.Contains(t) || p.Sku.Contains(t)))
            .OrderBy(p => p.Nombre).Take(6)
            .Select(p => new ConceptoFactura("producto", p.Nombre, p.Sku, p.Precio!.Value, p.IvaPorcentaje))
            .ToListAsync(ct);
        // Pocas tarifas: el texto se arma y se filtra aquí
        var tarifas = (await bd.Tarifa.AsNoTracking().Where(x => x.Activa != false).OrderBy(x => x.TipoEnvio).ThenBy(x => x.PesoMaxKg).ToListAsync(ct))
            .Select(x => new ConceptoFactura("envio", $"Envío de {x.TipoEnvio} {x.Tamano}", $"hasta {x.PesoMaxKg:0.##} kg", x.Precio, 21m))
            .Where(c => $"{c.Concepto} {c.Detalle} envio".Contains(t, StringComparison.CurrentCultureIgnoreCase)).Take(4);
        var anteriores = await bd.LineaFactura.AsNoTracking()
            .Where(l => l.IdProducto == null && l.Concepto.Contains(t))
            .OrderByDescending(l => l.IdLineaFactura).Take(30)
            .Select(l => new ConceptoFactura("anterior", l.Concepto, null, l.PrecioUnitario, l.IvaPorcentaje))
            .ToListAsync(ct);
        var vistos = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
        return productos.Concat(tarifas).Concat(anteriores).Where(c => vistos.Add(c.Concepto)).Take(10).ToList();
    }

    private const decimal TotalMaximo = 99_999_999.99m;   // lo que cabe en factura.total, DECIMAL(10,2)

    /// <summary>
    /// Factura escrita a mano para un cliente. El esquema exige que toda factura cuelgue de un albarán de un pedido entregado,
    /// así que se crean por detrás un pedido ya entregado (por teléfono, sin productos ni paquete, sin mover stock) y su albarán.
    /// </summary>
    public async Task<int> CrearManualAsync(int yo, PeticionFacturaManual p, CancellationToken ct = default)
    {
        var cliente = await bd.Cliente.FirstOrDefaultAsync(c => c.IdCliente == p.IdCliente, ct)
                      ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese cliente.");
        if (cliente.Activo == false) throw new ExcepcionNegocio(409, "Ese cliente está dado de baja.");
        if (!FormasPagoFactura.Contains(p.FormaPago)) throw new ExcepcionNegocio(400, "Elige una forma de pago válida.");
        if (p.Lineas is not { Count: > 0 and <= 30 }) throw new ExcepcionNegocio(400, "La factura tiene que llevar entre 1 y 30 líneas.");
        if (!await bd.Empleado.AnyAsync(e => e.IdUsuario == yo, ct)) throw new ExcepcionNegocio(403, "Solo un trabajador puede hacer facturas.");
        var observaciones = ServicioFichas.Texto(p.Observaciones, 500, "las observaciones");

        var ivaGeneral = decimal.TryParse(await bd.Configuracion.Where(c => c.Clave == "iva_general").Select(c => c.Valor).FirstOrDefaultAsync(ct),
            System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 21m;
        var lineas = new List<LineaFactura>();
        foreach (var l in p.Lineas)
        {
            var concepto = Validaciones.Limpio(l.Concepto) ?? throw new ExcepcionNegocio(400, "Cada línea necesita su concepto.");
            if (concepto.Length > 200) throw new ExcepcionNegocio(400, "El concepto puede tener como mucho 200 caracteres.");
            if (l.Cantidad is <= 0 or > 100000) throw new ExcepcionNegocio(400, "La cantidad tiene que ser mayor que cero.");
            if (decimal.Round(l.Cantidad, 2) != l.Cantidad) throw new ExcepcionNegocio(400, "La cantidad puede tener como mucho dos decimales.");
            if (l.PrecioUnitario is < 0 or > 1000000) throw new ExcepcionNegocio(400, "El precio tiene que estar entre 0 y 1.000.000 €.");
            var iva = l.IvaPorcentaje ?? ivaGeneral;
            var precio = Math.Round(l.PrecioUnitario, 2, MidpointRounding.AwayFromZero);
            if (iva is < 0 or > 100) throw new ExcepcionNegocio(400, "El IVA tiene que estar entre 0 y 100 %.");
            if (decimal.Round(iva, 2) != iva) throw new ExcepcionNegocio(400, "El IVA puede tener como mucho dos decimales.");
            lineas.Add(new LineaFactura
            {
                Concepto = concepto, Cantidad = l.Cantidad, PrecioUnitario = precio, IvaPorcentaje = iva,
                Importe = Math.Round(l.Cantidad * precio, 2, MidpointRounding.AwayFromZero),
            });
        }
        var baseImponible = lineas.Sum(l => l.Importe);
        var cuotaIva = lineas.Sum(l => Math.Round(l.Importe * l.IvaPorcentaje / 100, 2, MidpointRounding.AwayFromZero));
        if (baseImponible + cuotaIva <= 0) throw new ExcepcionNegocio(400, "El total de la factura tiene que ser mayor que cero.");
        if (baseImponible + cuotaIva > TotalMaximo) throw new ExcepcionNegocio(400, "El total de la factura es demasiado alto. Revisa las cantidades y los precios.");

        var hoy = DateOnly.FromDateTime(DateTime.Today);
        await using var tx = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        var pedido = new Pedido
        {
            IdCliente = cliente.IdCliente, Tipo = "compra", Fecha = DateTime.Now, Canal = "telefono", Estado = "entregado",
            FormaPago = p.FormaPago, Subtotal = baseImponible, CosteEnvio = 0, Impuestos = cuotaIva, Total = baseImponible + cuotaIva,
            RegistradoPor = yo, RevisadoPor = yo,
        };
        bd.Pedido.Add(pedido);
        await bd.SaveChangesAsync(ct);
        var albaran = new Albaran
        {
            Numero = await Cobros.SiguienteNumeroAsync(bd.Albaran.Select(a => a.Numero), "ALB", ct),
            IdPedido = pedido.IdPedido, Fecha = hoy, Observaciones = observaciones ?? "Factura manual",
        };
        bd.Albaran.Add(albaran);
        await bd.SaveChangesAsync(ct);
        var factura = new Factura
        {
            Numero = await Cobros.SiguienteNumeroAsync(bd.Factura.Select(f => f.Numero), "FAC", ct),
            IdAlbaran = albaran.IdAlbaran, IdCliente = cliente.IdCliente, FechaEmision = hoy,
            BaseImponible = baseImponible, Iva = cuotaIva, Total = pedido.Total, FormaPago = p.FormaPago, Estado = "pendiente",
            FechaVencimiento = cliente.ModalidadPago == "acumulado" && cliente.DiaCobro is { } dia ? Cobros.ProximoDiaCobro(hoy, dia) : hoy.AddDays(30),
        };
        foreach (var l in lineas) factura.LineaFactura.Add(l);
        bd.Factura.Add(factura);
        await bd.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return factura.IdFactura;
    }

    /// <summary>La factura en PDF, con los datos de la empresa propia y los de contacto de la configuración.</summary>
    public async Task<(byte[] Pdf, string Nombre)> PdfAsync(int id, CancellationToken ct = default)
    {
        var f = await Facturas().Include(x => x.LineaFactura).FirstOrDefaultAsync(x => x.IdFactura == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa factura.");
        var empresa = await bd.Empresa.AsNoTracking().Where(e => e.Tipo == "propia").OrderBy(e => e.IdEmpresa).FirstOrDefaultAsync(ct);
        var ajustes = await bd.Configuracion.AsNoTracking()
            .Where(c => c.Clave == "direccion_empresa" || c.Clave == "email_contacto" || c.Clave == "telefono_contacto")
            .ToDictionaryAsync(c => c.Clave, c => c.Valor, ct);
        var emisor = new EmisorFactura(empresa?.Nombre ?? "amaSón", empresa?.Cif ?? "",
            ajustes.GetValueOrDefault("direccion_empresa"), ajustes.GetValueOrDefault("email_contacto") ?? empresa?.EmailContacto,
            ajustes.GetValueOrDefault("telefono_contacto") ?? empresa?.Telefono);
        return (FacturaPdf.Generar(f, emisor), f.Numero + ".pdf");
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
        p.NumeroPlazo, p.FechaPrevista, PuedeMarcarCobrado(p), ServicioRecibos.PuedeDevolver(p));
}
