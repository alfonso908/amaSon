using System.Security.Claims;
using AmaSon.Shared;
using AmaSon.Shared.Dtos;
using AmaSonApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSonApi.Controllers;

// Para los puntos de recogida: cada uno solo ve SU punto (el id sale del token, no de la URL).
[ApiController]
[Route("api/punto")]
[Authorize(Roles = Roles.PuntoRecogida)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PuntoRecogidaController(IPuntoRecogidaRepository puntos) : ControllerBase
{
    // GET api/punto
    // Datos del punto, su código QR y los paquetes que le llegan o que ya tiene guardados.
    [HttpGet]
    public async Task<ActionResult<PuntoRecogidaDto>> MiPunto(CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idUsuario))
            return Unauthorized();

        var punto = await puntos.BuscarAsync(idUsuario, cancellationToken);
        return punto is null
            ? Problem(statusCode: 404, detail: "Tu cuenta no tiene un punto de recogida asociado.")
            : Ok(punto);
    }
}
