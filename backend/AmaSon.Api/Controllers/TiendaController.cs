using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Tienda;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

[ApiController]
[Route("api/tienda")]
public sealed class TiendaController(ServicioTienda tienda) : ControllerBase
{
    [HttpGet("productos")]
    [AllowAnonymous]
    public Task<List<ProductoTienda>> Productos(CancellationToken ct) => tienda.ProductosAsync(ct);

    /// <summary>Importes del carrito, sin guardar nada. Es POST porque lleva las líneas en el cuerpo.</summary>
    [HttpPost("resumen")]
    [AllowAnonymous]
    [SinCajaNegra]
    public Task<ResumenPedido> Resumen(PeticionResumen peticion, CancellationToken ct) => tienda.ResumenAsync(peticion, ct);

    [HttpGet("datos-envio")]
    [Authorize]
    public Task<DatosEnvio> DatosEnvio(CancellationToken ct) => tienda.DatosEnvioAsync(User.IdUsuario()!.Value, ct);

    [HttpPost("pedidos")]
    [Authorize]
    [Accion("crear_pedido", "pedido")]
    public async Task<IActionResult> Crear(PeticionPedido peticion, CancellationToken ct)
    {
        var creado = await tienda.CrearAsync(User.IdUsuario()!.Value, peticion, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)creado.IdPedido;
        return StatusCode(201, creado);
    }
}
