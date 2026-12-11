using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace AmaSon.Infraestructura.Geo;

public sealed record Coordenadas(decimal Latitud, decimal Longitud);

/// <summary>
/// Convierte una dirección en coordenadas con Nominatim (OpenStreetMap).
/// Si falla, devuelve null: nunca bloquea la operación que lo pide.
/// shortcut: el servicio público admite 1 petición por segundo; si el volumen crece, usar un Nominatim propio.
/// </summary>
public sealed class GeocodificadorNominatim(HttpClient http, ILogger<GeocodificadorNominatim> log)
{
    public async Task<Coordenadas?> BuscarAsync(string direccion, string codigoPostal, string ciudad, CancellationToken ct = default)
    {
        try
        {
            var url = "search?format=jsonv2&limit=1&countrycodes=es"
                      + $"&street={Uri.EscapeDataString(direccion)}"
                      + $"&postalcode={Uri.EscapeDataString(codigoPostal)}"
                      + $"&city={Uri.EscapeDataString(ciudad)}";
            var resultados = await http.GetFromJsonAsync<List<ResultadoNominatim>>(url, ct);
            var r = resultados?.FirstOrDefault();
            return r is null ? null : new Coordenadas(
                Math.Round(decimal.Parse(r.Lat, CultureInfo.InvariantCulture), 6),
                Math.Round(decimal.Parse(r.Lon, CultureInfo.InvariantCulture), 6));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or FormatException or System.Text.Json.JsonException)
        {
            log.LogWarning(ex, "No se ha podido geocodificar una dirección");
            return null;
        }
    }

    private sealed record ResultadoNominatim(
        [property: JsonPropertyName("lat")] string Lat,
        [property: JsonPropertyName("lon")] string Lon);
}
