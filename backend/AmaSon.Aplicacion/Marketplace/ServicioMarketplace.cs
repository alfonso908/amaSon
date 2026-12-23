using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Marketplace;

/// <param name="IdVendedor">El de las rutas api/admin/marketplace/vendedores/{id}.</param>
public sealed record ProductoMarketplace(
    int Id, int IdVendedor, string Vendedor, string Sku, string Nombre, int? IdCategoria, string? Categoria, decimal Precio, decimal IvaPorcentaje, int Stock,
    string OrigenEnvio, bool Activo, bool EnVenta, string? ImagenUrl);

public sealed record VentaMarketplace(
    int IdPedido, DateTime Fecha, string EstadoPedido, int IdVendedor, string Vendedor, int IdProducto, string Producto, int Cantidad, decimal Importe,
    string? NumeroSeguimiento, string? EstadoEnvio);

public sealed record ResumenVendedor(int IdVendedor, string Nombre, bool Activa, int Productos, int SinStock, int Vendidos30Dias, decimal Importe30Dias);

public sealed record ResumenMarketplace(
    int Vendedores, int SolicitudesPendientes, int Productos, int SinStock, int Vendidos30Dias, decimal Importe30Dias, List<ResumenVendedor> PorVendedor);

public sealed record FiltroMarketplace(
    int? Vendedor = null, string? Q = null, bool? Activo = null, bool? SinStock = null, DateOnly? Desde = null, DateOnly? Hasta = null, int Pagina = 1);

/// <summary>El marketplace entero, visto por amaSón: todas las empresas vendedoras, sus productos y sus ventas.</summary>
public sealed class ServicioMarketplace(AmasonContext bd, ServicioFichas fichas)
{
    public const int PorPagina = 50;

    public async Task<ResumenMarketplace> ResumenAsync(CancellationToken ct = default)
    {
        var desde = DateTime.Today.AddDays(-30);
        var empresas = await bd.Empresa.AsNoTracking().Where(e => e.IdClienteNavigation!.Vendedor!.Estado == "aprobada").OrderBy(e => e.Nombre)
            .Select(e => new
            {
                Id = e.IdCliente!.Value, e.Nombre, Activa = e.Activa != false,
                Productos = e.Producto.Count(p => p.Precio != null && p.Activo != false),
                SinStock = e.Producto.Count(p => p.Precio != null && p.Activo != false && (p.Stock ?? 0) == 0),
                Vendidos = bd.LineaPedido.Where(l => l.IdProductoNavigation.IdEmpresa == e.IdEmpresa && l.IdPedidoNavigation.Fecha >= desde && l.IdPedidoNavigation.Estado != "cancelado")
                    .Sum(l => (int?)l.Cantidad) ?? 0,
                Importe = bd.LineaPedido.Where(l => l.IdProductoNavigation.IdEmpresa == e.IdEmpresa && l.IdPedidoNavigation.Fecha >= desde && l.IdPedidoNavigation.Estado != "cancelado")
                    .Sum(l => (decimal?)(l.PrecioUnitario * l.Cantidad)) ?? 0,
            }).ToListAsync(ct);
        var lista = empresas.Select(e => new ResumenVendedor(e.Id, e.Nombre, e.Activa, e.Productos, e.SinStock, e.Vendidos, e.Importe)).ToList();
        return new ResumenMarketplace(lista.Count, await bd.Vendedor.CountAsync(v => v.Estado == "pendiente", ct), lista.Sum(e => e.Productos),
            lista.Sum(e => e.SinStock), lista.Sum(e => e.Vendidos30Dias), lista.Sum(e => e.Importe30Dias), lista);
    }

