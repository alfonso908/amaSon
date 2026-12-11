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
    private readonly RepartoFake _reparto;

    public RutasController(OpenRouteServiceCliente ors, RepartoFake reparto)
    {
        _ors = ors;
        _reparto = reparto;
    }

    // GET api/rutas/mia?lat=40.41&lon=-3.70
    // La ruta por calles desde donde está el repartidor (su GPS) hasta el siguiente pedido sin entregar.
    // Sin lat/lon, sale de la última posición guardada de la furgoneta.
    [HttpGet("mia")]
    public async Task<ActionResult<RutaDto>> Mia(double? lat, double? lon)
    {
        if (!_ors.TieneClave)
        {
            return Problem(statusCode: 503,
                detail: "Falta la clave de OpenRouteService en la API (README, sección 4).");
        }

        // El siguiente pedido sin entregar. Si no queda ninguno: ruta vacía con las entregas del día.
        // Origen por defecto: última posición de la furgoneta 1234LMN (ruta 1), del archivo de datos de prueba.
        var pedido = _reparto.Siguiente();
        if (pedido == null) return new RutaDto { Entregas = _reparto.Entregas() };
        var direccion = pedido.Busqueda;
        (double Lat, double Lon) aproximada = (pedido.Lat, pedido.Lon);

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
            ruta.Destino = pedido.Destino;
            ruta.DireccionDestino = pedido.Direccion;
            ruta.CodigoPedido = pedido.Codigo;
            ruta.TipoEntrega = pedido.Tipo;
            ruta.PedidosRestantes = _reparto.Restantes();
            ruta.Entregas = _reparto.Entregas();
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
