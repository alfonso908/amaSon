using System.Globalization;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Tienda;

/// <param name="Precio">Sin IVA.</param>
/// <param name="PrecioConIva">El que paga el cliente por unidad.</param>
/// <param name="Disponibilidad">disponible, pocas (quedan 5 o menos) o agotado.</param>
/// <param name="Quedan">Solo si quedan pocas.</param>
/// <param name="Proveedor">La empresa que lo vende: amaSón o una empresa del marketplace. No es a quien amaSón compra (tabla proveedor), que es interno.</param>
public sealed record ProductoTienda(
    int Id, string Nombre, int? IdCategoria, string? Categoria, decimal Precio, decimal IvaPorcentaje, decimal PrecioConIva,
    string? ImagenUrl, string Disponibilidad, int? Quedan, double? Valoracion, int Resenas, int IdProveedor, string Proveedor);

/// <param name="Proveedor">El nombre del proveedor por el que se filtra; null si no se filtra o no tiene productos en la tienda.</param>
public sealed record PaginaProductos(int Total, int Pagina, int PorPagina, List<ProductoTienda> Productos, string? Proveedor = null);

/// <param name="ImagenUrl">La foto de uno de sus productos, para la portada; null si ninguno tiene.</param>
public sealed record CategoriaTienda(int Id, string Nombre, int Productos, string? ImagenUrl);

public sealed record ImagenVista(string Url, string? Texto);

public sealed record ResenaVista(string Autor, int Puntuacion, string? Comentario, DateTime Fecha, bool Mia);

/// <summary>Lo que cuesta recibirlo (con IVA) y en cuántos días, según la configuración.</summary>
public sealed record EnvioVista(decimal Domicilio, decimal PuntoRecogida, int Dias);

/// <param name="PuedoValorar">El cliente ha recibido este producto en algún pedido.</param>
public sealed record FichaProducto(
    ProductoTienda Producto, string Sku, string? Descripcion, decimal PesoKg, string? Medidas, bool Fragil,
    List<ImagenVista> Imagenes, List<ResenaVista> Resenas, List<ProductoTienda> Similares, bool PuedoValorar, EnvioVista Envio);

public sealed record FiltroProductos(
    string? Q = null, int? Categoria = null, decimal? PrecioMin = null, decimal? PrecioMax = null,
    bool SoloDisponibles = false, string? Orden = null, int Pagina = 1, int? ValoracionMin = null, int? Proveedor = null);

public sealed record PeticionResena(int Puntuacion, string? Comentario);

/// <summary>Catálogo de la tienda: productos activos y con precio de amaSón y de las empresas vendedoras que sigan de alta.
/// La base de datos solo deja poner precio a los productos de las empresas aprobadas.</summary>
public sealed class ServicioCatalogo(AmasonContext bd)
{
    public const int PorPagina = 12;
    public const int PocasUnidades = 5;

    /// <param name="proveedor">Solo las categorías con productos de ese proveedor, y cuántos tiene en cada una.</param>
    public async Task<List<CategoriaTienda>> CategoriasAsync(int? proveedor = null, CancellationToken ct = default) =>
        await bd.Categoria.AsNoTracking()
            .Select(c => new
            {
                c.IdCategoria, c.Nombre,
                N = c.Producto.Count(p => p.IdEmpresaNavigation.Activa != false && p.Activo != false && p.Precio != null
                    && (proveedor == null || p.IdEmpresa == proveedor)),
                Foto = c.Producto.Where(p => p.IdEmpresaNavigation.Activa != false && p.Activo != false && p.Precio != null && p.ImagenUrl != null
                        && (proveedor == null || p.IdEmpresa == proveedor))
                    .OrderBy(p => p.IdProducto).Select(p => p.ImagenUrl).FirstOrDefault(),
            })
            .Where(c => c.N > 0)
            .OrderBy(c => c.Nombre)
            .Select(c => new CategoriaTienda(c.IdCategoria, c.Nombre, c.N, c.Foto))
            .ToListAsync(ct);

