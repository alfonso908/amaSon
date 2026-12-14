using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Tienda;

public sealed record LineaPedida(int IdProducto, int Cantidad, bool Seleccionado = true);

/// <param name="Aviso">Por qué no se puede comprar tal como está: no_se_vende, agotado o faltan (hay menos unidades; ver Quedan).</param>
public sealed record LineaCarritoVista(
    int IdProducto, string Nombre, string? ImagenUrl, decimal PrecioConIva, int Cantidad, bool Seleccionado,
    string Disponibilidad, int? Quedan, decimal ImporteConIva, string? Aviso);

/// <summary>Importes de lo seleccionado. Envío e IVA según el tipo de entrega.</summary>
public sealed record Importes(decimal Subtotal, decimal CosteEnvio, decimal Impuestos, decimal Total);

public sealed record CarritoVista(List<LineaCarritoVista> Lineas, int Articulos, string Entrega, Importes Importes, bool SePuedeComprar);

public sealed record PeticionCarrito(List<LineaPedida>? Lineas, string? Entrega);

/// <summary>
/// Carrito del cliente en la base de datos. Sin sesión, el carrito vive en el navegador y la API solo lo calcula
/// (precios, stock e importes siempre los pone el servidor); al iniciar sesión se fusiona con el de la base de datos.
/// </summary>
public sealed class ServicioCarrito(AmasonContext bd, ServicioCatalogo catalogo)
{
    public const int MaximoPorLinea = 99;

    /// <summary>Calcula un carrito que no está guardado (el de un visitante sin sesión).</summary>
    public Task<CarritoVista> CalcularAsync(PeticionCarrito p, CancellationToken ct = default) =>
        VistaAsync(Limpiar(p.Lineas), p.Entrega, ct);

    public async Task<CarritoVista> VerAsync(int idUsuario, string? entrega, CancellationToken ct = default)
    {
        var carrito = await CarritoAsync(idUsuario, crear: false, ct);
        var lineas = carrito?.LineaCarrito.Select(l => new LineaPedida(l.IdProducto, l.Cantidad, l.Seleccionado != false)).ToList() ?? [];
        return await VistaAsync(lineas, entrega, ct);
    }

    /// <summary>Pone la cantidad (o la marca de seleccionado) de un producto. Cantidad 0 lo quita.</summary>
    public async Task<CarritoVista> CambiarAsync(int idUsuario, LineaPedida linea, string? entrega, CancellationToken ct = default)
    {
        if (linea.Cantidad is < 0 or > MaximoPorLinea)
            throw new ExcepcionNegocio(400, $"La cantidad tiene que estar entre 1 y {MaximoPorLinea}.");
        var carrito = (await CarritoAsync(idUsuario, crear: true, ct))!;
        var actual = carrito.LineaCarrito.FirstOrDefault(l => l.IdProducto == linea.IdProducto);
        if (linea.Cantidad == 0)
        {
            if (actual is not null) carrito.LineaCarrito.Remove(actual);
        }
        else
        {
            if (actual is null)
            {
                if (!await catalogo.DeLaTienda().AnyAsync(x => x.IdProducto == linea.IdProducto, ct))
                    throw new ExcepcionNegocio(404, "Ese producto no está en la tienda.");
                carrito.LineaCarrito.Add(actual = new LineaCarrito { IdProducto = linea.IdProducto });
            }
            actual.Cantidad = linea.Cantidad;
            actual.Seleccionado = linea.Seleccionado;
        }
        carrito.FechaModificacion = DateTime.Now;
        await bd.SaveChangesAsync(ct);
        return await VerAsync(idUsuario, entrega, ct);
    }

    /// <summary>Al iniciar sesión: lo que había en el navegador se suma a lo guardado.</summary>
    public async Task<CarritoVista> FusionarAsync(int idUsuario, PeticionCarrito p, CancellationToken ct = default)
    {
        var nuevas = Limpiar(p.Lineas);
        if (nuevas.Count > 0)
        {
            var validos = await catalogo.DeLaTienda().Where(x => nuevas.Select(n => n.IdProducto).Contains(x.IdProducto))
                .Select(x => x.IdProducto).ToListAsync(ct);
            var carrito = (await CarritoAsync(idUsuario, crear: true, ct))!;
            foreach (var n in nuevas.Where(n => validos.Contains(n.IdProducto)))
            {
                var actual = carrito.LineaCarrito.FirstOrDefault(l => l.IdProducto == n.IdProducto);
                if (actual is null)
                    carrito.LineaCarrito.Add(new LineaCarrito { IdProducto = n.IdProducto, Cantidad = n.Cantidad, Seleccionado = n.Seleccionado });
                else
                    actual.Cantidad = Math.Min(MaximoPorLinea, actual.Cantidad + n.Cantidad);
            }
            carrito.FechaModificacion = DateTime.Now;
            await bd.SaveChangesAsync(ct);
        }
        return await VerAsync(idUsuario, p.Entrega, ct);
    }

