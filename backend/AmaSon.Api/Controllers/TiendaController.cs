using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Infraestructura.Pagos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

public sealed record PeticionLineaCarrito(int Cantidad, bool Seleccionado = true);
public sealed record PeticionRespuestaRedsys(string? Ds_SignatureVersion, string? Ds_MerchantParameters, string? Ds_Signature);

/// <summary>
/// Tienda: el catálogo y el cálculo del carrito sin sesión son públicos; el carrito guardado, los pedidos y los pagos
/// son del cliente que ha iniciado sesión (el servicio busca su cliente con su id, nunca con lo que mande la web).
/// </summary>
[ApiController]
[Route("api/tienda")]
public sealed class TiendaController(ServicioCatalogo catalogo, ServicioCarrito carrito, ServicioPedidos pedidos, ServicioEnvios envios) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet("categorias")]
    [AllowAnonymous]
    public Task<List<CategoriaTienda>> Categorias([FromQuery] int? proveedor, CancellationToken ct) => catalogo.CategoriasAsync(proveedor, ct);

    [HttpGet("productos")]
    [AllowAnonymous]
    public Task<PaginaProductos> Productos([FromQuery] FiltroProductos filtro, CancellationToken ct) => catalogo.BuscarAsync(filtro, ct);

    [HttpGet("productos/{id:int}")]
    [AllowAnonymous]
    public Task<FichaProducto> Producto(int id, CancellationToken ct) => catalogo.FichaAsync(id, User.IdUsuario(), ct);

    [HttpPut("productos/{id:int}/resena")]
    [Authorize]
    [Accion("valorar_producto", "resena")]
    public async Task<IActionResult> Valorar(int id, PeticionResena p, CancellationToken ct)
    {
        await catalogo.ValorarAsync(Yo, id, p, ct);
        return NoContent();
    }

    /// <summary>Carrito sin sesión: la web manda lo que tiene guardado y la API pone precios, stock e importes.</summary>
    [HttpPost("carrito/calcular")]
    [AllowAnonymous]
    [SinCajaNegra]
    public Task<CarritoVista> Calcular(PeticionCarrito p, CancellationToken ct) => carrito.CalcularAsync(p, ct);

    [HttpGet("carrito")]
    [Authorize]
    public Task<CarritoVista> Carrito([FromQuery] string? entrega, CancellationToken ct) => carrito.VerAsync(Yo, entrega, ct);

    [HttpPut("carrito/{idProducto:int}")]
    [Authorize]
    [Accion("cambiar_carrito", "carrito")]
    public Task<CarritoVista> CambiarLinea(int idProducto, PeticionLineaCarrito p, [FromQuery] string? entrega, CancellationToken ct) =>
        carrito.CambiarAsync(Yo, new LineaPedida(idProducto, p.Cantidad, p.Seleccionado), entrega, ct);

    [HttpDelete("carrito/{idProducto:int}")]
    [Authorize]
    [Accion("cambiar_carrito", "carrito")]
    public Task<CarritoVista> QuitarLinea(int idProducto, [FromQuery] string? entrega, CancellationToken ct) =>
        carrito.CambiarAsync(Yo, new LineaPedida(idProducto, 0), entrega, ct);

    [HttpPost("carrito/fusionar")]
    [Authorize]
    [Accion("fusionar_carrito", "carrito")]
    public Task<CarritoVista> Fusionar(PeticionCarrito p, CancellationToken ct) => carrito.FusionarAsync(Yo, p, ct);

    [HttpGet("compra")]
    [Authorize]
    public Task<OpcionesCompra> Opciones(CancellationToken ct) => pedidos.OpcionesAsync(Yo, ct);

    [HttpPost("pedidos")]
    [Authorize]
    [Accion("hacer_pedido", "pedido")]
    public async Task<PedidoCreado> Pedir(PeticionPedido p, CancellationToken ct)
    {
        var creado = await pedidos.CrearAsync(Yo, p, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)creado.IdPedido;
        return creado;
    }

    /// <summary>Tarifas, recogida y direcciones para contratar un envío.</summary>
    [HttpGet("envios/opciones")]
    [Authorize]
    public Task<OpcionesEnvio> OpcionesEnvio(CancellationToken ct) => envios.OpcionesAsync(Yo, ct);

    [HttpPost("envios")]
    [Authorize]
    [Accion("contratar_envio", "pedido")]
    public async Task<PedidoCreado> Enviar(PeticionEnvio p, CancellationToken ct)
    {
        var creado = await envios.CrearAsync(Yo, p, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)creado.IdPedido;
        return creado;
    }

    [HttpGet("pedidos")]
    [Authorize]
    public Task<List<PedidoResumen>> MisPedidos(CancellationToken ct) => pedidos.MisPedidosAsync(Yo, ct);

    [HttpGet("pedidos/{id:int}")]
    [Authorize]
    public Task<PedidoDetalle> Pedido(int id, CancellationToken ct) => pedidos.DetalleAsync(Yo, id, ct);

    [HttpPost("pedidos/{id:int}/pagar")]
    [Authorize]
    [Accion("pagar_pedido", "pedido")]
    public Task<FormularioRedsys> Pagar(int id, CancellationToken ct) => pedidos.PagarAsync(Yo, id, ct);

    [HttpPost("pedidos/{id:int}/cancelar")]
    [Authorize]
    [Accion("cancelar_pedido", "pedido")]
    public async Task<IActionResult> Cancelar(int id, CancellationToken ct)
    {
        await pedidos.CancelarAsync(Yo, id, ct);
        return NoContent();
    }

    [HttpPost("pedidos/{id:int}/devolucion")]
    [Authorize]
    [Accion("solicitar_devolucion", "devolucion")]
    public async Task<IActionResult> Devolver(int id, PeticionDevolucion p, CancellationToken ct)
    {
        var idDevolucion = await pedidos.SolicitarDevolucionAsync(Yo, id, p, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)idDevolucion;
        return StatusCode(201, new { id = idDevolucion });
    }

    /// <summary>La etiqueta en PDF, con su QR, para pegarla en el paquete que se devuelve.</summary>
    [HttpGet("pedidos/{id:int}/devolucion/{numero}/etiqueta")]
    [Authorize]
    [Accion("descargar_etiqueta_devolucion", "devolucion")]
    public async Task<IActionResult> EtiquetaDevolucion(int id, string numero, [FromServices] Aplicacion.Logistica.ServicioDevoluciones devoluciones, CancellationToken ct)
    {
        var (pdf, nombre) = await devoluciones.EtiquetaAsync(Yo, id, numero, ct);
        return File(pdf, "application/pdf", nombre);
    }

    /// <summary>
    /// Vuelta del navegador desde REDSYS. Sin sesión obligatoria (puede caducar mientras se paga): lo que vale es la firma.
    /// </summary>
    [HttpPost("redsys/respuesta")]
    [AllowAnonymous]
    [Accion("respuesta_pago", "transaccion_redsys")]
    public Task<ResultadoPago> Respuesta(PeticionRespuestaRedsys p, CancellationToken ct) =>
        pedidos.RegistrarRespuestaAsync(p.Ds_SignatureVersion, p.Ds_MerchantParameters, p.Ds_Signature, ct);

    /// <summary>Aviso de REDSYS servidor a servidor (formulario). Hace lo mismo que la vuelta del navegador.</summary>
    [HttpPost("redsys/notificacion")]
    [AllowAnonymous]
    [Consumes("application/x-www-form-urlencoded")]
    [Accion("notificacion_pago", "transaccion_redsys")]
    public async Task<IActionResult> Notificacion([FromForm] PeticionRespuestaRedsys p, CancellationToken ct)
    {
        await pedidos.RegistrarRespuestaAsync(p.Ds_SignatureVersion, p.Ds_MerchantParameters, p.Ds_Signature, ct);
        return Ok();
    }
}

