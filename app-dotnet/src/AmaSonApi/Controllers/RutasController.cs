using AmaSon.Shared.Dtos;
using AmaSonApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSonApi.Controllers;

[ApiController]
[Route("api/rutas")]
[Authorize] // Solo con un token de login válido
public class RutasController : ControllerBase
{
    private readonly OpenRouteServiceCliente _ors;

    public RutasController(OpenRouteServiceCliente ors)
    {
        _ors = ors;
    }

    // GET api/rutas/mia → la ruta por calles hasta la siguiente entrega del repartidor.
    [HttpGet("mia")]
    public async Task<ActionResult<RutaDto>> Mia()
    {
        if (!_ors.TieneClave)
        {
            return Problem(statusCode: 503,
                detail: "Falta la clave de OpenRouteService en la API (README, sección 4).");
        }

        // ---- DATOS DE EJEMPLO (del archivo de datos de prueba de la BD) ----
        // Cuando tengamos la BD, saldrán de las tablas ruta, paquete y posicion_vehiculo.
        // Origen: última posición de la furgoneta 1234LMN (ruta 1).
        // Destino: paquete AMS-PKG-000003, Avenida de América 40 (posición aproximada).
        try
        {
            var ruta = await _ors.CalcularRutaAsync(40.411800, -3.709600, 40.438700, -3.675300);
            ruta.Destino = "Lucía Romero Vega";
            ruta.DireccionDestino = "Avenida de América 40, 1ºA";
            return ruta;
        }
        catch (InvalidOperationException ex)
        {
            return Problem(statusCode: 502, detail: ex.Message);
        }
        catch (HttpRequestException)
        {
            return Problem(statusCode: 502, detail: "No se puede conectar con OpenRouteService.");
        }
    }
}
