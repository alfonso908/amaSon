using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AmaSon.Infraestructura.Geo;

public sealed record Coordenadas(decimal Latitud, decimal Longitud);

/// <summary>
/// Convierte una dirección en coordenadas con OpenRouteService, igual que la app del repartidor (la misma clave y las mismas
/// condiciones), para que las dos pongan cada parada en el mismo sitio. Si no hay clave, falla o no la encuentra, con Nominatim.
/// Si falla, devuelve null: nunca bloquea la operación que lo pide.
/// shortcut: el servicio público admite 1 petición por segundo; si el volumen crece, usar un Nominatim propio.
/// </summary>
public class GeocodificadorNominatim(HttpClient http, IConfiguration config, ILogger<GeocodificadorNominatim> log)
{
    private static readonly SemaphoreSlim Turno = new(1, 1);
    private static DateTime ultima = DateTime.MinValue;

    /// <param name="ciudad">Vacía si no se sabe (los paquetes solo guardan el código postal).</param>
    public virtual async Task<Coordenadas?> BuscarAsync(string direccion, string codigoPostal, string ciudad, CancellationToken ct = default)
    {
        if (await PorOpenRouteServiceAsync(direccion, codigoPostal, ct) is { } encontrada) return encontrada;
        await Turno.WaitAsync(ct);
        try
        {
            // Nominatim admite una petición por segundo
            var espera = ultima.AddSeconds(1.1) - DateTime.UtcNow;
            if (espera > TimeSpan.Zero) await Task.Delay(espera, ct);
            ultima = DateTime.UtcNow;
            var url = "search?format=jsonv2&limit=1&countrycodes=es"
                      + $"&street={Uri.EscapeDataString(direccion)}"
                      + $"&postalcode={Uri.EscapeDataString(codigoPostal)}"
                      + (string.IsNullOrWhiteSpace(ciudad) ? "" : $"&city={Uri.EscapeDataString(ciudad)}");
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
        finally
        {
            Turno.Release();
        }
    }

    private async Task<Coordenadas?> PorOpenRouteServiceAsync(string direccion, string codigoPostal, CancellationToken ct)
    {
        var clave = config["OpenRouteService:ApiKey"]?.Trim();
        if (string.IsNullOrEmpty(clave)) return null;
        try
        {
            var servidor = (config["OpenRouteService:Url"] ?? "https://api.heigit.org/").TrimEnd('/');
            using var peticion = new HttpRequestMessage(HttpMethod.Get, $"{servidor}/pelias/v1/search?text={Uri.EscapeDataString($"{CalleYPortal(direccion)}, {codigoPostal}")}"
                + "&boundary.country=ESP&layers=address,street&size=5");
            peticion.Headers.TryAddWithoutValidation("Authorization", clave);
            using var r = await http.SendAsync(peticion, ct);
            r.EnsureSuccessStatusCode();
            var lugar = (await r.Content.ReadFromJsonAsync<RespuestaOrs>(ct))?.Features
                .Where(l => l.Properties.PostalCode == codigoPostal && l.Properties.Confidence >= 0.8 && l.Geometry.Coordinates.Length >= 2
                            && (l.Properties.Layer == "street" || l.Properties is { Layer: "address", MatchType: "exact" or "interpolated" }))
                .OrderByDescending(l => l.Properties.Layer == "address").ThenByDescending(l => l.Properties.MatchType == "exact")
                .FirstOrDefault()?.Geometry.Coordinates;
            return lugar is null ? null : new Coordenadas(Math.Round((decimal)lugar[1], 6), Math.Round((decimal)lugar[0], 6));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            log.LogWarning("OpenRouteService no ha podido buscar una dirección: {Error}", ex.Message);
            return null;
        }
    }

    /// <summary>La calle y el portal, sin el piso ni la ciudad: «Prado, 12, 3º A» y «Prado 12, Madrid» son «Prado 12». Como en la app.</summary>
    public static string CalleYPortal(string direccion)
    {
        var partes = direccion.Split(',', 3, StringSplitOptions.TrimEntries);
        return partes.Length >= 2 && !Regex.IsMatch(partes[0], @"\d+\s*[a-zA-Z]?$") && Regex.IsMatch(partes[1], @"^\d{1,5}(?:\s*[a-zA-Z]| bis)?$")
            ? $"{partes[0]} {partes[1]}" : partes[0];
    }

    private sealed record RespuestaOrs(List<LugarOrs> Features);
    private sealed record LugarOrs(PuntoOrs Geometry, DatosOrs Properties);
    private sealed record PuntoOrs(double[] Coordinates);
    private sealed record DatosOrs(string? PostalCode, double Confidence, string? Layer, [property: JsonPropertyName("match_type")] string? MatchType);

    private sealed record ResultadoNominatim(
        [property: JsonPropertyName("lat")] string Lat,
        [property: JsonPropertyName("lon")] string Lon);
}