/// <summary>Los avisos de la propia cuenta (clientes y empresas): sus envíos, sus productos y su solicitud para vender.</summary>
[ApiController]
[Route("api/avisos")]
[Authorize]
public sealed class AvisosController(ServicioAvisos avisos) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet]
    public Task<Aplicacion.Administracion.PaginaDe<Aplicacion.Administracion.AlertaVista>> Listar([FromQuery] bool sinLeer, [FromQuery] int pagina, CancellationToken ct) =>
        avisos.ListarAsync(Yo, sinLeer, pagina, ct);

    /// <summary>Cuántos quedan por leer, para el número del menú.</summary>
    [HttpGet("sin-leer")]
    public async Task<object> SinLeer(CancellationToken ct) => new { total = await avisos.SinLeerAsync(Yo, ct) };

    [HttpPut("{id:int}/leida")]
    public async Task<IActionResult> Leida(int id, PeticionLeida p, CancellationToken ct)
    {
        await avisos.MarcarLeidaAsync(Yo, id, p.Leida, ct);
        return NoContent();
    }

    [HttpPut("leidas")]
    public async Task<IActionResult> TodasLeidas(CancellationToken ct)
    {
        await avisos.MarcarTodasLeidasAsync(Yo, ct);
        return NoContent();
    }
}
