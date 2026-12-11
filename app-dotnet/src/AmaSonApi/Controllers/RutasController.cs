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

    // GET api/rutas/mia?lat=40.41&lon=-3.70
    // La ruta por calles desde donde está el repartidor (su GPS) hasta la siguiente entrega.
    // Sin lat/lon, sale de la última posición guardada de la furgoneta.
    [HttpGet("mia")]
    public async Task<ActionResult<RutaDto>> Mia(double? lat, double? lon)
    {
        if (!_ors.TieneClave)
        {
            return Problem(statusCode: 503,
                detail: "Falta la clave de OpenRouteService en la API (README, sección 4).");
        }

        // ---- DATOS DE EJEMPLO (del archivo de datos de prueba de la BD) ----
        // Cuando tengamos la BD, saldrán de las tablas ruta, paquete y posicion_vehiculo.
        // Origen por defecto: última posición de la furgoneta 1234LMN (ruta 1).
        // Destino: paquete AMS-PKG-000003 de Lucía Romero Vega.
        const string direccion = "Avenida de América 40, 28028 Madrid";
        (double Lat, double Lon) aproximada = (40.438700, -3.675300);

        try
        {
            // Posición exacta del portal a partir de la dirección; si no la encuentra, la aproximada
            (double Lat, double Lon)? exacta = null;
            try
            {
                exacta = await _ors.BuscarDireccionAsync(direccion);
            }
            catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException)
            {
                // Si falla la búsqueda, la ruta se calcula igual, hasta la posición aproximada
            }
            var destino = exacta ?? aproximada;

            var ruta = await _ors.CalcularRutaAsync(lat ?? 40.411800, lon ?? -3.709600, destino.Lat, destino.Lon);
            ruta.Destino = "Lucía Romero Vega";
            ruta.DireccionDestino = "Avenida de América 40, 1ºA";
            ruta.DestinoExacto = exacta != null;
            ruta.PuntoDestino = [destino.Lat, destino.Lon];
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
