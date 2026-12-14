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
    IRutaRepartoRepository rutas, PlanificadorRutas planificador, PosicionesFurgonetas posiciones) : ControllerBase
{
    [HttpGet("ruta-actual")]
    public async Task<ActionResult<RutaRepartoDto>> RutaActual(CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idRepartidor))
            return Unauthorized();

        var ruta = await rutas.BuscarActualAsync(idRepartidor, cancellationToken);
        return ruta is null ? NoContent() : Ok(await planificador.PlanificarAsync(ruta, cancellationToken));
    }

    // PUT api/reparto/posicion   con un JSON: { "latitud", "longitud", "rumbo" }
    // El móvil del repartidor la manda cada pocos segundos para que el administrador vea la furgoneta en el mapa.
    [HttpPut("posicion")]
    public IActionResult Posicion(EnviarPosicionRequest peticion)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idRepartidor))
            return Unauthorized();

        if (!OpenRouteServiceCliente.CoordenadasValidas(peticion.Latitud, peticion.Longitud))
            return Problem(statusCode: 400, detail: "Indica una latitud y una longitud válidas.");

        var rumbo = peticion.Rumbo is double grados && double.IsFinite(grados) ? (grados % 360 + 360) % 360 : (double?)null;
        posiciones.Guardar(idRepartidor, peticion.Latitud, peticion.Longitud, rumbo);
        return NoContent();
    }
}
