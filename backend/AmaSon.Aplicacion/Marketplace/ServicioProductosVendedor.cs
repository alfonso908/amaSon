using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Colaboradores;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Marketplace;

/// <param name="Vista">delante, detras, arriba o abajo; null si es una foto más.</param>
public sealed record FotoVendedor(int Id, string Url, string? Vista);

public sealed record ProductoVendedor(
    int Id, string Sku, string Nombre, string? Descripcion, int? IdCategoria, decimal Precio, decimal IvaPorcentaje, int Stock, decimal PesoKg,
    string OrigenEnvio, bool Activo, List<FotoVendedor> Fotos, decimal? AltoCm = null, decimal? AnchoCm = null, decimal? LargoCm = null);

/// <param name="Sku">Su referencia. Si no la pone, se le da una.</param>
/// <param name="Precio">Sin IVA.</param>
/// <param name="StockVisto">Al editar, el stock que tenía delante: solo se aplica la diferencia, para no pisar lo que se haya vendido entretanto.</param>
/// <param name="OrigenEnvio">amason (lo guarda amaSón) o vendedor (sale de su almacén).</param>
/// <param name="AltoCm">Las medidas del producto, obligatorias.</param>
public sealed record DatosProductoVendedor(
    string? Sku, string? Nombre, string? Descripcion, int? IdCategoria, decimal? Precio, decimal? IvaPorcentaje, int? Stock, int? StockVisto,
    decimal? PesoKg, string? OrigenEnvio, decimal? AltoCm = null, decimal? AnchoCm = null, decimal? LargoCm = null);

/// <param name="EstadoEnvio">El del paquete en el que va.</param>
/// <param name="CodigoQr">Solo si sale de su almacén y todavía no se ha recogido: es la etiqueta que tiene que pegar.</param>
public sealed record LineaPedidoVendedor(
    int IdPedido, DateTime Fecha, int IdProducto, string Producto, int Cantidad, decimal Importe, string EstadoEnvio, string? NumeroSeguimiento,
    string OrigenEnvio, DateTime? FechaEstimada, DateTime? FechaEntrega, string? CodigoQr);

/// <summary>
/// Panel de la empresa vendedora: sus productos, sus fotos y los pedidos que los llevan. Todo parte de la empresa de quien
/// tiene la sesión: nunca ve ni cambia lo de otra. amaSón puede hacer lo mismo en nombre de cualquiera: entonces se indica el vendedor,
/// y solo lo hace MarketplaceAdminController, que exige el permiso.
/// </summary>
public sealed class ServicioProductosVendedor(AmasonContext bd, AlmacenAdjuntos almacen)
{
    public const string CarpetaFotos = "productos";
    public const long TamanoMaximoFoto = 5 * 1024 * 1024;
    public const int MaximoFotos = 6;
    private static readonly string[] ExtensionesFoto = [".jpg", ".jpeg", ".png", ".webp"];
    private static readonly decimal[] Ivas = [21, 10, 4, 0];

    public async Task<List<ProductoVendedor>> ListarAsync(int yo, CancellationToken ct = default, int? vendedor = null)
    {
        var empresa = await EmpresaAsync(yo, vendedor, ct);
        var productos = await bd.Producto.AsNoTracking().Include(p => p.ImagenProducto)
            .Where(p => p.IdEmpresa == empresa && p.Precio != null).OrderBy(p => p.Nombre).ToListAsync(ct);
        return productos.Select(Vista).ToList();
    }

    public async Task<ProductoVendedor> UnoAsync(int yo, int id, CancellationToken ct = default, int? vendedor = null) => Vista(await MioAsync(yo, vendedor, id, ct));

