using System.Globalization;
using System.Security.Cryptography;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Tienda;

public sealed record ProductoTienda(
    int Id, string Nombre, string? Descripcion, string? Categoria, string? ImagenUrl, decimal Precio, decimal IvaPorcentaje,
    int Stock, decimal PesoKg, decimal? AltoCm, decimal? AnchoCm, decimal? LargoCm, bool Fragil);

public sealed record LineaPedida(int IdProducto, int Cantidad);

public sealed record PeticionResumen(List<LineaPedida>? Lineas, string? TipoEntrega);

public sealed record LineaResumen(int IdProducto, string Nombre, int Cantidad, decimal PrecioUnitario, decimal Importe);

public sealed record ResumenPedido(List<LineaResumen> Lineas, decimal Subtotal, decimal CosteEnvio, decimal Impuestos, decimal Total);

/// <summary>Los importes no los manda el navegador: los calcula siempre la API. TotalVisto solo sirve para avisar si han cambiado.</summary>
public sealed record PeticionPedido(
    List<LineaPedida>? Lineas, string? TipoEntrega, int? IdPunto, string? NombreDestinatario, string? Telefono,
    string? Direccion, string? Ciudad, string? CodigoPostal, string? FormaPago, decimal? TotalVisto);

public sealed record PedidoCreado(int IdPedido, string NumeroSeguimiento, decimal Total, DateTime FechaEstimada);

public sealed record DatosEnvio(string Nombre, string? Telefono, string? Direccion, string? Ciudad, string? CodigoPostal);

/// <summary>Catálogo de productos propios y pedidos hechos desde la web.</summary>
public sealed class ServicioTienda(AmasonContext bd)
{
    private const int CantidadMaxima = 999;
    private const int LineasMaximas = 50;

    public Task<List<ProductoTienda>> ProductosAsync(CancellationToken ct = default) =>
        ALaVenta().AsNoTracking().OrderBy(p => p.Nombre).Select(p => new ProductoTienda(
                p.IdProducto, p.Nombre, p.Descripcion, p.IdCategoriaNavigation != null ? p.IdCategoriaNavigation.Nombre : null,
                p.ImagenUrl, p.Precio!.Value, p.IvaPorcentaje, p.Stock ?? 0, p.PesoKg, p.AltoCm, p.AnchoCm, p.LargoCm, p.Fragil))
            .ToListAsync(ct);

    public async Task<ResumenPedido> ResumenAsync(PeticionResumen p, CancellationToken ct = default) =>
        (await CalcularAsync(p.Lineas, TipoEntrega(p.TipoEntrega), ct)).Resumen;

    /// <summary>Nombre, teléfono y dirección principal del cliente, para no tener que volver a escribirlos.</summary>
    public async Task<DatosEnvio> DatosEnvioAsync(int idUsuario, CancellationToken ct = default)
    {
        var c = await ClienteAsync(idUsuario, ct);
        var d = await bd.Direccion.AsNoTracking().Where(x => x.IdCliente == c.IdCliente)
            .OrderByDescending(x => x.Principal).ThenBy(x => x.IdDireccion).FirstOrDefaultAsync(ct);
        return d is null
            ? new DatosEnvio(c.Nombre, c.Telefono, c.Direccion, c.Ciudad, c.CodigoPostal)
            : new DatosEnvio(c.Nombre, c.Telefono, d.Direccion1, d.Ciudad, d.CodigoPostal);
    }

