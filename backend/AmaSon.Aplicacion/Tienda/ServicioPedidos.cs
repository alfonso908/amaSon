using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Pagos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AmaSon.Aplicacion.Tienda;

public sealed record DireccionNueva(string? Direccion, string? Ciudad, string? CodigoPostal, string? Provincia, bool Guardar = false);

/// <param name="Entrega">domicilio o punto_recogida.</param>
/// <param name="Plazos">Solo con forma de pago "plazos": 2, 3 o 6 meses.</param>
/// <param name="FechaPago">Solo con "fecha_indicada": entre mañana y 30 días.</param>
public sealed record PeticionPedido(
    string? Entrega, int? IdDireccion, DireccionNueva? Direccion, int? IdPunto,
    string? NombreDestinatario, string? Telefono, string? FormaPago, int? Plazos, DateOnly? FechaPago);

/// <param name="Pago">Si hay que pagar ahora con tarjeta: el formulario que el navegador envía a REDSYS.</param>
public sealed record PedidoCreado(int IdPedido, FormularioRedsys? Pago);

/// <param name="Seguimiento">El número del envío contratado, si lo pagado es un envío.</param>
public sealed record ResultadoPago(int IdPedido, bool Autorizado, string Mensaje, string? Seguimiento = null);

public sealed record DireccionCliente(int Id, string Direccion, string Ciudad, string CodigoPostal, string? Provincia, bool Principal);

public sealed record OpcionesCompra(List<string> FormasPago, List<DireccionCliente> Direcciones, string Nombre, string? Telefono);

public sealed record PedidoResumen(
    int Id, DateTime Fecha, string Tipo, string Estado, string FormaPago, decimal Total, int Articulos,
    string EstadoPago, bool PuedeCancelar, bool PuedePagar);

public sealed record LineaPedidoVista(int IdProducto, string Nombre, int Cantidad, decimal PrecioConIva, decimal ImporteConIva);

/// <param name="FechaRecogida">Cuándo pasa el repartidor por su casa. Sin ella, lo lleva el cliente a un punto.</param>
/// <param name="Reembolso">Lo que se le devuelve, cuando logística ha comprobado el paquete.</param>
/// <param name="Efectivo">Lo que tiene todavía por recoger en un punto.</param>
public sealed record DevolucionVista(string Estado, DateTime Fecha, string? Motivo, string? Punto, DateOnly? FechaRecogida = null,
    string? FranjaRecogida = null, decimal? Reembolso = null, DateTime? FechaReembolso = null, EfectivoPorRecoger? Efectivo = null);

/// <param name="FechaRecogida">Con la franja (manana o tarde), si quiere que pasemos a recogerlo. Sin ellas, lo lleva a un punto de recogida.</param>
public sealed record PeticionDevolucion(string? NumeroSeguimiento, string? Motivo, DateOnly? FechaRecogida = null, string? FranjaRecogida = null);

/// <summary>De un envío contratado: qué es, desde dónde sale y cuándo se recoge. Sin fecha, lo lleva el cliente al almacén.</summary>
public sealed record OrigenVista(string Contenido, string? Nombre, string Direccion, DateOnly? FechaRecogida, string? FranjaRecogida);

/// <param name="Devolver">Por dónde lo recibió, si se puede devolver ("domicilio" o "punto_recogida"): es lo que se le propone, pero puede elegir.</param>
/// <param name="CodigoQr">El QR que nace con el pedido y lo acompaña hasta la entrega (y la devolución). Null si está cancelado o ya devuelto.</param>
public sealed record PaqueteVista(
    string NumeroSeguimiento, string Estado, string TipoEntrega, string Destino, string? CodigoRecogida, DateTime? FechaEstimada,
    DevolucionVista? Devolucion = null, string? Devolver = null, string? CodigoQr = null, OrigenVista? Origen = null);

public sealed record PagoVista(int Id, decimal Importe, string Metodo, string Estado, int? NumeroPlazo, DateOnly? FechaPrevista, DateTime Fecha);

public sealed record PedidoDetalle(
    PedidoResumen Resumen, decimal Subtotal, decimal CosteEnvio, decimal Impuestos,
    List<LineaPedidoVista> Lineas, List<PaqueteVista> Paquetes, List<PagoVista> Pagos, decimal? ImporteAPagar);