    public async Task<int> CrearAsync(int yo, DatosProductoVendedor d, CancellationToken ct = default, int? vendedor = null)
    {
        var p = new Producto { IdEmpresa = await EmpresaAsync(yo, vendedor, ct), Stock = 0, Activo = true };
        var stock = await AplicarAsync(p, d, ct);
        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        bd.Producto.Add(p);
        await bd.SaveChangesAsync(ct);
        await MoverStockAsync(p.IdProducto, stock, "Alta del producto", yo, ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
        return p.IdProducto;
    }

    /// <summary>Cambia solo lo que venga (el precio, el stock…); lo que falta se queda como está.</summary>
    public async Task CambiarAsync(int yo, int id, DatosProductoVendedor d, CancellationToken ct = default, int? vendedor = null)
    {
        var p = await UnoAsync(yo, id, ct, vendedor);
        await ModificarAsync(yo, id, new DatosProductoVendedor(d.Sku ?? p.Sku, d.Nombre ?? p.Nombre, d.Descripcion ?? p.Descripcion, d.IdCategoria ?? p.IdCategoria,
            d.Precio ?? p.Precio, d.IvaPorcentaje ?? p.IvaPorcentaje, d.Stock ?? p.Stock, d.Stock is null ? p.Stock : d.StockVisto, d.PesoKg ?? p.PesoKg,
            d.OrigenEnvio ?? p.OrigenEnvio, d.AltoCm ?? p.AltoCm, d.AnchoCm ?? p.AnchoCm, d.LargoCm ?? p.LargoCm), ct, vendedor);
    }

    public async Task ModificarAsync(int yo, int id, DatosProductoVendedor d, CancellationToken ct = default, int? vendedor = null)
    {
        var p = await MioAsync(yo, vendedor, id, ct);
        var stock = await AplicarAsync(p, d, ct);
        var ahora = p.Stock ?? 0;
        var diferencia = stock - (d.StockVisto ?? ahora);
        if (ahora + diferencia < 0)
            throw new ExcepcionNegocio(409, $"Mientras editabas se han vendido unidades: ahora quedan {ahora}. Revisa el stock.");
        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        await bd.SaveChangesAsync(ct);
        await MoverStockAsync(id, diferencia, vendedor is null ? "Cambio del vendedor" : "Cambio de amaSón", yo, ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
    }

    /// <summary>Retirarlo lo quita de la tienda (los pedidos ya hechos siguen); se puede volver a publicar.</summary>
    public async Task ActivarAsync(int yo, int id, bool activo, CancellationToken ct = default, int? vendedor = null)
    {
        var p = await MioAsync(yo, vendedor, id, ct);
        p.Activo = activo;
        await bd.SaveChangesAsync(ct);
    }

    /// <param name="vista">delante, detras, arriba o abajo: sustituye a la que hubiera de ese lado. Sin vista es una foto más.</param>
    public async Task<FotoVendedor> SubirFotoAsync(int yo, int id, string nombre, long tamano, Stream contenido, CancellationToken ct = default, string? vista = null, int? vendedor = null)
    {
        var p = await MioAsync(yo, vendedor, id, ct);
        var lado = vista is null ? -1 : Array.IndexOf(FotosProducto.Vistas, vista);
        if (vista is not null && lado < 0) throw new ExcepcionNegocio(400, "La foto tiene que ser de delante, detrás, arriba o abajo.");
        var anterior = lado < 0 ? null : p.ImagenProducto.FirstOrDefault(i => i.Orden == lado + 1);
        if (anterior is null && p.ImagenProducto.Count >= MaximoFotos) throw new ExcepcionNegocio(409, $"Cada producto puede tener como mucho {MaximoFotos} fotos.");
        if (tamano <= 0) throw new ExcepcionNegocio(400, "La foto está vacía.");
        if (tamano > TamanoMaximoFoto) throw new ExcepcionNegocio(400, "Cada foto puede ocupar como mucho 5 MB.");
        var extension = Path.GetExtension(nombre).ToLowerInvariant();
        if (!ExtensionesFoto.Contains(extension) || !Ficheros.EsLoQueDice(extension, contenido))
            throw new ExcepcionNegocio(400, "Las fotos tienen que ser JPG, PNG o WebP.");

        // Se guarda en PNG sin el fondo, para que el producto se vea limpio en la tienda
        var original = new MemoryStream();
        await contenido.CopyToAsync(original, ct);
        byte[] recortada;
        try
        {
            recortada = await Task.Run(() => FotosProducto.SinFondo(original.ToArray()), ct);
        }
        catch (ArgumentException e)
        {
            throw new ExcepcionNegocio(400, e.Message);
        }
        var ruta = await almacen.GuardarAsync(new MemoryStream(recortada), Path.ChangeExtension(nombre, ".png"), ct, CarpetaFotos);
        try
        {
            // Las vistas van en el orden 1 a 4; las demás fotos, detrás
            var orden = lado >= 0 ? lado + 1 : Math.Max(FotosProducto.Vistas.Length, p.ImagenProducto.Select(i => (int)i.Orden).DefaultIfEmpty(0).Max()) + 1;
            if (anterior is not null)
            {
                bd.ImagenProducto.Remove(anterior);
                await bd.SaveChangesAsync(ct);
            }
            var foto = new ImagenProducto { IdProducto = id, Url = "/api/tienda/fotos/" + ruta[(CarpetaFotos.Length + 1)..], Orden = (short)orden, TextoAlternativo = p.Nombre };
            bd.ImagenProducto.Add(foto);
            // La de delante es la que sale en la lista; si no hay, la primera que se suba
            if (lado == 0 || p.ImagenUrl is null || p.ImagenUrl == anterior?.Url) p.ImagenUrl = foto.Url;
            await bd.SaveChangesAsync(ct);
            if (anterior is not null) await almacen.BorrarAsync($"{CarpetaFotos}/{anterior.Url[(anterior.Url.LastIndexOf('/') + 1)..]}", CancellationToken.None);
            return new FotoVendedor(foto.IdImagenProducto, foto.Url, lado >= 0 ? vista : null);
        }
        catch
        {
            await almacen.BorrarAsync(ruta, CancellationToken.None);
            throw;
        }
    }

    public async Task BorrarFotoAsync(int yo, int id, int idFoto, CancellationToken ct = default, int? vendedor = null)
    {
        var p = await MioAsync(yo, vendedor, id, ct);
        var foto = p.ImagenProducto.FirstOrDefault(i => i.IdImagenProducto == idFoto) ?? throw new ExcepcionNegocio(404, "Esa foto no existe.");
        if (p.ImagenUrl == foto.Url) p.ImagenUrl = p.ImagenProducto.Where(i => i != foto).OrderBy(i => i.Orden).Select(i => i.Url).FirstOrDefault();
        bd.ImagenProducto.Remove(foto);
        await bd.SaveChangesAsync(ct);
        await almacen.BorrarAsync($"{CarpetaFotos}/{foto.Url[(foto.Url.LastIndexOf('/') + 1)..]}", ct);
    }

    /// <summary>La foto de un producto, para la tienda. El nombre lo pone el almacén: 32 cifras hexadecimales y su extensión.</summary>
    public async Task<(byte[] Contenido, string Tipo)> FotoAsync(string nombre, CancellationToken ct = default)
    {
        var extension = Path.GetExtension(nombre);
        if (!ExtensionesFoto.Contains(extension) || !Guid.TryParseExact(Path.GetFileNameWithoutExtension(nombre), "N", out _))
            throw new ExcepcionNegocio(404, "Esa foto no existe.");
        var contenido = await almacen.LeerAsync($"{CarpetaFotos}/{nombre}", ct) ?? throw new ExcepcionNegocio(404, "Esa foto no existe.");
        return (contenido, extension switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" });
    }

    /// <summary>
    /// Lo que se ha vendido de sus productos, con el estado de su envío. No lleva los datos del comprador: la etiqueta basta
    /// para preparar lo que sale de su almacén.
    /// </summary>
    public async Task<List<LineaPedidoVendedor>> PedidosAsync(int yo, CancellationToken ct = default, int? vendedor = null)
    {
        var empresa = await EmpresaAsync(yo, vendedor, ct);
        // shortcut: los 300 últimos; cuando un vendedor tenga más, paginar
        var lineas = await bd.LineaPedido.AsNoTracking().Where(l => l.IdProductoNavigation.IdEmpresa == empresa)
            .OrderByDescending(l => l.IdPedidoNavigation.Fecha).ThenBy(l => l.IdProducto).Take(300)
            .Select(l => new
            {
                l.IdPedido, l.IdPedidoNavigation.Fecha, EstadoPedido = l.IdPedidoNavigation.Estado, l.IdProducto, l.IdProductoNavigation.Nombre,
                l.Cantidad, l.PrecioUnitario, Paquete = l.IdPaqueteNavigation,
            }).ToListAsync(ct);
        return lineas.Select(l =>
        {
            var suyo = l.Paquete?.DireccionOrigen is not null;
            return new LineaPedidoVendedor(l.IdPedido, l.Fecha, l.IdProducto, l.Nombre, l.Cantidad, l.PrecioUnitario * l.Cantidad,
                l.Paquete?.Estado ?? (l.EstadoPedido == "cancelado" ? "cancelado" : "en_preparacion"), l.Paquete?.NumeroSeguimiento,
                suyo ? "vendedor" : "amason", l.Paquete?.FechaEstimada, l.Paquete?.FechaEntrega,
                suyo && l.Paquete!.Estado == "en_preparacion" ? l.Paquete.CodigoQr : null);
        }).ToList();
    }

    /// <summary>
    /// Lo nuevo para el programa del vendedor desde una fecha (marketplace → empresa): los pedidos de sus productos
    /// y cada paso del envío de esos pedidos (logística → marketplace). Sin datos del comprador.
    /// </summary>
    public async Task<Novedades> NovedadesAsync(int yo, DateTime? desde, CancellationToken ct = default)
    {
        var empresa = await EmpresaAsync(yo, null, ct);
        var d = Novedades.Desde(desde);
        var pedidos = await bd.LineaPedido.AsNoTracking()
            .Where(l => l.IdProductoNavigation.IdEmpresa == empresa && l.IdPedidoNavigation.Fecha > d)
            .OrderBy(l => l.IdPedidoNavigation.Fecha).Take(Novedades.Maximo)
            .Select(l => new Novedad("pedido", l.IdPedidoNavigation.Fecha, l.IdPedidoNavigation.Estado,
                l.IdPaqueteNavigation != null ? l.IdPaqueteNavigation.NumeroSeguimiento : null, l.IdPedido, l.IdProducto,
                l.IdProductoNavigation.Nombre, l.Cantidad, null))
            .ToListAsync(ct);
        var envios = await bd.EventoSeguimiento.AsNoTracking()
            .Where(e => e.Fecha > d && e.IdPaqueteNavigation.LineaPedido.Any(l => l.IdProductoNavigation.IdEmpresa == empresa))
            .OrderBy(e => e.Fecha).Take(Novedades.Maximo)
            .Select(e => new Novedad("envio", e.Fecha, e.Estado, e.IdPaqueteNavigation.NumeroSeguimiento, e.IdPaqueteNavigation.IdPedido,
                null, null, null, e.Ciudad))
            .ToListAsync(ct);
        return Novedades.De(d, pedidos, envios);
    }

    /// <summary>La empresa de quien tiene la sesión, si está aprobada para vender y activa.</summary>
    /// <param name="vendedor">Lo que pide amaSón: la de ese vendedor, aunque esté de baja (para poder retirar sus productos).</param>
    private async Task<int> EmpresaAsync(int yo, int? vendedor, CancellationToken ct) => vendedor is { } v
        ? await bd.Empresa.Where(e => e.IdCliente == v && e.IdClienteNavigation!.Vendedor!.Estado == "aprobada").Select(e => (int?)e.IdEmpresa).FirstOrDefaultAsync(ct)
          ?? throw new ExcepcionNegocio(404, "No existe esa empresa vendedora o no está aprobada.")
        : await bd.Empresa.Where(e => e.IdClienteNavigation!.IdUsuario == yo && e.IdClienteNavigation.Activo != false && e.Activa != false
                                    && e.IdClienteNavigation.Vendedor!.Estado == "aprobada")
            .Select(e => (int?)e.IdEmpresa).FirstOrDefaultAsync(ct)
        ?? throw new ExcepcionNegocio(403, "Tu empresa no está aprobada para vender en amaSón.");

    private async Task<Producto> MioAsync(int yo, int? vendedor, int id, CancellationToken ct)
    {
        var empresa = await EmpresaAsync(yo, vendedor, ct);
        return await bd.Producto.Include(p => p.ImagenProducto)
                   .FirstOrDefaultAsync(p => p.IdProducto == id && p.IdEmpresa == empresa && p.Precio != null, ct)
               ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese producto.");
    }

    /// <summary>Comprueba los datos y los pone en el producto. Devuelve el stock pedido, que se cambia con un movimiento.</summary>
    private async Task<int> AplicarAsync(Producto p, DatosProductoVendedor d, CancellationToken ct)
    {
        var nombre = ServicioFichas.Texto(d.Nombre, 150, "el nombre", obligatorio: true)!;
        var descripcion = ServicioFichas.Texto(d.Descripcion, 5000, "la descripción");
        var sku = ServicioFichas.Texto(d.Sku, 50, "la referencia")
                  ?? (p.IdProducto > 0 ? p.Sku : "V-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant());
        if (d.Precio is not (> 0 and <= 100000) || decimal.Round(d.Precio.Value, 2) != d.Precio)
            throw new ExcepcionNegocio(400, "Escribe el precio sin IVA, mayor que 0 y con dos decimales como mucho.");
        if (d.IvaPorcentaje is not { } iva || !Ivas.Contains(iva)) throw new ExcepcionNegocio(400, "Elige el IVA: 21, 10, 4 o 0 %.");
        if (d.Stock is not (>= 0 and <= 100000)) throw new ExcepcionNegocio(400, "Escribe cuántas unidades tienes (entre 0 y 100.000).");
        if (d.PesoKg is not (>= 0.01m and < 10000) || decimal.Round(d.PesoKg.Value, 2) != d.PesoKg)
            throw new ExcepcionNegocio(400, "Escribe el peso en kg, con dos decimales como mucho.");
        foreach (var medida in new[] { d.AltoCm, d.AnchoCm, d.LargoCm })
            if (medida is not (>= 0.1m and < 10000) || decimal.Round(medida.Value, 2) != medida)
                throw new ExcepcionNegocio(400, "Escribe el alto, el ancho y el largo en cm, con dos decimales como mucho.");
        if (d.OrigenEnvio is not ("amason" or "vendedor")) throw new ExcepcionNegocio(400, "Elige si el producto está en un almacén de amaSón o en el tuyo.");
        if (d.IdCategoria is { } c && !await bd.Categoria.AnyAsync(x => x.IdCategoria == c, ct)) throw new ExcepcionNegocio(400, "Esa categoría no existe.");
        if (await bd.Producto.AnyAsync(x => x.IdEmpresa == p.IdEmpresa && x.Sku == sku && x.IdProducto != p.IdProducto, ct))
            throw new ExcepcionNegocio(409, "Ya tienes un producto con esa referencia.");

        p.Sku = sku;
        p.Nombre = nombre;
        p.Descripcion = descripcion;
        p.IdCategoria = d.IdCategoria;
        p.Precio = d.Precio;
        p.IvaPorcentaje = iva;
        p.PesoKg = d.PesoKg.Value;
        (p.AltoCm, p.AnchoCm, p.LargoCm) = (d.AltoCm, d.AnchoCm, d.LargoCm);
        p.OrigenEnvio = d.OrigenEnvio;
        return d.Stock.Value;
    }

    /// <summary>El stock solo cambia con un movimiento: el trigger lo suma, así no se pisa con las ventas.</summary>
    private async Task MoverStockAsync(int idProducto, int cantidad, string motivo, int yo, CancellationToken ct)
    {
        if (cantidad == 0) return;
        bd.MovimientoStock.Add(new MovimientoStock { IdProducto = idProducto, Tipo = "ajuste", Cantidad = cantidad, Motivo = motivo, IdUsuario = yo, Fecha = DateTime.Now });
        await bd.SaveChangesAsync(ct);
    }

    private static ProductoVendedor Vista(Producto p) => new(p.IdProducto, p.Sku, p.Nombre, p.Descripcion, p.IdCategoria, p.Precio ?? 0, p.IvaPorcentaje,
        p.Stock ?? 0, p.PesoKg, p.OrigenEnvio, p.Activo != false,
        p.ImagenProducto.OrderBy(i => i.Orden)
            .Select(i => new FotoVendedor(i.IdImagenProducto, i.Url, i.Orden <= FotosProducto.Vistas.Length ? FotosProducto.Vistas[i.Orden - 1] : null)).ToList(),
        p.AltoCm, p.AnchoCm, p.LargoCm);
}
