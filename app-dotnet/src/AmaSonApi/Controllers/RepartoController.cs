using System.Security.Claims;
using AmaSon.Shared;
using AmaSon.Shared.Dtos;
using AmaSonApi.Repositories;
using AmaSonApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSonApi.Controllers;

[ApiController]
[Authorize(Roles = Roles.Repartidor)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/reparto")]
public sealed class RepartoController(
    IRutaRepartoRepository rutas, PlanificadorRutas planificador) : ControllerBase
{
    [HttpGet("ruta-actual")]
    public async Task<ActionResult<RutaRepartoDto>> RutaActual(CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idRepartidor))
            return Unauthorized();

        var ruta = await rutas.BuscarActualAsync(idRepartidor, cancellationToken);
        return ruta is null ? NoContent() : Ok(await planificador.PlanificarAsync(ruta, cancellationToken));
    }
}