/// <summary>
/// Pedidos de la tienda. El pedido nace "pendiente" con su paquete "en preparación" (el paquete guarda la entrega);
/// un empleado lo confirma después, y entonces sale el stock (trigger). Lo que se paga con tarjeta va por REDSYS.
/// </summary>
public sealed class ServicioPedidos(
    AmasonContext bd, ServicioCarrito carrito, ServicioCatalogo catalogo, ClienteRedsys redsys, DireccionWeb web, ILogger<ServicioPedidos> log)
{
    public static readonly string[] FormasEspeciales = ["plazos", "fecha_indicada", "fraccionado"];
    public static readonly int[] PlazosPosibles = [2, 3, 6];

    public async Task<OpcionesCompra> OpcionesAsync(int idUsuario, CancellationToken ct = default)
    {
        var c = await ClienteAsync(idUsuario, ct);
        var especiales = await bd.ClienteFormaPago.Where(f => f.IdCliente == c.IdCliente).Select(f => f.FormaPago).ToListAsync(ct);
        var direcciones = await bd.Direccion.AsNoTracking().Where(d => d.IdCliente == c.IdCliente)
            .OrderByDescending(d => d.Principal).ThenBy(d => d.IdDireccion)
            .Select(d => new DireccionCliente(d.IdDireccion, d.Direccion1, d.Ciudad, d.CodigoPostal, d.Provincia, d.Principal))
            .ToListAsync(ct);
        return new OpcionesCompra(["tarjeta", "efectivo", .. FormasEspeciales.Where(especiales.Contains)],
            direcciones, c.Nombre, c.Telefono);
    }

    public async Task<PedidoCreado> CrearAsync(int idUsuario, PeticionPedido p, CancellationToken ct = default)
    {
        var cliente = await ClienteAsync(idUsuario, ct);
        await ValidarFormaPagoAsync(cliente, p, ct);

        // Lo que se compra: lo seleccionado en el carrito
        var carro = await carrito.CarritoAsync(idUsuario, crear: false, ct);
        var seleccion = carro?.LineaCarrito.Where(l => l.Seleccionado != false).ToList() ?? [];
        if (seleccion.Count == 0) throw new ExcepcionNegocio(400, "No hay nada seleccionado en el carrito.");

        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct) : null;
        var (pedido, pagoAhora) = await NuevoPedidoAsync(cliente, seleccion.Select(l => (l.IdProducto, l.Cantidad)).ToList(), p, "web", null, ct);
        bd.LineaCarrito.RemoveRange(seleccion);
        try
        {
            await bd.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // El mismo carrito comprado dos veces a la vez (doble clic, dos ventanas): solo vale el primero
            throw new ExcepcionNegocio(409, "Este carrito ya se ha comprado o ha cambiado. Revisa tus pedidos antes de volver a intentarlo.");
        }

        FormularioRedsys? formulario = null;
        if (pagoAhora is not null)
            formulario = await IniciarPagoAsync(pagoAhora, pedido.IdPedido, ct);
        else
        {
            // Sin pago con tarjeta en el momento, logística ya puede prepararlo y la empresa que vende ya sabe que tiene una venta
            await AvisarLogisticaAsync(pedido.IdPedido, ct);
            await AvisosEmpresa.VentaAsync(bd, pedido.IdPedido, ct);
            await bd.SaveChangesAsync(ct);
        }
        if (transaccion is not null) await transaccion.CommitAsync(ct);
        return new PedidoCreado(pedido.IdPedido, formulario);
    }

    /// <summary>
    /// Pedido por teléfono, que registra un trabajador para un cliente. No se cobra nada en el momento:
    /// lo que va con tarjeta queda pendiente y se le manda al cliente un enlace de pago.
    /// </summary>
    public async Task<int> CrearPorTelefonoAsync(int idEmpleado, int idCliente, IReadOnlyList<(int IdProducto, int Cantidad)> lineas,
        PeticionPedido p, CancellationToken ct = default)
    {
        var cliente = await bd.Cliente.FirstOrDefaultAsync(c => c.IdCliente == idCliente && c.Activo != false, ct)
                      ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese cliente o está dado de baja.");
        await ValidarFormaPagoAsync(cliente, p, ct);
        if (lineas.Count == 0) throw new ExcepcionNegocio(400, "Añade al menos un producto.");
        if (lineas.Any(l => l.Cantidad is < 1 or > ServicioCarrito.MaximoPorLinea))
            throw new ExcepcionNegocio(400, $"La cantidad tiene que estar entre 1 y {ServicioCarrito.MaximoPorLinea}.");
        if (lineas.Select(l => l.IdProducto).Distinct().Count() != lineas.Count)
            throw new ExcepcionNegocio(400, "Cada producto solo puede ir en una línea.");

        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct) : null;
        var (pedido, _) = await NuevoPedidoAsync(cliente, lineas, p, "telefono", idEmpleado, ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
        return pedido.IdPedido;
    }

    private async Task ValidarFormaPagoAsync(Cliente cliente, PeticionPedido p, CancellationToken ct)
    {
        var forma = p.FormaPago ?? "";
        if (forma is not ("tarjeta" or "efectivo") && !FormasEspeciales.Contains(forma))
            throw new ExcepcionNegocio(400, "Elige una forma de pago.");
        if (FormasEspeciales.Contains(forma)
            && !await bd.ClienteFormaPago.AnyAsync(f => f.IdCliente == cliente.IdCliente && f.FormaPago == forma, ct))
            throw new ExcepcionNegocio(403, "Esa forma de pago no está autorizada para tu cuenta.");
        if (forma == "plazos" && !PlazosPosibles.Contains(p.Plazos ?? 0))
            throw new ExcepcionNegocio(400, "Elige en cuántos plazos quieres pagar: 2, 3 o 6.");
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        if (forma == "fecha_indicada" && (p.FechaPago is null || p.FechaPago <= hoy || p.FechaPago > hoy.AddDays(30)))
            throw new ExcepcionNegocio(400, "Elige una fecha de pago entre mañana y dentro de 30 días.");
    }

    /// <summary>Crea el pedido, su paquete y sus pagos con los precios y el stock de ahora. Devuelve el pago que se cobra ya con tarjeta, si lo hay.</summary>
    private async Task<(Pedido Pedido, Pago? PagoAhora)> NuevoPedidoAsync(Cliente cliente, IReadOnlyList<(int IdProducto, int Cantidad)> seleccion,
        PeticionPedido p, string canal, int? registradoPor, CancellationToken ct)
    {
        var forma = p.FormaPago!;
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var ids = seleccion.Select(l => l.IdProducto).ToList();
        var productos = await catalogo.DeLaTienda().Where(x => ids.Contains(x.IdProducto)).ToDictionaryAsync(x => x.IdProducto, ct);
        var problemas = seleccion.Select(l => !productos.TryGetValue(l.IdProducto, out var pr) ? "un producto ya no se vende"
                : (pr.Stock ?? 0) < l.Cantidad ? $"de «{pr.Nombre}» solo quedan {pr.Stock ?? 0}" : null)
            .Where(x => x is not null).ToList();
        if (problemas.Count > 0)
            throw new ExcepcionNegocio(409, canal == "web" ? $"Revisa el carrito: {string.Join("; ", problemas)}." : $"Revisa los productos: {string.Join("; ", problemas)}.");

        var destino = await DestinoAsync(cliente, p, ct);
        var importes = await carrito.ImportesAsync(
            seleccion.Select(l => (productos[l.IdProducto].Precio!.Value, productos[l.IdProducto].IvaPorcentaje, l.Cantidad)).ToList(),
            destino.TipoEntrega, ct);
        var envios = await EnviosAsync(seleccion, productos, ct);

        if (destino.Guardar is not null) bd.Direccion.Add(destino.Guardar);

        var pedido = new Pedido
        {
            IdCliente = cliente.IdCliente, Tipo = "compra", Fecha = DateTime.Now, Canal = canal, Estado = "pendiente", FormaPago = forma,
            Subtotal = importes.Subtotal, CosteEnvio = importes.CosteEnvio, Impuestos = importes.Impuestos, Total = importes.Total,
            RegistradoPor = registradoPor,
        };
        foreach (var l in seleccion)
            pedido.LineaPedido.Add(new LineaPedido { IdProducto = l.IdProducto, Cantidad = l.Cantidad, PrecioUnitario = productos[l.IdProducto].Precio!.Value });
        bd.Pedido.Add(pedido);
        await bd.SaveChangesAsync(ct);

        var diasEntrega = int.TryParse(await bd.Configuracion.Where(c => c.Clave == "dias_entrega").Select(c => c.Valor).FirstOrDefaultAsync(ct), out var d) ? d : 3;
        foreach (var e in envios)
        {
            var paquete = new Paquete
            {
                NumeroSeguimiento = await NuevoNumeroSeguimientoAsync(ct),
                CodigoQr = Guid.NewGuid().ToString(),
                CodigoRecogida = RandomNumberGenerator.GetInt32(0, 10000).ToString("D4"),
                IdEmpresa = e.IdEmpresa,
                IdPedido = pedido.IdPedido,
                IdTarifa = e.IdTarifa,
                TipoEntrega = destino.TipoEntrega,
                IdPunto = destino.IdPunto,
                NombreDestinatario = destino.Nombre,
                DireccionDestino = destino.Direccion,
                CpDestino = destino.CodigoPostal,
                TelefonoDestino = destino.Telefono,
                DireccionOrigen = e.DireccionOrigen,
                CpOrigen = e.CpOrigen,
                PesoKg = Math.Max(0.01m, e.PesoKg),
                Estado = "en_preparacion",
                FechaEstimada = DateTime.Today.AddDays(diasEntrega),
            };
            foreach (var l in pedido.LineaPedido.Where(l => e.Productos.Contains(l.IdProducto))) l.IdPaqueteNavigation = paquete;
            bd.Paquete.Add(paquete);
            await bd.SaveChangesAsync(ct);   // el siguiente número de seguimiento sale del último guardado
        }

        var pagoAhora = CrearPagos(pedido, forma, p.Plazos, p.FechaPago, hoy);
        await bd.SaveChangesAsync(ct);
        return (pedido, pagoAhora);
    }

    private sealed record Envio(int IdEmpresa, int IdTarifa, decimal PesoKg, string? DireccionOrigen, string? CpOrigen, HashSet<int> Productos);

    /// <summary>
    /// Los paquetes del pedido, según de dónde sale cada producto: uno con todo lo que está en el almacén de amaSón (también
    /// lo de los vendedores que lo guardan allí) y uno por cada vendedor que lo tiene en el suyo, que lleva su dirección.
    /// </summary>
    private async Task<List<Envio>> EnviosAsync(IReadOnlyList<(int IdProducto, int Cantidad)> seleccion, Dictionary<int, Producto> productos, CancellationToken ct)
    {
        var propia = await bd.Empresa.Where(e => e.Tipo == "propia").Select(e => e.IdEmpresa).FirstAsync(ct);
        var envios = new List<Envio>();
        foreach (var grupo in seleccion.GroupBy(l => productos[l.IdProducto].OrigenEnvio == "vendedor" ? productos[l.IdProducto].IdEmpresa : propia)
                     .OrderBy(g => g.Key == propia ? 0 : 1).ThenBy(g => g.Key))
        {
            var peso = grupo.Sum(l => productos[l.IdProducto].PesoKg * l.Cantidad);
            var tarifa = await bd.Tarifa.Where(t => t.TipoEnvio == "paquete" && t.Activa != false && t.PesoMaxKg >= peso)
                             .OrderBy(t => t.PesoMaxKg).Select(t => (int?)t.IdTarifa).FirstOrDefaultAsync(ct)
                         ?? throw new ExcepcionNegocio(409, $"El pedido pesa {peso:0.##} kg y no cabe en un paquete. Divídelo en varios pedidos.");
            var almacen = grupo.Key == propia ? null
                : await bd.Empresa.Where(e => e.IdEmpresa == grupo.Key).Select(e => e.IdClienteNavigation!.Vendedor).FirstOrDefaultAsync(ct)
                  ?? throw new ExcepcionNegocio(409, "Un producto del pedido ya no se vende. Quítalo y vuelve a intentarlo.");
            var direccion = almacen is null ? null : $"{almacen.DireccionAlmacen}, {almacen.CiudadAlmacen}";
            envios.Add(new Envio(grupo.Key, tarifa, peso, direccion?.Length > 255 ? direccion[..255] : direccion, almacen?.CpAlmacen,
                grupo.Select(l => l.IdProducto).ToHashSet()));
        }
        return envios;
    }

    /// <summary>Vuelve a intentar el pago con tarjeta pendiente que toca (el que falló o el plazo que ya vence).</summary>
    public async Task<FormularioRedsys> PagarAsync(int idUsuario, int idPedido, CancellationToken ct = default)
    {
        var pedido = await MiPedidoAsync(idUsuario, idPedido, ct);
        var pago = (pedido.Estado == "cancelado" ? null : PagoQueToca(pedido.Pago))
            ?? throw new ExcepcionNegocio(409, "Este pedido no tiene ningún pago con tarjeta pendiente ahora.");
        pago.Estado = "pendiente";
        await bd.SaveChangesAsync(ct);
        return await IniciarPagoAsync(pago, idPedido, ct);
    }

    /// <summary>
    /// Respuesta de REDSYS (la vuelta del navegador o el aviso del servidor). Solo vale si la firma es buena;
    /// si llega dos veces, la segunda no cambia nada.
    /// </summary>
    public async Task<ResultadoPago> RegistrarRespuestaAsync(string? version, string? parametros, string? firma, CancellationToken ct = default)
    {
        var r = redsys.Comprobar(version, parametros, firma)
            ?? throw new ExcepcionNegocio(400, "La respuesta del pago no es válida.");
        var t = await bd.TransaccionRedsys.Include(x => x.IdPagoNavigation)
                    .FirstOrDefaultAsync(x => x.DsOrder == r.Orden && x.Tipo == "pago", ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese pago.");
        var idPedido = t.IdPagoNavigation.IdPedido ?? 0;
        if (t.Estado == "iniciada")
        {
            // La venta se avisa con el primer pago del pedido, no con cada plazo
            var primerPago = !await bd.Pago.AnyAsync(x => x.IdPedido == idPedido && x.Estado == "pagado" && x.IdPago != t.IdPago, ct);
            t.Estado = r.Autorizada ? "autorizada" : "denegada";
            t.CodigoRespuesta = r.CodigoRespuesta;
            t.CodigoAutorizacion = r.CodigoAutorizacion;
            t.DatosRespuesta = r.Json;
            // Un pago a cuenta que la empresa adelanta con tarjeta: si el banco no lo acepta, sigue pendiente para su día de cobro
            var aCuenta = t.IdPagoNavigation.Metodo == "transferencia";
            t.IdPagoNavigation.Estado = r.Autorizada ? "pagado" : aCuenta ? "pendiente" : "fallido";
            if (r.Autorizada) t.IdPagoNavigation.Metodo = "tarjeta";
            t.IdPagoNavigation.ReferenciaRedsys = r.Orden;
            t.IdPagoNavigation.Fecha = DateTime.Now;
            // Un envío pagado queda confirmado: no hay stock que revisar y ya puede entrar en una ruta
            if (r.Autorizada && await bd.Pedido.FirstOrDefaultAsync(x => x.IdPedido == idPedido && x.Tipo == "envio" && x.Estado == "pendiente", ct) is { } envio)
                envio.Estado = "en_curso";
            if (r.Autorizada && !aCuenta) await AvisarLogisticaAsync(idPedido, ct);   // a cuenta ya se avisó al crearlo
            if (r.Autorizada && !aCuenta && primerPago) await AvisosEmpresa.VentaAsync(bd, idPedido, ct);
            await bd.SaveChangesAsync(ct);
            if (r.Autorizada) await Cobros.CerrarFacturaSiPagadaAsync(bd, idPedido, ct);
        }
        var seguimiento = t.Estado != "autorizada" ? null
            : await bd.Paquete.Where(x => x.IdPedido == idPedido && x.IdPedidoNavigation!.Tipo == "envio").Select(x => x.NumeroSeguimiento).FirstOrDefaultAsync(ct);
        return t.Estado == "autorizada"
            ? new ResultadoPago(idPedido, true, "Pago hecho. Hemos recibido tu pedido.", seguimiento)
            : new ResultadoPago(idPedido, false, "El banco no ha aceptado el pago. El pedido está guardado: puedes volver a intentarlo desde Mis pedidos.");
    }

    /// <summary>
    /// Aviso en la campana de logística por cada paquete de un pedido que ya se puede preparar: el número de seguimiento
    /// y, si sale del almacén de un vendedor o de casa de un particular, que hay que pasar a recogerlo. No guarda: lo hace quien llama.
    /// </summary>
    internal async Task AvisarLogisticaAsync(int idPedido, CancellationToken ct)
    {
        if (await DepartamentoRepartoAsync(ct) is not { } departamento) return;
        var paquetes = await bd.Paquete.AsNoTracking().Where(x => x.IdPedido == idPedido)
            .Select(x => new { x.IdPaquete, x.NumeroSeguimiento, x.DireccionOrigen, x.CpOrigen }).ToListAsync(ct);
        foreach (var x in paquetes)
            bd.Alerta.Add(new Alerta
            {
                IdDepartamento = departamento, Tipo = "cambio_estado_paquete", IdPaquete = x.IdPaquete, Fecha = DateTime.Now,
                Mensaje = x.DireccionOrigen is null
                    ? $"Pedido {idPedido}: el paquete {x.NumeroSeguimiento} está listo para preparar en el almacén."
                    : $"Pedido {idPedido}: hay que recoger el paquete {x.NumeroSeguimiento} en {x.DireccionOrigen} ({x.CpOrigen}).",
            });
    }

    private Task<int?> DepartamentoRepartoAsync(CancellationToken ct) => bd.Departamento
        .Where(d => bd.Configuracion.Any(c => c.Clave == "departamento_alertas_reparto" && c.Valor == d.Nombre))
        .Select(d => (int?)d.IdDepartamento).FirstOrDefaultAsync(ct);

    public async Task<List<PedidoResumen>> MisPedidosAsync(int idUsuario, CancellationToken ct = default)
    {
        var c = await ClienteAsync(idUsuario, ct);
        var pedidos = await Pedidos().Where(x => x.IdCliente == c.IdCliente).OrderByDescending(x => x.Fecha).ToListAsync(ct);
        var cancelables = await EnviosCancelablesAsync(pedidos.Select(x => x.IdPedido).ToList(), ct);
        return pedidos.Select(x => Resumen(x, cancelables.Contains(x.IdPedido))).ToList();
    }

    /// <summary>De esos pedidos, los envíos ya en marcha que aún se pueden cancelar: ningún paquete ha salido y nada se ha cobrado en un recibo.</summary>
    private async Task<HashSet<int>> EnviosCancelablesAsync(List<int> ids, CancellationToken ct) =>
        (await bd.Pedido.AsNoTracking()
            .Where(p => ids.Contains(p.IdPedido) && p.Tipo == "envio" && p.Estado == "en_curso"
                        && p.Paquete.Any() && p.Paquete.All(q => q.Estado == "en_preparacion")
                        && !p.Pago.Any(pg => pg.Estado == "pagado" && pg.Metodo != "tarjeta"))
            .Select(p => p.IdPedido).ToListAsync(ct)).ToHashSet();

    public async Task<PedidoDetalle> DetalleAsync(int idUsuario, int idPedido, CancellationToken ct = default)
    {
        var pedido = await MiPedidoAsync(idUsuario, idPedido, ct);
        var paquetes = await bd.Paquete.AsNoTracking().Where(x => x.IdPedido == idPedido).Include(x => x.IdPuntoNavigation)
            .Include(x => x.Devolucion).ThenInclude(d => d.IdPuntoNavigation).ToListAsync(ct);
        var cancelable = (await EnviosCancelablesAsync([idPedido], ct)).Count > 0;
        var efectivo = new Dictionary<int, EfectivoPorRecoger?>();
        foreach (var x in paquetes)
            if (x.Devolucion.MaxBy(d => d.IdDevolucion) is { ReembolsadoPor: not null, Estado: "recibida" } d)
                efectivo[x.IdPaquete] = await ServicioDevoluciones.PorRecogerAsync(bd, x, d, ct);
        return new PedidoDetalle(Resumen(pedido, cancelable), pedido.Subtotal, pedido.CosteEnvio, pedido.Impuestos,
            pedido.LineaPedido.Select(l =>
            {
                var precio = ServicioCatalogo.ConIva(l.PrecioUnitario, l.IdProductoNavigation.IvaPorcentaje);
                return new LineaPedidoVista(l.IdProducto, l.IdProductoNavigation.Nombre, l.Cantidad, precio, precio * l.Cantidad);
            }).ToList(),
            paquetes.Select(x =>
            {
                var devolucion = x.Devolucion.MaxBy(d => d.IdDevolucion);
                var devolver = ComoDevolver(pedido, x, devolucion);
                return new PaqueteVista(x.NumeroSeguimiento, x.Estado, x.TipoEntrega,
                    x.IdPuntoNavigation is { } pt ? $"{pt.NombreComercial}, {pt.Direccion}, {pt.Ciudad}" : $"{x.DireccionDestino} ({x.CpDestino})",
                    x.Estado is "entregado" or "cancelado" or "devuelto" ? null : x.CodigoRecogida, x.FechaEstimada,
                    devolucion is null ? null : new DevolucionVista(devolucion.Estado, devolucion.FechaSolicitud, devolucion.Motivo, devolucion.IdPuntoNavigation?.NombreComercial,
                        x.FechaRecogida, x.FranjaRecogida, devolucion.ImporteReembolso, devolucion.FechaReembolso, efectivo.GetValueOrDefault(x.IdPaquete)),
                    devolver, x.Estado is "cancelado" or "devuelto" ? null : x.CodigoQr, OrigenDe(x));
            }).ToList(),
            pedido.Pago.OrderBy(x => x.NumeroPlazo ?? 0).ThenBy(x => x.IdPago)
                .Select(x => new PagoVista(x.IdPago, x.Importe, x.Metodo, x.Estado, x.NumeroPlazo, x.FechaPrevista, x.Fecha)).ToList(),
            pedido.Estado == "cancelado" ? null : PagoQueToca(pedido.Pago)?.Importe);
    }

    /// <summary>
    /// El cliente pide devolver un paquete que ha recibido. Como al enviar algo: con día y franja un repartidor pasa por la
    /// dirección de entrega; sin ellos lo lleva él a cualquier punto de recogida. El paquete conserva su QR.
    /// </summary>
    public async Task<int> SolicitarDevolucionAsync(int idUsuario, int idPedido, PeticionDevolucion p, CancellationToken ct = default)
    {
        var pedido = await MiPedidoAsync(idUsuario, idPedido, ct);
        var paquete = await bd.Paquete.Include(x => x.Devolucion)
                          .FirstOrDefaultAsync(x => x.IdPedido == idPedido && x.NumeroSeguimiento == p.NumeroSeguimiento, ct)
                      ?? throw new ExcepcionNegocio(404, "Ese paquete no es de este pedido.");
        if (paquete.Devolucion.Count > 0) throw new ExcepcionNegocio(409, "Este paquete ya tiene una devolución.");
        if (ComoDevolver(pedido, paquete, null) is null) throw new ExcepcionNegocio(409, "Solo se pueden devolver compras que ya has recibido.");
        var motivo = Validaciones.Limpio(p.Motivo) ?? throw new ExcepcionNegocio(400, "Escribe el motivo de la devolución.");
        if (motivo.Length > 255) throw new ExcepcionNegocio(400, "El motivo puede tener como mucho 255 caracteres.");
        var recoger = ServicioEnvios.HayRecogida(p.FechaRecogida, p.FranjaRecogida);
        // Lo que recibió en un punto no lleva su calle: el repartidor no sabría a dónde ir
        if (recoger && (string.IsNullOrWhiteSpace(paquete.DireccionDestino) || paquete.TipoEntrega == "punto_recogida"))
            throw new ExcepcionNegocio(409, "Este paquete lo recogiste en un punto. Para devolverlo, llévalo a un punto de recogida.");

        var devolucion = new Devolucion { IdPaquete = paquete.IdPaquete, Motivo = motivo, Estado = "pendiente", FechaSolicitud = DateTime.Now };
        bd.Devolucion.Add(devolucion);
        paquete.FechaRecogida = p.FechaRecogida;
        paquete.FranjaRecogida = p.FranjaRecogida;
        if (await DepartamentoRepartoAsync(ct) is { } logistica)
            bd.Alerta.Add(new Alerta
            {
                IdDepartamento = logistica, Tipo = "cambio_estado_paquete", IdPaquete = paquete.IdPaquete, Fecha = DateTime.Now,
                Mensaje = recoger
                    ? $"Devolución del pedido {idPedido}: hay que recoger el paquete {paquete.NumeroSeguimiento} el {p.FechaRecogida:dd/MM/yyyy}."
                    : $"Devolución del pedido {idPedido}: el cliente llevará el paquete {paquete.NumeroSeguimiento} a un punto de recogida.",
            });
        await bd.SaveChangesAsync(ct);
        return devolucion.IdDevolucion;
    }

    internal static OrigenVista? OrigenDe(Paquete p) => p.Contenido is null ? null
        : new(p.Contenido, p.NombreOrigen, $"{p.DireccionOrigen} ({p.CpOrigen})", p.FechaRecogida, p.FranjaRecogida);

    /// <summary>Por dónde lo recibió. Null si no se puede: no está entregado, no es una compra o ya tiene devolución.</summary>
    private static string? ComoDevolver(Pedido pedido, Paquete paquete, Devolucion? devolucion) =>
        pedido.Tipo != "compra" || paquete.Estado != "entregado" || devolucion is not null ? null : paquete.EntregadoEn ?? paquete.TipoEntrega;

    /// <summary>
    /// El cliente cancela un pedido que todavía no se ha preparado. Lo pagado con tarjeta se devuelve por REDSYS;
    /// si REDSYS no lo devuelve, el pedido no se cancela.
    /// </summary>
    /// <summary>
    /// Cancela un pedido propio mientras está pendiente. Un envío ya pagado o cargado a la cuenta de la empresa también,
    /// mientras ningún paquete haya salido (siguen en preparación: el repartidor aún no lo ha recogido ni cargado).
    /// Lo pagado con tarjeta se devuelve y lo que iba a la cuenta deja de cobrarse.
    /// </summary>
    public async Task CancelarAsync(int idUsuario, int idPedido, CancellationToken ct = default)
    {
        var pedido = await MiPedidoAsync(idUsuario, idPedido, ct);
        if (pedido.Estado == "cancelado") throw new ExcepcionNegocio(409, "Este pedido ya está cancelado.");
        if (pedido.Estado == "pendiente")
        {
            await CancelarPedidoAsync(pedido, idUsuario, ct);
            return;
        }
        if (pedido.Tipo != "envio" || pedido.Estado != "en_curso")
            throw new ExcepcionNegocio(409, "Este pedido ya se está preparando y no se puede cancelar desde aquí. Si ya lo tienes, puedes pedir una devolución.");

        var paquetes = await bd.Paquete.AsNoTracking().Where(x => x.IdPedido == idPedido)
            .Select(x => new { x.IdPaquete, x.NumeroSeguimiento, x.Estado, Repartidor = x.IdRutaNavigation != null && x.IdRutaNavigation.Estado == "en_curso" ? (int?)x.IdRutaNavigation.IdRepartidor : null })
            .ToListAsync(ct);
        if (paquetes.Any(x => x.Estado != "en_preparacion"))
            throw new ExcepcionNegocio(409, "El envío ya ha salido: el repartidor lo ha recogido o cargado y no se puede cancelar.");
        // Solo se devuelve sola la tarjeta; lo cobrado en un recibo del banco lo devuelve la oficina
        if (pedido.Pago.Any(x => x.Estado == "pagado" && x.Metodo != "tarjeta"))
            throw new ExcepcionNegocio(409, "Este envío ya se ha cobrado en tu recibo del banco. Para cancelarlo, escríbenos desde Facturas y solicitudes.");
        // Si su ruta ya ha salido, el repartidor tiene que saber que no pase a recogerlo
        foreach (var x in paquetes.Where(x => x.Repartidor is not null))
            bd.Alerta.Add(new Alerta
            {
                IdUsuario = x.Repartidor, Tipo = "pedido_cancelado", IdPaquete = x.IdPaquete, Fecha = DateTime.Now,
                ClaveTexto = "alerta.paquete_cancelado_recogida", Parametros = JsonSerializer.Serialize(new { numero = x.NumeroSeguimiento }),
                Mensaje = $"Envío {x.NumeroSeguimiento} cancelado: si no lo has recogido, ya no pases a por él.",
            });
        await CancelarPedidoAsync(pedido, idUsuario, ct);
    }

    /// <summary>Cancela el pedido (pendiente o en curso, lo comprueba quien llama), sus paquetes y devuelve lo cobrado con tarjeta.</summary>
    internal async Task CancelarPedidoAsync(Pedido pedido, int idUsuario, CancellationToken ct)
    {
        var idPedido = pedido.IdPedido;
        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        pedido.Estado = "cancelado";
        foreach (var pago in pedido.Pago.Where(x => x.Estado is "pendiente" or "fallido").ToList())
        {
            // Lo que no se llegó a cobrar: si nunca pasó por REDSYS se borra; si pasó, queda como fallido
            if (pago.TransaccionRedsys.Count == 0) bd.Pago.Remove(pago);
            else pago.Estado = "fallido";
        }
        var idsPaquetes = await bd.Paquete.Where(x => x.IdPedido == idPedido && x.Estado != "cancelado").Select(x => x.IdPaquete).ToListAsync(ct);
        foreach (var id in idsPaquetes)
            bd.EventoSeguimiento.Add(new EventoSeguimiento { IdPaquete = id, Fecha = DateTime.Now, Estado = "cancelado", IdUsuario = idUsuario, Origen = "manual" });
        await bd.SaveChangesAsync(ct);

        // shortcut: si REDSYS devuelve el dinero y luego falla el guardado, queda devuelto sin cancelar; revisar a mano con la caja negra
        foreach (var pago in pedido.Pago.Where(x => x.Estado == "pagado" && x.Metodo == "tarjeta" && x.ReferenciaRedsys is not null))
        {
            RespuestaRedsys r;
            try
            {
                r = await redsys.DevolverAsync(pago.ReferenciaRedsys!, pago.Importe, ct);
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException)
            {
                log.LogError(e, "REDSYS no ha respondido a la devolución del pago {Pago}", pago.IdPago);
                throw new ExcepcionNegocio(502, "No se ha podido devolver el pago con tarjeta, así que el pedido sigue activo. Inténtalo de nuevo en unos minutos.");
            }
            if (!r.Autorizada)
                throw new ExcepcionNegocio(502, "El banco no ha aceptado la devolución del pago, así que el pedido sigue activo. Escríbenos y lo revisamos.");
            bd.TransaccionRedsys.Add(new TransaccionRedsys
            {
                IdPago = pago.IdPago, Tipo = "devolucion", Importe = pago.Importe, Estado = "autorizada", Fecha = DateTime.Now,
                // ds_order es único: la devolución lleva el número del pago con una "D" (a REDSYS se le envía el del pago)
                DsOrder = pago.ReferenciaRedsys + "D",
                CodigoRespuesta = r.CodigoRespuesta, CodigoAutorizacion = r.CodigoAutorizacion, DatosRespuesta = r.Json,
            });
            pago.Estado = "reembolsado";
        }
        await bd.SaveChangesAsync(ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
    }

    /// <summary>
    /// Pagos del pedido según la forma elegida. Devuelve el que se cobra ahora con tarjeta, si lo hay.
    /// Plazos: N pagos mensuales, el primero ahora. Fraccionado: la mitad ahora y la otra mitad en efectivo al recibirlo.
    /// Fecha indicada: todo, por transferencia, en la fecha elegida. Efectivo: al recibirlo.
    /// </summary>
    private Pago? CrearPagos(Pedido pedido, string forma, int? plazos, DateOnly? fechaPago, DateOnly hoy)
    {
        Pago Nuevo(decimal importe, string metodo, int? plazo = null, DateOnly? fecha = null)
        {
            var pago = new Pago { IdPedido = pedido.IdPedido, Importe = importe, Metodo = metodo, Estado = "pendiente", Fecha = DateTime.Now,
                                  NumeroPlazo = (sbyte?)plazo, FechaPrevista = fecha };
            bd.Pago.Add(pago);
            return pago;
        }

        switch (forma)
        {
            case "tarjeta":
                return Nuevo(pedido.Total, "tarjeta");
            case "efectivo":
                Nuevo(pedido.Total, "efectivo");
                return null;
            case "fecha_indicada":
                Nuevo(pedido.Total, "transferencia", fecha: fechaPago);
                return null;
            case "fraccionado":
                var mitad = Math.Round(pedido.Total / 2, 2, MidpointRounding.AwayFromZero);
                Nuevo(pedido.Total - mitad, "efectivo", 2);
                return Nuevo(mitad, "tarjeta", 1, hoy);
            default:   // plazos
                var n = plazos!.Value;
                var cuota = Math.Round(pedido.Total / n, 2, MidpointRounding.AwayFromZero);
                Pago? primero = null;
                for (var i = 1; i <= n; i++)
                {
                    var importe = i < n ? cuota : pedido.Total - cuota * (n - 1);   // el último se ajusta con los céntimos
                    var pago = Nuevo(importe, "tarjeta", i, hoy.AddMonths(i - 1));
                    primero ??= pago;
                }
                return primero;
        }
    }

    internal async Task<FormularioRedsys> IniciarPagoAsync(Pago pago, int idPedido, CancellationToken ct)
    {
        var t = new TransaccionRedsys
        {
            IdPago = pago.IdPago, Tipo = "pago", Importe = pago.Importe, Estado = "iniciada", Fecha = DateTime.Now,
            DsOrder = "T" + Convert.ToHexString(RandomNumberGenerator.GetBytes(5)),   // provisional hasta tener el id
        };
        bd.TransaccionRedsys.Add(t);
        await bd.SaveChangesAsync(ct);
        // REDSYS pide de 4 a 12 caracteres, los 4 primeros números: fecha (AAMMDD) y el id de la transacción.
        // 11 caracteres: así la devolución cabe en la misma columna con una "D" al final
        t.DsOrder = $"{DateTime.Now:yyMMdd}{t.IdTransaccionRedsys % 100000:D5}";
        await bd.SaveChangesAsync(ct);
        var concepto = pago.NumeroPlazo is { } n && pago.Metodo == "tarjeta" ? $"Pedido {idPedido} (pago {n})" : $"Pedido {idPedido}";
        return redsys.FormularioPago(t.DsOrder, pago.Importe, concepto, $"{web.DelNavegador}/pedido/resultado");
    }

    /// <summary>
    /// El pago que se puede hacer ahora con tarjeta: el primero sin cobrar cuya fecha ya ha llegado. Los que se cobran
    /// por el banco en una fecha se pueden adelantar cuando se quiera.
    /// </summary>
    internal static Pago? PagoQueToca(IEnumerable<Pago> pagos)
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        return pagos.Where(x => x.Estado is "pendiente" or "fallido"
                && (x.Metodo == "transferencia" || (x.Metodo == "tarjeta" && (x.FechaPrevista is null || x.FechaPrevista <= hoy))))
            .OrderBy(x => x.NumeroPlazo ?? 0).ThenBy(x => x.IdPago).FirstOrDefault();
    }

    /// <param name="envioCancelable">Un envío en marcha que aún no ha salido (ver <see cref="EnviosCancelablesAsync"/>).</param>
    private static PedidoResumen Resumen(Pedido x, bool envioCancelable)
    {
        var pagos = x.Pago.ToList();
        return new PedidoResumen(x.IdPedido, x.Fecha, x.Tipo, x.Estado, x.FormaPago, x.Total, x.LineaPedido.Sum(l => l.Cantidad), EstadoPago(x),
            x.Estado == "pendiente" || envioCancelable, x.Estado != "cancelado" && PagoQueToca(pagos) is not null);
    }

    internal static string EstadoPago(Pedido x)
    {
        var pagos = x.Pago.ToList();
        return pagos.Count == 0 ? "sin_pagos"
            : pagos.All(pg => pg.Estado == "reembolsado") ? "reembolsado"
            : pagos.All(pg => pg.Estado is "pagado" or "reembolsado") ? "pagado"
            : pagos.Any(pg => pg.Estado == "fallido") && x.Estado != "cancelado" ? "fallido"
            : pagos.Any(pg => pg.Estado == "pagado") ? "pagado_en_parte"
            : "pendiente";
    }

    internal IQueryable<Pedido> Pedidos() =>
        bd.Pedido.Include(x => x.LineaPedido).ThenInclude(l => l.IdProductoNavigation)
            .Include(x => x.Pago).ThenInclude(pg => pg.TransaccionRedsys);

    private async Task<Pedido> MiPedidoAsync(int idUsuario, int idPedido, CancellationToken ct)
    {
        var c = await ClienteAsync(idUsuario, ct);

        return await Pedidos().FirstOrDefaultAsync(x => x.IdPedido == idPedido && x.IdCliente == c.IdCliente, ct)
               ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese pedido.");
    }

    internal async Task<Cliente> ClienteAsync(int idUsuario, CancellationToken ct) =>
        await bd.Cliente.FirstOrDefaultAsync(c => c.IdUsuario == idUsuario && c.Activo != false, ct)
        ?? throw new ExcepcionNegocio(403, "Solo los clientes pueden comprar en la tienda.");

    private sealed record Destino(string TipoEntrega, int? IdPunto, string Nombre, string Direccion, string CodigoPostal, string? Telefono, Direccion? Guardar);

    private async Task<Destino> DestinoAsync(Cliente cliente, PeticionPedido p, CancellationToken ct)
    {
        var nombre = Validaciones.Limpio(p.NombreDestinatario) ?? cliente.Nombre;
        var telefono = Validaciones.TelefonoLimpio(p.Telefono) ?? cliente.Telefono;
        if (nombre.Length > 150) throw new ExcepcionNegocio(400, "El nombre de quien recibe puede tener como mucho 150 caracteres.");

        if (p.Entrega == "punto_recogida")
        {
            var punto = await bd.PuntoColaborador.AsNoTracking()
                            .FirstOrDefaultAsync(x => x.IdUsuario == p.IdPunto && x.Estado == "aprobada" && x.Activo != false, ct)
                        ?? throw new ExcepcionNegocio(400, "Elige un punto de recogida.");
            return new Destino("punto_recogida", punto.IdUsuario, nombre, $"{punto.Direccion}, {punto.Ciudad}", punto.CodigoPostal, telefono, null);
        }
        if (p.Entrega != "domicilio") throw new ExcepcionNegocio(400, "Elige cómo quieres recibir el pedido.");

        if (p.IdDireccion is { } id)
        {
            var d = await bd.Direccion.AsNoTracking().FirstOrDefaultAsync(x => x.IdDireccion == id && x.IdCliente == cliente.IdCliente, ct)
                    ?? throw new ExcepcionNegocio(400, "Esa dirección no es tuya.");
            return new Destino("domicilio", null, nombre, $"{d.Direccion1}, {d.Ciudad}", d.CodigoPostal, telefono, null);
        }
        var n = p.Direccion ?? throw new ExcepcionNegocio(400, "Elige o escribe la dirección de entrega.");
        var calle = Validaciones.Limpio(n.Direccion);
        var ciudad = Validaciones.Limpio(n.Ciudad);
        if (calle is null || ciudad is null || !Validaciones.EsCodigoPostal(n.CodigoPostal))
            throw new ExcepcionNegocio(400, "Escribe la dirección, la ciudad y un código postal de 5 cifras.");
        if (calle.Length > 200 || ciudad.Length > 100) throw new ExcepcionNegocio(400, "La dirección es demasiado larga.");
        var provincia = Administracion.ServicioFichas.Texto(n.Provincia, 100, "la provincia");
        var cp = n.CodigoPostal!.Trim();
        var guardar = n.Guardar
            ? new Direccion { IdCliente = cliente.IdCliente, Direccion1 = calle, Ciudad = ciudad, CodigoPostal = cp, Provincia = provincia }
            : null;
        return new Destino("domicilio", null, nombre, $"{calle}, {ciudad}", cp, telefono, guardar);
    }

    /// <summary>
    /// AMS y 9 cifras, el siguiente al último. Los pedidos simultáneos se turnan: cada uno bloquea la fila de un ajuste hasta que
    /// termina su transacción, que tiene que ser ReadCommitted para ver el número que ha guardado el anterior. No vale una fila
    /// que lean los triggers del pedido (empresa, producto): ya la tendrían retenida los dos y se bloquearían entre sí.
    /// </summary>
    internal async Task<string> NuevoNumeroSeguimientoAsync(CancellationToken ct)
    {
        if (bd.Database.IsRelational())   // la base en memoria de algunas pruebas no admite SQL
            await bd.Database.ExecuteSqlAsync($"SELECT clave FROM configuracion WHERE clave = 'dias_entrega' FOR UPDATE", ct);
        var ultimo = await bd.Paquete.Where(x => x.NumeroSeguimiento.StartsWith("AMS")).OrderByDescending(x => x.NumeroSeguimiento)
            .Select(x => x.NumeroSeguimiento).FirstOrDefaultAsync(ct);
        var n = ultimo is not null && long.TryParse(ultimo[3..], out var v) ? v + 1 : 1;
        return $"AMS{n:D9}";
    }
}
