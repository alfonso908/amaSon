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
    IRutaRepartoRepository rutas, IRepartoRepository reparto, PlanificadorRutas planificador,
    VigilanciaRutas vigilancia) : ControllerBase
{
    [HttpGet("devoluciones")]
    public async Task<IActionResult> Devoluciones(CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            return Unauthorized();

        // La app pregunta cada poco: así le llegan (y avisa de) las devoluciones nuevas que tiene que recoger
        await reparto.AsignarDevolucionesAsync(id, cancellationToken);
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

        await reparto.AsignarDevolucionesAsync(idRepartidor, cancellationToken);
        var ruta = await rutas.BuscarActualAsync(idRepartidor, cancellationToken);
        if (ruta is null)
            return NoContent();

        var planificada = await planificador.PlanificarAsync(ruta, cancellationToken);
        vigilancia.Registrar(idRepartidor, planificada);   // Para saber si luego se sale de ella
        return Ok(planificada);
    }

    // POST api/reparto/rutas/7/comenzar
    // La ruta pasa a "en curso" y sus paquetes cargados, a "en reparto".
    [HttpPost("rutas/{id:int}/comenzar")]
    public async Task<IActionResult> Comenzar(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idRepartidor))
            return Unauthorized();

        return await reparto.ComenzarRutaAsync(idRepartidor, id, cancellationToken) is { } error
            ? Problem(statusCode: 409, detail: error)
            : NoContent();
    }

    [HttpPost("rutas/{id:int}/finalizar")]
    public async Task<IActionResult> Finalizar(int id, FinalizarRutaRequest peticion, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idRepartidor))
            return Unauthorized();
        if (!OpenRouteServiceCliente.CoordenadasValidas(peticion.Latitud, peticion.Longitud))
            return Problem(statusCode: 400, detail: "Indica una ubicación GPS válida.");

        var destino = await planificador.UbicacionSalidaAsync(rutas, id, cancellationToken);
        var enDestino = LlegadaRuta.EnDestino(new(peticion.Latitud, peticion.Longitud), destino.Posicion);
        return await reparto.FinalizarRutaAsync(idRepartidor, id, enDestino, cancellationToken) is { } error
            ? Problem(statusCode: 409, detail: error) : NoContent();
    }

    // POST api/reparto/escanear   con un JSON: { "codigo" }
    // El QR de la etiqueta (o su número): carga el paquete, recoge la devolución o dice que toca entregarlo.
    [HttpPost("escanear")]
    public async Task<ActionResult<EscaneoDto>> Escanear(EscanearRequest peticion, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idRepartidor))
            return Unauthorized();
        if (!CodigoPaquete.EsValido(peticion.Codigo))
            return Problem(statusCode: 400, detail: "Escanea el código QR o escribe el número de seguimiento.");

        var (escaneo, error) = await reparto.EscanearAsync(idRepartidor, peticion.Codigo!, cancellationToken);
        return escaneo is null ? Problem(statusCode: 409, detail: error) : Ok(escaneo);
    }

    // PUT api/reparto/posicion   con un JSON: { "latitud", "longitud", "simulada" }
    // El móvil del repartidor la manda cada pocos segundos para que el administrador vea la furgoneta en el mapa.
    [HttpPut("posicion")]
    public async Task<IActionResult> Posicion(EnviarPosicionRequest peticion, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idRepartidor))
            return Unauthorized();

        if (!OpenRouteServiceCliente.CoordenadasValidas(peticion.Latitud, peticion.Longitud))
            return Problem(statusCode: 400, detail: "Indica una latitud y una longitud válidas.");

        await reparto.GuardarPosicionAsync(
            idRepartidor, peticion.Latitud, peticion.Longitud, peticion.Simulada, cancellationToken);
        vigilancia.Comprobar(idRepartidor, peticion.Latitud, peticion.Longitud, DateTimeOffset.UtcNow);
        return NoContent();
    }
}