    /// <summary>Crea el pedido, su paquete y el pago pendiente. Se guarda todo o nada (un solo SaveChanges).</summary>
    public async Task<PedidoCreado> CrearAsync(int idUsuario, PeticionPedido p, CancellationToken ct = default)
    {
        var cliente = await ClienteAsync(idUsuario, ct);
        if (p.FormaPago is not ("tarjeta" or "efectivo"))
            throw new ExcepcionNegocio(400, "Elige cómo quieres pagar.");
        var tipoEntrega = TipoEntrega(p.TipoEntrega);
        var nombre = Obligatorio(p.NombreDestinatario, "el nombre de quien recibe el pedido", 150);
        var telefono = Obligatorio(p.Telefono, "un teléfono de contacto", 20);

        var (resumen, productos) = await CalcularAsync(p.Lineas, tipoEntrega, ct);
        if (p.TotalVisto is { } visto && visto != resumen.Total)
            throw new ExcepcionNegocio(409, "Los precios han cambiado mientras hacías el pedido. Revisa el nuevo total y vuelve a confirmar.");

        var (direccion, cp, idPunto) = await DestinoAsync(tipoEntrega, p, ct);
        var peso = resumen.Lineas.Sum(l => productos[l.IdProducto].PesoKg * l.Cantidad);
        var tarifa = await TarifaAsync(peso, ct);
        var ahora = DateTime.Now;
        var fechaEstimada = ahora.AddDays((double)await ConfiguracionAsync("dias_entrega", 3, ct));

        var pedido = new Pedido
        {
            IdCliente = cliente.IdCliente, Tipo = "compra", Canal = "web", Estado = "pendiente", Fecha = ahora, FormaPago = p.FormaPago,
            Subtotal = resumen.Subtotal, CosteEnvio = resumen.CosteEnvio, Impuestos = resumen.Impuestos, Total = resumen.Total,
            LineaPedido = [.. resumen.Lineas.Select(l => new LineaPedido
            {
                IdProducto = l.IdProducto, Cantidad = l.Cantidad, PrecioUnitario = l.PrecioUnitario
            })]
        };
        var paquete = new Paquete
        {
            NumeroSeguimiento = await NumeroSeguimientoAsync(ct),
            CodigoQr = Guid.NewGuid().ToString(),
            CodigoRecogida = RandomNumberGenerator.GetInt32(10_000).ToString("D4", CultureInfo.InvariantCulture),
            IdEmpresa = productos.Values.First().IdEmpresa,
            IdTarifa = tarifa,
            TipoEntrega = tipoEntrega,
            IdPunto = idPunto,
            NombreDestinatario = nombre,
            // Solo se conoce el DNI si lo recibe el propio cliente
            DniDestinatario = cliente.Tipo == "particular" && nombre.Equals(cliente.Nombre, StringComparison.OrdinalIgnoreCase) ? cliente.NifCif : null,
            DireccionDestino = direccion,
            CpDestino = cp,
            TelefonoDestino = telefono,
            EmailDestinatario = cliente.Email,
            PesoKg = peso,
            Estado = "en_preparacion",
            FechaEstimada = fechaEstimada
        };
        pedido.Paquete.Add(paquete);
        if (resumen.Total > 0)
            pedido.Pago.Add(new Pago { Importe = resumen.Total, Metodo = p.FormaPago, Estado = "pendiente", Fecha = ahora });

        bd.Pedido.Add(pedido);
        await bd.SaveChangesAsync(ct);
        return new PedidoCreado(pedido.IdPedido, paquete.NumeroSeguimiento, pedido.Total, fechaEstimada);
    }

    /// <summary>Precios sin IVA. Cada producto lleva su IVA y el envío, el general; se redondea una sola vez, al final.</summary>
    public static ResumenPedido Calcular(IEnumerable<(Producto Producto, int Cantidad)> lineas, decimal costeEnvio, decimal ivaEnvio)
    {
        var lista = lineas.ToList();
        var detalle = lista.Select(l => new LineaResumen(
            l.Producto.IdProducto, l.Producto.Nombre, l.Cantidad, l.Producto.Precio!.Value, l.Producto.Precio.Value * l.Cantidad)).ToList();
        var subtotal = detalle.Sum(l => l.Importe);
        var impuestos = Math.Round(
            lista.Sum(l => l.Producto.Precio!.Value * l.Cantidad * l.Producto.IvaPorcentaje / 100) + costeEnvio * ivaEnvio / 100,
            2, MidpointRounding.AwayFromZero);
        return new ResumenPedido(detalle, subtotal, costeEnvio, impuestos, subtotal + costeEnvio + impuestos);
    }

    private async Task<(ResumenPedido Resumen, Dictionary<int, Producto> Productos)> CalcularAsync(
        List<LineaPedida>? lineas, string tipoEntrega, CancellationToken ct)
    {
        if (lineas is null or { Count: 0 }) throw new ExcepcionNegocio(400, "El carrito está vacío.");
        if (lineas.Any(l => l is null or { Cantidad: < 1 or > CantidadMaxima }))
            throw new ExcepcionNegocio(400, $"La cantidad de cada producto tiene que estar entre 1 y {CantidadMaxima}.");
        if (lineas.Count > LineasMaximas)
            throw new ExcepcionNegocio(400, $"Un pedido puede tener como mucho {LineasMaximas} productos distintos.");

        var cantidades = lineas.GroupBy(l => l.IdProducto).ToDictionary(g => g.Key, g => g.Sum(l => l.Cantidad));
        var ids = cantidades.Keys.ToList();
        var productos = await ALaVenta().AsNoTracking().Where(p => ids.Contains(p.IdProducto)).ToDictionaryAsync(p => p.IdProducto, ct);
        if (productos.Count != ids.Count)
            throw new ExcepcionNegocio(409, "Uno de los productos del carrito ya no está a la venta. Quítalo para continuar.");
        foreach (var (id, cantidad) in cantidades)
        {
            var stock = productos[id].Stock ?? 0;
            if (cantidad > stock)
                throw new ExcepcionNegocio(409, stock == 0
                    ? $"«{productos[id].Nombre}» está agotado."
                    : $"De «{productos[id].Nombre}» solo quedan {stock} unidades.");
        }

        var coste = tipoEntrega == "domicilio"
            ? await ConfiguracionAsync("coste_envio_domicilio", 4.95m, ct)
            : await ConfiguracionAsync("coste_envio_punto", 2.95m, ct);
        var iva = await ConfiguracionAsync("iva_general", 21, ct);
        return (Calcular(cantidades.Select(c => (productos[c.Key], c.Value)), coste, iva), productos);
    }