    /// <summary>Precios, stock e importes de unas líneas, siempre con los datos actuales de la base de datos.</summary>
    public async Task<CarritoVista> VistaAsync(List<LineaPedida> lineas, string? entrega, CancellationToken ct = default)
    {
        var tipoEntrega = entrega == "punto_recogida" ? "punto_recogida" : "domicilio";
        var ids = lineas.Select(l => l.IdProducto).ToList();
        var productos = await bd.Producto.AsNoTracking().Where(p => ids.Contains(p.IdProducto))
            .Select(p => new
            {
                p.IdProducto, p.Nombre, p.ImagenUrl, p.Precio, p.IvaPorcentaje, Stock = p.Stock ?? 0,
                EnTienda = p.IdEmpresaNavigation.Tipo == "propia" && p.Activo != false && p.Precio != null,
            })
            .ToDictionaryAsync(p => p.IdProducto, ct);

        var vista = new List<LineaCarritoVista>();
        foreach (var l in lineas)
        {
            if (!productos.TryGetValue(l.IdProducto, out var p)) continue;   // ya no existe: desaparece del carrito
            var precio = p.EnTienda ? ServicioCatalogo.ConIva(p.Precio!.Value, p.IvaPorcentaje) : 0;
            var aviso = !p.EnTienda ? "no_se_vende"
                : p.Stock <= 0 ? "agotado"
                : l.Cantidad > p.Stock ? "faltan"
                : null;
            vista.Add(new LineaCarritoVista(p.IdProducto, p.Nombre, p.ImagenUrl, precio, l.Cantidad, l.Seleccionado,
                ServicioCatalogo.Disponibilidad(p.Stock), p.Stock > 0 && (aviso == "faltan" || p.Stock <= ServicioCatalogo.PocasUnidades) ? p.Stock : null,
                precio * l.Cantidad, aviso));
        }

        var seleccion = vista.Where(v => v.Seleccionado).ToList();
        var importes = await ImportesAsync(
            seleccion.Where(v => productos[v.IdProducto].EnTienda && productos[v.IdProducto].Stock > 0)   // lo agotado no suma
                .Select(v => (productos[v.IdProducto].Precio!.Value, productos[v.IdProducto].IvaPorcentaje, v.Cantidad)).ToList(),
            tipoEntrega, ct);
        return new CarritoVista(vista, vista.Sum(v => v.Cantidad), tipoEntrega, importes,
            seleccion.Count > 0 && seleccion.All(v => v.Aviso is null));
    }

    /// <summary>
    /// Subtotal sin IVA, envío según la entrega (de configuracion, sin IVA) e IVA de cada línea y del envío.
    /// Sin nada seleccionado no hay envío.
    /// </summary>
    public async Task<Importes> ImportesAsync(List<(decimal Precio, decimal Iva, int Cantidad)> lineas, string entrega, CancellationToken ct = default)
    {
        if (lineas.Count == 0) return new Importes(0, 0, 0, 0);
        var envio = await ConfiguracionAsync(entrega == "punto_recogida" ? "coste_envio_punto" : "coste_envio_domicilio", 4.95m, ct);
        var ivaGeneral = await ConfiguracionAsync("iva_general", 21m, ct);
        var subtotal = lineas.Sum(l => l.Precio * l.Cantidad);
        var impuestos = lineas.Sum(l => Redondear(l.Precio * l.Cantidad * l.Iva / 100)) + Redondear(envio * ivaGeneral / 100);
        return new Importes(subtotal, envio, impuestos, subtotal + envio + impuestos);
    }

    /// <summary>Las líneas seleccionadas del carrito del usuario (para hacer el pedido).</summary>
    public async Task<Carrito?> CarritoAsync(int idUsuario, bool crear, CancellationToken ct = default)
    {
        var idCliente = await bd.Cliente.Where(c => c.IdUsuario == idUsuario && c.Activo != false).Select(c => (int?)c.IdCliente).FirstOrDefaultAsync(ct)
            ?? throw new ExcepcionNegocio(403, "Solo los clientes pueden comprar en la tienda.");
        var carrito = await bd.Carrito.Include(c => c.LineaCarrito).FirstOrDefaultAsync(c => c.IdCliente == idCliente, ct);
        if (carrito is null && crear)
            bd.Carrito.Add(carrito = new Carrito { IdCliente = idCliente, FechaModificacion = DateTime.Now });
        return carrito;
    }

    private async Task<decimal> ConfiguracionAsync(string clave, decimal porDefecto, CancellationToken ct)
    {
        var valor = await bd.Configuracion.Where(c => c.Clave == clave).Select(c => c.Valor).FirstOrDefaultAsync(ct);
        return decimal.TryParse(valor, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : porDefecto;
    }

    private static decimal Redondear(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);

    /// <summary>Sin repetidos, con cantidades válidas y como mucho 50 productos distintos.</summary>
    private static List<LineaPedida> Limpiar(List<LineaPedida>? lineas) =>
        (lineas ?? [])
            .Where(l => l.Cantidad > 0)
            .GroupBy(l => l.IdProducto)
            .Select(g => new LineaPedida(g.Key, Math.Min(MaximoPorLinea, g.Sum(l => l.Cantidad)), g.First().Seleccionado))
            .Take(50)
            .ToList();
}