    public async Task<PaginaProductos> BuscarAsync(FiltroProductos f, CancellationToken ct = default)
    {
        var consulta = DeLaTienda();
        if (!string.IsNullOrWhiteSpace(f.Q))
        {
            var q = f.Q.Trim();
            consulta = consulta.Where(p => p.Nombre.Contains(q) || (p.Descripcion != null && p.Descripcion.Contains(q)));
        }
        if (f.Proveedor is not null) consulta = consulta.Where(p => p.IdEmpresa == f.Proveedor);
        if (f.Categoria is not null) consulta = consulta.Where(p => p.IdCategoria == f.Categoria);
        // Los precios del filtro son los que ve el cliente, con IVA
        if (f.PrecioMin is not null) consulta = consulta.Where(p => p.Precio * (1 + p.IvaPorcentaje / 100) >= f.PrecioMin);
        if (f.PrecioMax is not null) consulta = consulta.Where(p => p.Precio * (1 + p.IvaPorcentaje / 100) <= f.PrecioMax);
        if (f.SoloDisponibles) consulta = consulta.Where(p => p.Stock > 0);
        if (f.ValoracionMin is not null) consulta = consulta.Where(p => p.Resena.Average(r => (double?)r.Puntuacion) >= f.ValoracionMin);

        consulta = f.Orden switch
        {
            "precio_asc" => consulta.OrderBy(p => p.Precio * (1 + p.IvaPorcentaje / 100)).ThenBy(p => p.Nombre),
            "precio_desc" => consulta.OrderByDescending(p => p.Precio * (1 + p.IvaPorcentaje / 100)).ThenBy(p => p.Nombre),
            "valoracion" => consulta.OrderByDescending(p => p.Resena.Average(r => (double?)r.Puntuacion) ?? 0).ThenBy(p => p.Nombre),
            "vendidos" => consulta.OrderByDescending(p => p.LineaPedido.Where(l => l.IdPedidoNavigation.Estado != "cancelado").Sum(l => (int?)l.Cantidad) ?? 0).ThenBy(p => p.Nombre),
            _ => consulta.OrderBy(p => p.Nombre),
        };

        var pagina = Math.Max(1, f.Pagina);
        var total = await consulta.CountAsync(ct);
        var productos = await Proyectar(consulta.Skip((pagina - 1) * PorPagina).Take(PorPagina)).ToListAsync(ct);
        var proveedor = f.Proveedor is null ? null
            : await DeLaTienda().Where(p => p.IdEmpresa == f.Proveedor).Select(p => p.IdEmpresaNavigation.Nombre).FirstOrDefaultAsync(ct);
        return new PaginaProductos(total, pagina, PorPagina, productos.Select(Vista).ToList(), proveedor);
    }

    public async Task<FichaProducto> FichaAsync(int id, int? idUsuario, CancellationToken ct = default)
    {
        var p = await DeLaTienda().Where(x => x.IdProducto == id)
                    .Include(x => x.ImagenProducto).Include(x => x.Resena).ThenInclude(r => r.IdClienteNavigation)
                    .FirstOrDefaultAsync(ct)
                ?? throw new ExcepcionNegocio(404, "Ese producto no está en la tienda.");
        var datos = await Proyectar(DeLaTienda().Where(x => x.IdProducto == id)).FirstAsync(ct);
        var idCliente = idUsuario is null ? null : await IdClienteAsync(idUsuario.Value, ct);

        var similares = await Proyectar(DeLaTienda()
                .Where(x => x.IdProducto != id && x.IdCategoria == p.IdCategoria && x.Stock > 0)
                .OrderByDescending(x => x.LineaPedido.Sum(l => (int?)l.Cantidad) ?? 0).Take(4))
            .ToListAsync(ct);

        var medidas = p.AltoCm is null || p.AnchoCm is null || p.LargoCm is null ? null
            : $"{p.LargoCm:0.#} x {p.AnchoCm:0.#} x {p.AltoCm:0.#} cm";
        var imagenes = p.ImagenProducto.OrderBy(i => i.Orden).Select(i => new ImagenVista(i.Url, i.TextoAlternativo)).ToList();
        if (p.ImagenUrl is not null && imagenes.All(i => i.Url != p.ImagenUrl))
            imagenes.Insert(0, new ImagenVista(p.ImagenUrl, p.Nombre));

        return new FichaProducto(Vista(datos), p.Sku, p.Descripcion, p.PesoKg, medidas, p.Fragil,
            imagenes,
            p.Resena.OrderByDescending(r => r.Fecha)
                .Select(r => new ResenaVista(Autor(r.IdClienteNavigation.Nombre), r.Puntuacion, r.Comentario, r.Fecha, r.IdCliente == idCliente))
                .ToList(),
            similares.Select(Vista).ToList(),
            idCliente is not null && await HaRecibidoAsync(idCliente.Value, id, ct), await EnvioAsync(ct));
    }