    private IQueryable<Producto> ALaVenta() =>
        bd.Producto.Where(p => p.IdEmpresaNavigation.Tipo == "propia" && p.Activo != false && p.Precio != null);

    private async Task<Cliente> ClienteAsync(int idUsuario, CancellationToken ct)
    {
        var c = await bd.Cliente.AsNoTracking().FirstOrDefaultAsync(x => x.IdUsuario == idUsuario && x.IdUsuarioNavigation!.Activo != false, ct)
            ?? throw new ExcepcionNegocio(403, "Para comprar necesitas una cuenta de cliente.");
        return c.Activo != false ? c : throw new ExcepcionNegocio(403, "Tu cuenta de cliente está desactivada.");
    }

    private async Task<(string Direccion, string CodigoPostal, int? IdPunto)> DestinoAsync(string tipoEntrega, PeticionPedido p, CancellationToken ct)
    {
        if (tipoEntrega == "punto_recogida")
        {
            var punto = await bd.PuntoColaborador.AsNoTracking()
                .FirstOrDefaultAsync(x => x.IdUsuario == p.IdPunto && x.Estado == "aprobada" && x.Activo != false, ct)
                ?? throw new ExcepcionNegocio(400, "Elige un punto de recogida disponible.");
            return (Destino(punto.Direccion, punto.Ciudad), punto.CodigoPostal, punto.IdUsuario);
        }
        var direccion = Obligatorio(p.Direccion, "la dirección", 255);
        var ciudad = Obligatorio(p.Ciudad, "la ciudad", 100);
        if (!Validaciones.EsCodigoPostal(p.CodigoPostal))
            throw new ExcepcionNegocio(400, "El código postal debe tener 5 números.");
        return (Destino(direccion, ciudad), p.CodigoPostal!.Trim(), null);
    }

    /// <summary>El paquete no tiene columna de ciudad: va junto a la dirección.</summary>
    private static string Destino(string direccion, string ciudad)
    {
        var destino = $"{direccion}, {ciudad}";
        return destino.Length <= 255 ? destino : throw new ExcepcionNegocio(400, "La dirección es demasiado larga.");
    }

    /// <summary>La tarifa de paquete más pequeña en la que cabe el peso.</summary>
    private async Task<int> TarifaAsync(decimal peso, CancellationToken ct)
    {
        var tarifas = await bd.Tarifa.AsNoTracking().Where(t => t.TipoEnvio == "paquete" && t.Activa != false)
            .OrderBy(t => t.PesoMaxKg).ThenBy(t => t.IdTarifa).ToListAsync(ct);
        if (tarifas.Count == 0) throw new ExcepcionNegocio(409, "Ahora mismo no podemos preparar envíos: no hay tarifas configuradas.");
        return tarifas.FirstOrDefault(t => t.PesoMaxKg >= peso)?.IdTarifa
            ?? throw new ExcepcionNegocio(409, string.Create(CultureInfo.GetCultureInfo("es-ES"),
                $"El pedido pesa {peso:0.##} kg y el máximo por paquete es {tarifas[^1].PesoMaxKg:0.##} kg. Divídelo en varios pedidos."));
    }

    private async Task<string> NumeroSeguimientoAsync(CancellationToken ct)
    {
        while (true)
        {
            var numero = $"AMS{RandomNumberGenerator.GetInt32(1_000_000_000):D9}";
            if (!await bd.Paquete.AnyAsync(p => p.NumeroSeguimiento == numero, ct)) return numero;
        }
    }

    private async Task<decimal> ConfiguracionAsync(string clave, decimal porDefecto, CancellationToken ct) =>
        decimal.TryParse(await bd.Configuracion.Where(c => c.Clave == clave).Select(c => c.Valor).FirstOrDefaultAsync(ct),
            NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) ? v : porDefecto;

    private static string TipoEntrega(string? valor) =>
        valor is "domicilio" or "punto_recogida" ? valor : throw new ExcepcionNegocio(400, "Elige cómo quieres recibir el pedido.");

    private static string Obligatorio(string? valor, string que, int maximo)
    {
        var v = Validaciones.Limpio(valor) ?? throw new ExcepcionNegocio(400, $"Falta {que}.");
        return v.Length <= maximo ? v : throw new ExcepcionNegocio(400, $"{char.ToUpper(que[0])}{que[1..]} no puede tener más de {maximo} caracteres.");
    }
}
