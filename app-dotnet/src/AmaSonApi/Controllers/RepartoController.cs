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
    IRutaRepartoRepository rutas, PlanificadorRutas planificador, PosicionesFurgonetas posiciones,
    VigilanciaRutas vigilancia) : ControllerBase
{
    [HttpGet("devoluciones")]
    public async Task<IActionResult> Devoluciones(CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return Unauthorized();

        var ruta = await rutas.BuscarActualAsync(id, cancellationToken);
        return Ok(ruta?.Devoluciones ?? []);
    }

    [HttpGet("historial")]
    public async Task<ActionResult<IReadOnlyList<ResumenRutaDto>>> Historial(CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idRepartidor))
            return Unauthorized();

        return Ok(await rutas.HistorialAsync(idRepartidor, cancellationToken));
    }

    [HttpGet("ruta-actual")]
    public async Task<ActionResult<RutaRepartoDto>> RutaActual(CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idRepartidor))
            return Unauthorized();

        var ruta = await rutas.BuscarActualAsync(idRepartidor, cancellationToken);
        if (ruta is null)
            return NoContent();

        var planificada = await planificador.PlanificarAsync(ruta, cancellationToken);
        vigilancia.Registrar(idRepartidor, planificada);   // Para saber si luego se sale de ella
        return Ok(planificada);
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
        vigilancia.Comprobar(idRepartidor, peticion.Latitud, peticion.Longitud);
        return NoContent();
    }
}
