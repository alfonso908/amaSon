using AmaSon.Shared;
using AmaSon.Shared.Dtos;
using AmaSonApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSonApi.Controllers;

// Pedidos de los clientes y sus productos: solo para el administrador.
[ApiController]
[Route("api/admin/pedidos")]
[Authorize(Roles = Roles.Administrador)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminPedidosController(IPedidoRepository pedidos) : ControllerBase
{
    // GET api/admin/pedidos
    [HttpGet]
    public Task<IReadOnlyList<PedidoResumenDto>> Listar(CancellationToken cancellationToken) =>
        pedidos.ListarAsync(cancellationToken);

    // GET api/admin/pedidos/2   → el pedido con sus productos, el cliente y los paquetes
    [HttpGet("{id:int}")]
    public async Task<ActionResult<PedidoDetalleDto>> Detalle(int id, CancellationToken cancellationToken)
    {
        var pedido = await pedidos.BuscarAsync(id, cancellationToken);
        return pedido is null ? Problem(statusCode: 404, detail: "No existe ese pedido.") : Ok(pedido);
    }
}