    private async Task<EnvioVista> EnvioAsync(CancellationToken ct)
    {
        string[] claves = ["coste_envio_domicilio", "coste_envio_punto", "iva_general", "dias_entrega"];
        var valores = await bd.Configuracion.AsNoTracking().Where(c => claves.Contains(c.Clave)).ToDictionaryAsync(c => c.Clave, c => c.Valor, ct);
        decimal Valor(string clave, decimal porDefecto) =>
            decimal.TryParse(valores.GetValueOrDefault(clave), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : porDefecto;
        var iva = Valor("iva_general", 21m);
        return new EnvioVista(ConIva(Valor("coste_envio_domicilio", 4.95m), iva), ConIva(Valor("coste_envio_punto", 2.95m), iva), (int)Valor("dias_entrega", 3));
    }

    /// <summary>Solo valora quien ha recibido el producto. Una reseña por cliente: si ya tiene una, se cambia.</summary>
    public async Task ValorarAsync(int idUsuario, int idProducto, PeticionResena p, CancellationToken ct = default)
    {
        if (p.Puntuacion is < 1 or > 5) throw new ExcepcionNegocio(400, "Elige una puntuación de 1 a 5 estrellas.");
        var comentario = Validaciones.Limpio(p.Comentario);
        if (comentario?.Length > 2000) throw new ExcepcionNegocio(400, "El comentario puede tener como mucho 2000 caracteres.");
        if (!await DeLaTienda().AnyAsync(x => x.IdProducto == idProducto, ct))
            throw new ExcepcionNegocio(404, "Ese producto no está en la tienda.");
        var idCliente = await IdClienteAsync(idUsuario, ct)
            ?? throw new ExcepcionNegocio(403, "Solo los clientes pueden valorar productos.");
        if (!await HaRecibidoAsync(idCliente, idProducto, ct))
            throw new ExcepcionNegocio(403, "Solo puedes valorar los productos que has recibido.");

        var resena = await bd.Resena.FirstOrDefaultAsync(r => r.IdCliente == idCliente && r.IdProducto == idProducto, ct);
        if (resena is null)
            bd.Resena.Add(resena = new Resena { IdCliente = idCliente, IdProducto = idProducto });
        resena.Puntuacion = (sbyte)p.Puntuacion;
        resena.Comentario = comentario;
        resena.Fecha = DateTime.Now;
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Productos que se pueden comprar ahora mismo (los del carrito y del pedido se comprueban con esto).</summary>
    public IQueryable<Producto> DeLaTienda() =>
        bd.Producto.AsNoTracking().Where(p => p.IdEmpresaNavigation.Activa != false && p.Activo != false && p.Precio != null);

    public static decimal ConIva(decimal precio, decimal iva) => Math.Round(precio * (1 + iva / 100), 2, MidpointRounding.AwayFromZero);

    public static string Disponibilidad(int stock) => stock <= 0 ? "agotado" : stock <= PocasUnidades ? "pocas" : "disponible";

    private Task<int?> IdClienteAsync(int idUsuario, CancellationToken ct) =>
        bd.Cliente.Where(c => c.IdUsuario == idUsuario).Select(c => (int?)c.IdCliente).FirstOrDefaultAsync(ct);

    private Task<bool> HaRecibidoAsync(int idCliente, int idProducto, CancellationToken ct) =>
        bd.LineaPedido.AnyAsync(l => l.IdProducto == idProducto && l.IdPedidoNavigation.IdCliente == idCliente
                                     && l.IdPedidoNavigation.Estado == "entregado", ct);

    /// <summary>"María L.": el nombre y la inicial del primer apellido, sin más datos del cliente.</summary>
    private static string Autor(string nombre)
    {
        var partes = nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return partes.Length switch { 0 => "Cliente", 1 => partes[0], _ => $"{partes[0]} {partes[1][0]}." };
    }

    private sealed record Fila(int Id, string Nombre, int? IdCategoria, string? Categoria, decimal Precio, decimal Iva,
        string? ImagenUrl, int Stock, double? Valoracion, int Resenas, int IdProveedor, string Proveedor);

    private static IQueryable<Fila> Proyectar(IQueryable<Producto> q) =>
        q.Select(p => new Fila(p.IdProducto, p.Nombre, p.IdCategoria, p.IdCategoriaNavigation != null ? p.IdCategoriaNavigation.Nombre : null,
            p.Precio!.Value, p.IvaPorcentaje, p.ImagenUrl, p.Stock ?? 0,
            p.Resena.Average(r => (double?)r.Puntuacion), p.Resena.Count, p.IdEmpresa, p.IdEmpresaNavigation.Nombre));

    private static ProductoTienda Vista(Fila f) =>
        new(f.Id, f.Nombre, f.IdCategoria, f.Categoria, f.Precio, f.Iva, ConIva(f.Precio, f.Iva), f.ImagenUrl,
            Disponibilidad(f.Stock), f.Stock is > 0 and <= PocasUnidades ? f.Stock : null,
            f.Valoracion is null ? null : Math.Round(f.Valoracion.Value, 1), f.Resenas, f.IdProveedor, f.Proveedor);
}
