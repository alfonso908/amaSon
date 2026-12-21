using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AmaSon.Infraestructura.Geo;

/// <summary>
/// El recorrido de una ruta por las calles, con OpenRouteService (lo mismo que usa la app del repartidor).
/// </summary>
public class TrazadoCalles(HttpClient http, IConfiguration config, ILogger<TrazadoCalles> log)
{
    /// <summary>Puntos que OpenRouteService admite en una petición; las rutas más largas van por tramos.</summary>
    public const int MaximoPuntos = 50;

    // shortcut: en memoria y sin límite, una entrada por ruta distinta; si hubiera miles de rutas al día, usar IMemoryCache con caducidad
    private static readonly ConcurrentDictionary<(Uri? Servidor, string Paradas), (DateTime Hasta, double[][]? Puntos)> Hechos = new();

    /// <summary>Para las pantallas que admiten un recorrido aproximado entre paradas.</summary>
    public virtual async Task<double[][]> PorCallesAsync(double[][] paradas, CancellationToken ct = default)
        => await TrazarAsync(paradas, ct) ?? paradas;

    /// <param name="paradas">[lat, lng] del almacén, cada parada y la vuelta.</param>
    /// <returns>[lat, lng] siguiendo las calles, o null si no hay trazado.</returns>
    public async Task<double[][]?> TrazarAsync(double[][] paradas, CancellationToken ct = default)
    {
        var clave = config["OpenRouteService:ApiKey"]?.Trim();
        if (string.IsNullOrEmpty(clave) || paradas.Length < 2) return null;
        var id = (http.BaseAddress, JsonSerializer.Serialize(paradas));
        if (Hechos.TryGetValue(id, out var hecho) && hecho.Hasta > DateTime.UtcNow) return hecho.Puntos;

        try
        {
            var trazado = new List<double[]>();
            var recurso = http.BaseAddress?.Host == "api.heigit.org"
                ? "openrouteservice/v2/directions/driving-car/geojson"
                : "v2/directions/driving-car/geojson";
            // Tramos que comparten su último punto con el primero del siguiente
            for (var desde = 0; desde < paradas.Length - 1; desde += MaximoPuntos - 1)
            {
                var tramo = paradas[desde..Math.Min(paradas.Length, desde + MaximoPuntos)];
                using var peticion = new HttpRequestMessage(HttpMethod.Post, recurso)
                {
                    Content = JsonContent.Create(new { coordinates = tramo.Select(p => new[] { p[1], p[0] }), instructions = false }),
                };
                peticion.Headers.TryAddWithoutValidation("Authorization", clave);
                using var r = await http.SendAsync(peticion, ct);
                r.EnsureSuccessStatusCode();
                var geo = await r.Content.ReadFromJsonAsync<RespuestaOrs>(ct);
                var puntos = geo?.Features?.FirstOrDefault()?.Geometry?.Coordinates;
                if (puntos is not { Count: >= 2 } || puntos.Any(p => p is not { Length: >= 2 }
                    || !(p[0] is >= -180 and <= 180 && p[1] is >= -90 and <= 90)))
                    throw new InvalidDataException("OpenRouteService no ha devuelto un recorrido válido.");
                trazado.AddRange(puntos.Skip(trazado.Count == 0 ? 0 : 1).Select(p => new[] { Math.Round(p[1], 6), Math.Round(p[0], 6) }));
            }
            var resultado = trazado.ToArray();
            Hechos[id] = (DateTime.UtcNow.AddHours(12), resultado);
            return resultado;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidDataException
            || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            // No se vuelve a intentar enseguida: el mapa se refresca a menudo y gastaría el cupo
            log.LogWarning("No se ha podido trazar la ruta por las calles: {Error}", ex.Message);
            Hechos[id] = (DateTime.UtcNow.AddMinutes(5), null);
            return null;
        }
    }

    private sealed record RespuestaOrs(List<FeatureOrs> Features);
    private sealed record FeatureOrs(GeometriaOrs Geometry);
    private sealed record GeometriaOrs(List<double[]> Coordinates);
}
