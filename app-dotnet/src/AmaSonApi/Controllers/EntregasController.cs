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
public sealed class EntregasController(
    IRutaRepartoRepository rutas, IRepartoRepository reparto, CorreoPunto correo,
    UbicadorPuntos ubicador, PlanificadorRutas planificador, VigilanciaRutas vigilancia) : ControllerBase
{
    // POST api/entregas
    // Confirma la entrega del pedido actual. Cliente: QR del paquete + DNI + firma.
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

        var (entrega, error, nueva) = await reparto.ConfirmarEntregaAsync(
            idRepartidor, ruta.Id, peticion, new(lat, lon), cancellationToken);
        if (nueva && entrega is { Tipo: TipoEntrega.PuntoRecogida })
            correo.Avisar(entrega.CodigoPedido);
        return entrega is null ? Problem(statusCode: 400, detail: error) : Ok(entrega);
    }

    // GET api/entregas/punto-cercano?codigo=...&lat=...&lon=...
    // El punto de recogida más cercano a una entrega a domicilio, para cuando el cliente no está.
    [HttpGet("punto-cercano")]
    public async Task<ActionResult<PuntoCercanoDto>> PuntoCercano(
        string codigo, double lat, double lon, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idRepartidor))
            return Unauthorized();
        if (!OpenRouteServiceCliente.CoordenadasValidas(lat, lon))
            return Problem(statusCode: 400, detail: "Se necesita una ubicación válida.");

        var ruta = await rutas.BuscarActualAsync(idRepartidor, cancellationToken);
        var entrega = ruta?.Entregas.FirstOrDefault(paquete => paquete.Tipo == TipoEntrega.Cliente
            && string.Equals(paquete.Codigo, codigo.Trim(), StringComparison.OrdinalIgnoreCase));
        if (entrega is null)
            return Problem(statusCode: 404, detail: "Ese paquete no está pendiente de entregar a domicilio en tu ruta.");

        var punto = await ubicador.MasCercanoAsync(entrega, new(lat, lon), cancellationToken);
        return punto is null
            ? Problem(statusCode: 404, detail: "No hay ningún punto de recogida disponible. Avisa a logística.")
            : Ok(punto);
    }

    // POST api/entregas/ausente   con un JSON: { "codigoPedido", "idPunto", "lat", "lon" }
    // El cliente no está: el paquete cambia de destino a ese punto y se avisa al cliente y a logística.
    [HttpPost("ausente")]
    public async Task<IActionResult> Ausente(ClienteAusenteRequest peticion, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idRepartidor))
            return Unauthorized();
        if (string.IsNullOrWhiteSpace(peticion.CodigoPedido)
            || !OpenRouteServiceCliente.CoordenadasValidas(peticion.Lat, peticion.Lon))
            return Problem(statusCode: 400, detail: "Se necesita el código del paquete y una ubicación válida.");

        var ruta = await rutas.BuscarActualAsync(idRepartidor, cancellationToken);
        if (ruta is null)
            return Problem(statusCode: 404, detail: "No tienes una ruta asignada.");

        var (error, nueva) = await reparto.DesviarAPuntoAsync(idRepartidor, ruta.Id, peticion, cancellationToken);
        if (error is not null)
            return Problem(statusCode: 400, detail: error);

        if (nueva)
        {
            correo.Avisar(peticion.CodigoPedido.Trim(), enCamino: true);
            // El recorrido ha cambiado: sin esto, ir al punto saldría como un desvío en el mapa del administrador
            if (await rutas.BuscarActualAsync(idRepartidor, cancellationToken) is { } cambiada)
                vigilancia.Registrar(idRepartidor, await planificador.PlanificarAsync(cambiada, cancellationToken, permitirParcial: true));
        }
        return NoContent();
    }
}
