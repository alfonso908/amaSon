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

    [HttpPost("rutas/{idRuta:int}/jornada")]
    public async Task<IActionResult> ActualizarJornada(
        int idRuta, ActualizarJornadaRequest peticion, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idRepartidor))
            return Unauthorized();
        if (!Enum.IsDefined(peticion.Accion)
            || (peticion.Accion is AccionJornada.Reintentar or AccionJornada.LlevarABase
                && (peticion.Motivo is not { } motivo || !Enum.IsDefined(motivo)
                    || peticion.IdPaquete is null))
            || (peticion.Accion == AccionJornada.ConfirmarEnBase && peticion.IdPaquete is null))
            return Problem(statusCode: 400, detail: "La acción de reparto está incompleta.");

        var error = await rutas.ActualizarJornadaAsync(idRepartidor, idRuta, peticion, cancellationToken);
        return error is null ? NoContent() : Problem(statusCode: 409, detail: error);
    }
}
