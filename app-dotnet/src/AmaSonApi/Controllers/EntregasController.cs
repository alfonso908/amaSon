using System.Security.Claims;
using AmaSon.Shared;
using AmaSon.Shared.Dtos;
using AmaSonApi.Repositories;
using AmaSonApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSonApi.Controllers;

[ApiController]
[Route("api/entregas")]
[Authorize(Roles = Roles.Repartidor)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EntregasController(IRutaRepartoRepository rutas, RepartoFake reparto) : ControllerBase
{
    // POST api/entregas
    // Confirma la entrega del pedido actual. Cliente: QR del paquete + DNI.
    // Punto de recogida: QR del paquete + QR del punto.
    [HttpPost]
    public async Task<ActionResult<EntregaHechaDto>> Confirmar(
        ConfirmarEntregaRequest peticion, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idRepartidor))
            return Unauthorized();

        if (string.IsNullOrWhiteSpace(peticion.CodigoPedido) || peticion.Lat is not double lat
            || peticion.Lon is not double lon || !OpenRouteServiceCliente.CoordenadasValidas(lat, lon))
            return Problem(statusCode: 400, detail: "Se necesita el código del paquete y una ubicación válida.");

        var ruta = await rutas.BuscarActualAsync(idRepartidor, cancellationToken);
        if (ruta is null)
            return Problem(statusCode: 404, detail: "No tienes una ruta asignada.");
        if (!ruta.PermiteConfirmar)
            return Problem(statusCode: 501, detail: "La confirmación está disponible en las rutas de demostración.");

        var (entrega, error) = reparto.Confirmar(idRepartidor, ruta, peticion, new(lat, lon));
        return entrega is null ? Problem(statusCode: 400, detail: error) : Ok(entrega);
    }
}
