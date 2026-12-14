using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Administracion;

public sealed record ProductoAdmin(
    int Id, string Sku, string Nombre, int? IdCategoria, string? Categoria, decimal Precio, decimal IvaPorcentaje, int Stock, int? StockMinimo,
    bool Activo, int IdProveedor, string Proveedor);

public sealed record MovimientoVista(DateTime Fecha, string Tipo, int Cantidad, string? Motivo, string? Usuario);

public sealed record ProductoDetalle(
    ProductoAdmin Resumen, string? Descripcion, string? ImagenUrl, decimal PesoKg, decimal? AltoCm, decimal? AnchoCm, decimal? LargoCm, bool Fragil,
    List<MovimientoVista> Movimientos);

public sealed record DatosProducto(
    string? Sku, string? Nombre, string? Descripcion, int? IdCategoria, string? ImagenUrl, decimal? Precio, decimal? IvaPorcentaje,
    int? StockMinimo, decimal? PesoKg, decimal? AltoCm, decimal? AnchoCm, decimal? LargoCm, bool Fragil, int? IdProveedor);

/// <param name="Tipo">entrada (llegan unidades) o ajuste (recuento: se indica el stock real).</param>
public sealed record PeticionStock(string? Tipo, int Cantidad, string? Motivo);

public sealed record CompraAdmin(int Id, string Numero, int IdProveedor, string Proveedor, DateTime Fecha, string Estado, DateOnly? FechaPrevista, decimal Total);

public sealed record LineaCompraVista(int IdProducto, string Sku, string Nombre, int Cantidad, decimal PrecioUnitario, decimal Importe);

public sealed record CompraDetalle(CompraAdmin Resumen, decimal Subtotal, decimal Impuestos, string? Observaciones, DateTime? FechaRecepcion,
    string? RegistradoPor, List<LineaCompraVista> Lineas);

public sealed record LineaCompraNueva(int IdProducto, int Cantidad, decimal PrecioUnitario);

public sealed record PeticionCompra(int IdProveedor, DateOnly? FechaPrevista, string? Observaciones, List<LineaCompraNueva>? Lineas);

public sealed record PeticionEstadoCompra(string? Estado);

/// <summary>
/// Productos de la tienda (los de la empresa propia), su stock y las compras a proveedores.
/// El stock solo cambia con movimientos: al confirmar un pedido, al recibir una compra o a mano (entrada o ajuste).
/// </summary>
public sealed class ServicioProductosAdmin(AmasonContext bd)
{
    public async Task<PaginaDe<ProductoAdmin>> ListaAsync(string? texto, int? idCategoria, string? estado, int pagina, CancellationToken ct = default,
        int? idProveedor = null)
    {
        var q = Productos();
        if (Validaciones.Limpio(texto) is { } t) q = q.Where(p => p.Nombre.Contains(t) || p.Sku.Contains(t));
        if (idCategoria is { } c) q = q.Where(p => p.IdCategoria == c);
        if (idProveedor is { } pr) q = q.Where(p => p.IdProveedor == pr);
        q = estado switch
        {
            "stock_bajo" => q.Where(p => p.StockMinimo != null && p.Stock < p.StockMinimo),
            "baja" => q.Where(p => p.Activo == false),
            "activos" => q.Where(p => p.Activo != false),
            _ => q,
        };
        return await ServicioPedidosAdmin.PaginarAsync(q.OrderBy(p => p.Nombre), pagina, Resumen, ct);
    }

    public async Task<ProductoDetalle> DetalleAsync(int id, CancellationToken ct = default)
    {
        var p = await Productos().FirstOrDefaultAsync(x => x.IdProducto == id, ct) ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese producto.");
        var movimientos = await bd.MovimientoStock.AsNoTracking().Where(m => m.IdProducto == id).OrderByDescending(m => m.Fecha).ThenByDescending(m => m.IdMovimientoStock)
            .Take(30).Select(m => new MovimientoVista(m.Fecha, m.Tipo, m.Cantidad, m.Motivo,
                m.IdUsuarioNavigation == null ? null : (m.IdUsuarioNavigation.Nombre + " " + m.IdUsuarioNavigation.Apellidos).Trim()))
            .ToListAsync(ct);
        return new ProductoDetalle(Resumen(p), p.Descripcion, p.ImagenUrl, p.PesoKg, p.AltoCm, p.AnchoCm, p.LargoCm, p.Fragil, movimientos);
    }