    public Task<PaginaDe<ProductoMarketplace>> ProductosAsync(FiltroMarketplace f, CancellationToken ct = default)
    {
        var q = bd.Producto.AsNoTracking().Where(p => p.Precio != null && p.IdEmpresaNavigation.IdClienteNavigation!.Vendedor!.Estado == "aprobada");
        if (f.Vendedor is { } v) q = q.Where(p => p.IdEmpresaNavigation.IdCliente == v);
        if (f.Activo is { } activo) q = q.Where(p => (p.Activo != false) == activo);
        if (f.SinStock is { } sin) q = q.Where(p => ((p.Stock ?? 0) == 0) == sin);
        if (Validaciones.Limpio(f.Q) is { } t) q = q.Where(p => p.Nombre.Contains(t) || p.Sku == t);
        return PaginaAsync(q.OrderBy(p => p.Nombre).ThenBy(p => p.IdProducto).Select(p => new ProductoMarketplace(
            p.IdProducto, p.IdEmpresaNavigation.IdCliente!.Value, p.IdEmpresaNavigation.Nombre, p.Sku, p.Nombre, p.IdCategoria,
            p.IdCategoriaNavigation == null ? null : p.IdCategoriaNavigation.Nombre, p.Precio!.Value, p.IvaPorcentaje, p.Stock ?? 0, p.OrigenEnvio,
            p.Activo != false, p.Activo != false && p.IdEmpresaNavigation.Activa != false, p.ImagenUrl)), f.Pagina, ct);
    }

    /// <summary>Sin los datos del comprador, igual que las ve cada empresa: el pedido entero está en Pedidos, con su permiso.</summary>
    public Task<PaginaDe<VentaMarketplace>> VentasAsync(FiltroMarketplace f, CancellationToken ct = default)
    {
        var q = bd.LineaPedido.AsNoTracking().Where(l => l.IdProductoNavigation.IdEmpresaNavigation.IdClienteNavigation!.Vendedor!.Estado == "aprobada");
        if (f.Vendedor is { } v) q = q.Where(l => l.IdProductoNavigation.IdEmpresaNavigation.IdCliente == v);
        if (f.Desde is { } desde) q = q.Where(l => l.IdPedidoNavigation.Fecha >= desde.ToDateTime(TimeOnly.MinValue));
        if (f.Hasta is { } hasta) q = q.Where(l => l.IdPedidoNavigation.Fecha < hasta.AddDays(1).ToDateTime(TimeOnly.MinValue));
        if (Validaciones.Limpio(f.Q) is { } t) q = q.Where(l => l.IdProductoNavigation.Nombre.Contains(t) || l.IdProductoNavigation.Sku == t);
        return PaginaAsync(q.OrderByDescending(l => l.IdPedidoNavigation.Fecha).ThenBy(l => l.IdPedido).ThenBy(l => l.IdProducto).Select(l => new VentaMarketplace(
            l.IdPedido, l.IdPedidoNavigation.Fecha, l.IdPedidoNavigation.Estado, l.IdProductoNavigation.IdEmpresaNavigation.IdCliente!.Value,
            l.IdProductoNavigation.IdEmpresaNavigation.Nombre, l.IdProducto, l.IdProductoNavigation.Nombre, l.Cantidad, l.PrecioUnitario * l.Cantidad,
            l.IdPaqueteNavigation == null ? null : l.IdPaqueteNavigation.NumeroSeguimiento, l.IdPaqueteNavigation == null ? null : l.IdPaqueteNavigation.Estado)), f.Pagina, ct);
    }

    /// <summary>Suspende a una empresa vendedora (sus productos salen de la tienda) o la vuelve a activar.</summary>
    public async Task ActivarVendedorAsync(int vendedor, bool activa, CancellationToken ct = default)
    {
        var empresa = await bd.Empresa.Where(e => e.IdCliente == vendedor && e.IdClienteNavigation!.Vendedor!.Estado == "aprobada")
            .Select(e => (int?)e.IdEmpresa).FirstOrDefaultAsync(ct) ?? throw new ExcepcionNegocio(404, "No existe esa empresa vendedora o no está aprobada.");
        await fichas.ActivarEmpresaAsync(empresa, activa, ct);
    }

    private static async Task<PaginaDe<T>> PaginaAsync<T>(IQueryable<T> q, int pagina, CancellationToken ct)
    {
        var total = await q.CountAsync(ct);
        var paginas = Math.Max(1, (int)Math.Ceiling(total / (double)PorPagina));
        pagina = Math.Clamp(pagina, 1, paginas);
        return new PaginaDe<T>(await q.Skip((pagina - 1) * PorPagina).Take(PorPagina).ToListAsync(ct), total, pagina, paginas);
    }
}