    /// <summary>Alta con stock 0: las unidades entran después con una entrada o al recibir una compra.</summary>
    public async Task<int> CrearAsync(DatosProducto d, CancellationToken ct = default)
    {
        var p = new Producto { IdEmpresa = await IdEmpresaPropiaAsync(ct), Stock = 0, Activo = true };
        await AplicarAsync(p, d, ct);
        bd.Producto.Add(p);
        await bd.SaveChangesAsync(ct);
        return p.IdProducto;
    }

    public async Task ModificarAsync(int id, DatosProducto d, CancellationToken ct = default)
    {
        var p = await PropioAsync(id, ct);
        await AplicarAsync(p, d, ct);
        await bd.SaveChangesAsync(ct);
    }

    public async Task ActivarAsync(int id, bool activo, CancellationToken ct = default)
    {
        var p = await PropioAsync(id, ct);
        p.Activo = activo;
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Entrada de unidades o ajuste tras un recuento. El trigger del movimiento cambia el stock y no lo deja bajar de 0.</summary>
    public async Task MoverStockAsync(int idEmpleado, int id, PeticionStock s, CancellationToken ct = default)
    {
        var p = await PropioAsync(id, ct);
        var motivo = ServicioFichas.Texto(s.Motivo, 255, "el motivo", obligatorio: s.Tipo == "ajuste");
        int cantidad;
        if (s.Tipo == "entrada")
        {
            if (s.Cantidad is < 1 or > 100000) throw new ExcepcionNegocio(400, "Escribe cuántas unidades entran (al menos 1).");
            cantidad = s.Cantidad;
        }
        else if (s.Tipo == "ajuste")
        {
            if (s.Cantidad is < 0 or > 1000000) throw new ExcepcionNegocio(400, "Escribe el stock que hay de verdad (0 o más).");
            // El stock de ahora en la base de datos: los triggers lo cambian sin que EF se entere
            cantidad = s.Cantidad - await bd.Producto.Where(x => x.IdProducto == id).Select(x => x.Stock ?? 0).SingleAsync(ct);
            if (cantidad == 0) throw new ExcepcionNegocio(400, "El stock ya es ese: no hay nada que ajustar.");
        }
        else throw new ExcepcionNegocio(400, "Elige si es una entrada o un ajuste.");

        bd.MovimientoStock.Add(new MovimientoStock { IdProducto = id, Tipo = s.Tipo, Cantidad = cantidad, Motivo = motivo, IdUsuario = idEmpleado, Fecha = DateTime.Now });
        await bd.SaveChangesAsync(ct);
    }

    private async Task AplicarAsync(Producto p, DatosProducto d, CancellationToken ct)
    {
        var sku = ServicioFichas.Texto(d.Sku, 50, "la referencia", obligatorio: true)!;
        if (d.Precio is not (>= 0 and <= 100000) || decimal.Round(d.Precio.Value, 2) != d.Precio)
            throw new ExcepcionNegocio(400, "Escribe el precio sin IVA, con dos decimales como mucho.");
        if (d.IvaPorcentaje is not (>= 0 and <= 100)) throw new ExcepcionNegocio(400, "El IVA va de 0 a 100 %.");
        if (d.PesoKg is not (> 0 and < 10000)) throw new ExcepcionNegocio(400, "Escribe el peso en kg (más de 0).");
        if (d.StockMinimo is < 0) throw new ExcepcionNegocio(400, "El stock mínimo no puede ser negativo.");
        if (new[] { d.AltoCm, d.AnchoCm, d.LargoCm }.Any(m => m is <= 0 or >= 10000)) throw new ExcepcionNegocio(400, "Revisa las medidas (en cm, más de 0).");
        if (d.IdCategoria is { } c && !await bd.Categoria.AnyAsync(x => x.IdCategoria == c, ct))
            throw new ExcepcionNegocio(400, "Esa categoría no existe.");
        if (d.IdProveedor is not { } prov || !await bd.Proveedor.AnyAsync(x => x.IdProveedor == prov && (x.Activo != false || x.IdProveedor == p.IdProveedor), ct))
            throw new ExcepcionNegocio(400, "Elige un proveedor activo.");
        var imagen = ServicioFichas.Texto(d.ImagenUrl, 255, "la dirección de la imagen");
        if (imagen is not null && !(imagen.StartsWith("https://") || imagen.StartsWith("/")))
            throw new ExcepcionNegocio(400, "La imagen tiene que ser una dirección https:// o de la propia web (/…).");
        if (await bd.Producto.AnyAsync(x => x.IdEmpresa == p.IdEmpresa && x.Sku == sku && x.IdProducto != p.IdProducto, ct))
            throw new ExcepcionNegocio(409, "Ya hay un producto con esa referencia.");

        p.Sku = sku;
        p.Nombre = ServicioFichas.Texto(d.Nombre, 150, "el nombre", obligatorio: true)!;
        p.Descripcion = ServicioFichas.Texto(d.Descripcion, 5000, "la descripción");
        p.IdCategoria = d.IdCategoria;
        p.ImagenUrl = imagen;
        p.Precio = d.Precio;
        p.IvaPorcentaje = d.IvaPorcentaje!.Value;
        p.StockMinimo = d.StockMinimo;
        p.PesoKg = d.PesoKg!.Value;
        p.AltoCm = d.AltoCm;
        p.AnchoCm = d.AnchoCm;
        p.LargoCm = d.LargoCm;
        p.Fragil = d.Fragil;
        p.IdProveedor = prov;
    }

    private async Task<int> IdEmpresaPropiaAsync(CancellationToken ct) =>
        await bd.Empresa.Where(e => e.Tipo == "propia").Select(e => e.IdEmpresa).FirstAsync(ct);

    private async Task<Producto> PropioAsync(int id, CancellationToken ct) =>
        await bd.Producto.FirstOrDefaultAsync(p => p.IdProducto == id && p.IdEmpresaNavigation.Tipo == "propia", ct)
        ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese producto.");

    private IQueryable<Producto> Productos() =>
        bd.Producto.AsNoTracking().Where(p => p.IdEmpresaNavigation.Tipo == "propia")
            .Include(p => p.IdCategoriaNavigation).Include(p => p.IdProveedorNavigation);

    private static ProductoAdmin Resumen(Producto p) => new(p.IdProducto, p.Sku, p.Nombre, p.IdCategoria, p.IdCategoriaNavigation?.Nombre,
        p.Precio ?? 0, p.IvaPorcentaje, p.Stock ?? 0, p.StockMinimo, p.Activo != false, p.IdProveedor ?? 0, p.IdProveedorNavigation?.Nombre ?? "");

    // ---- Compras a proveedores ----

    public async Task<PaginaDe<CompraAdmin>> ComprasAsync(string? estado, int pagina, CancellationToken ct = default)
    {
        var q = bd.Compra.AsNoTracking().Include(c => c.IdProveedorNavigation).AsQueryable();
        if (Validaciones.Limpio(estado) is { } e) q = q.Where(c => c.Estado == e);
        return await ServicioPedidosAdmin.PaginarAsync(q.OrderByDescending(c => c.Fecha), pagina, ResumenCompra, ct);
    }

    public async Task<CompraDetalle> CompraAsync(int id, CancellationToken ct = default)
    {
        var c = await bd.Compra.AsNoTracking().Include(x => x.IdProveedorNavigation)
                    .Include(x => x.RegistradoPorNavigation).ThenInclude(e => e.IdUsuarioNavigation)
                    .Include(x => x.LineaCompra).ThenInclude(l => l.IdProductoNavigation)
                    .FirstOrDefaultAsync(x => x.IdCompra == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa compra.");
        return new CompraDetalle(ResumenCompra(c), c.Subtotal, c.Impuestos, c.Observaciones, c.FechaRecepcion,
            ServicioPedidosAdmin.Nombre(c.RegistradoPorNavigation.IdUsuarioNavigation),
            c.LineaCompra.OrderBy(l => l.IdProductoNavigation.Nombre).Select(l => new LineaCompraVista(l.IdProducto, l.IdProductoNavigation.Sku,
                l.IdProductoNavigation.Nombre, l.Cantidad, l.PrecioUnitario, l.PrecioUnitario * l.Cantidad)).ToList());
    }

    /// <summary>Nueva compra en borrador. Importes sin IVA por línea; el IVA, el de cada producto.</summary>
    public async Task<int> CrearCompraAsync(int idEmpleado, PeticionCompra p, CancellationToken ct = default)
    {
        if (!await bd.Proveedor.AnyAsync(x => x.IdProveedor == p.IdProveedor && x.Activo != false, ct))
            throw new ExcepcionNegocio(400, "Elige un proveedor activo.");
        var lineas = p.Lineas ?? [];
        if (lineas.Count == 0) throw new ExcepcionNegocio(400, "Añade al menos un producto.");
        if (lineas.Select(l => l.IdProducto).Distinct().Count() != lineas.Count) throw new ExcepcionNegocio(400, "Cada producto solo puede ir en una línea.");
        if (lineas.Any(l => l.Cantidad is < 1 or > 100000)) throw new ExcepcionNegocio(400, "Las cantidades tienen que ser de 1 o más.");
        if (lineas.Any(l => l.PrecioUnitario < 0 || decimal.Round(l.PrecioUnitario, 2) != l.PrecioUnitario))
            throw new ExcepcionNegocio(400, "Revisa los precios de compra (sin IVA, con dos decimales como mucho).");
        if (p.FechaPrevista is { } f && f < DateOnly.FromDateTime(DateTime.Today))
            throw new ExcepcionNegocio(400, "La fecha prevista no puede ser pasada.");
        var ids = lineas.Select(l => l.IdProducto).ToList();
        var productos = await Productos().Where(x => ids.Contains(x.IdProducto)).ToDictionaryAsync(x => x.IdProducto, ct);
        if (productos.Count != ids.Count) throw new ExcepcionNegocio(400, "Solo se compran productos de la tienda.");

        var compra = new Compra
        {
            Numero = await Cobros.SiguienteNumeroAsync(bd.Compra.Select(c => c.Numero), "COM", ct),
            IdProveedor = p.IdProveedor, Fecha = DateTime.Now, Estado = "borrador", FechaPrevista = p.FechaPrevista,
            Observaciones = ServicioFichas.Texto(p.Observaciones, 2000, "las observaciones"), RegistradoPor = idEmpleado,
            Subtotal = lineas.Sum(l => l.PrecioUnitario * l.Cantidad),
            Impuestos = lineas.Sum(l => Math.Round(l.PrecioUnitario * l.Cantidad * productos[l.IdProducto].IvaPorcentaje / 100, 2, MidpointRounding.AwayFromZero)),
        };
        compra.Total = compra.Subtotal + compra.Impuestos;
        foreach (var l in lineas)
            compra.LineaCompra.Add(new LineaCompra { IdProducto = l.IdProducto, Cantidad = l.Cantidad, PrecioUnitario = l.PrecioUnitario });
        bd.Compra.Add(compra);
        await bd.SaveChangesAsync(ct);
        return compra.IdCompra;
    }

    /// <summary>borrador → enviada → recibida (entra el stock, por trigger); antes de recibirla se puede cancelar.</summary>
    public async Task CambiarEstadoCompraAsync(int id, string? estado, CancellationToken ct = default)
    {
        var c = await bd.Compra.FirstOrDefaultAsync(x => x.IdCompra == id, ct) ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa compra.");
        var valido = (c.Estado, estado) switch
        {
            ("borrador", "enviada") or ("enviada", "recibida") or ("borrador" or "enviada", "cancelada") => true,
            _ => false,
        };
        if (!valido)
            throw new ExcepcionNegocio(409, c.Estado is "recibida" or "cancelada"
                ? "Esta compra ya está cerrada." : estado == "recibida" ? "Primero marca la compra como enviada al proveedor." : "Ese cambio de estado no es posible.");
        c.Estado = estado!;
        await bd.SaveChangesAsync(ct);
    }

    private static CompraAdmin ResumenCompra(Compra c) =>
        new(c.IdCompra, c.Numero, c.IdProveedor, c.IdProveedorNavigation.Nombre, c.Fecha, c.Estado, c.FechaPrevista, c.Total);
}
