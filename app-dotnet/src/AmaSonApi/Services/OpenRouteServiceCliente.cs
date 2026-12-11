using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using AmaSon.Shared.Dtos;

namespace AmaSonApi.Services;

// Pide rutas en coche a OpenRouteService (https://openrouteservice.org).
// La clave va en user-secrets ("OpenRouteService:ApiKey"), nunca en el código ni en la app.
public class OpenRouteServiceCliente
{
    private readonly HttpClient _http;
    private readonly string? _clave;

    // Rutas ya calculadas: la misma ruta no se vuelve a pedir (el plan gratis tiene un límite diario).
    private static readonly ConcurrentDictionary<string, RutaDto> _cache = new();

    public OpenRouteServiceCliente(HttpClient http, IConfiguration config)
    {
        _http = http;
        _http.BaseAddress = new Uri(config["OpenRouteService:Url"] ?? "https://api.openrouteservice.org/");
        _clave = config["OpenRouteService:ApiKey"];
    }

    public bool TieneClave => !string.IsNullOrWhiteSpace(_clave);

    // Calcula la ruta en coche entre dos puntos (latitud, longitud).
    public async Task<RutaDto> CalcularRutaAsync(double latOrigen, double lonOrigen, double latDestino, double lonDestino)
    {
        var claveCache = $"{latOrigen},{lonOrigen}->{latDestino},{lonDestino}";
        if (_cache.TryGetValue(claveCache, out var guardada)) return guardada;

        // OpenRouteService usa el orden [longitud, latitud]
        var peticion = new HttpRequestMessage(HttpMethod.Post, "v2/directions/driving-car/geojson")
        {
            Content = JsonContent.Create(new
            {
                coordinates = new[] { new[] { lonOrigen, latOrigen }, new[] { lonDestino, latDestino } },
                language = "es",   // Indicaciones en español
                instructions = true,
                units = "m"
            })
        };
        peticion.Headers.TryAddWithoutValidation("Authorization", _clave);

        var respuesta = await _http.SendAsync(peticion);
        if (respuesta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new InvalidOperationException("OpenRouteService rechaza la clave. Revisa 'OpenRouteService:ApiKey'.");
        if (respuesta.StatusCode == HttpStatusCode.TooManyRequests)
            throw new InvalidOperationException("Se ha gastado el cupo gratis de OpenRouteService por hoy.");
        respuesta.EnsureSuccessStatusCode();

        var datos = await respuesta.Content.ReadFromJsonAsync<OrsRespuesta>()
            ?? throw new InvalidOperationException("OpenRouteService no ha devuelto ninguna ruta.");
        var ruta = Convertir(datos);
        _cache[claveCache] = ruta;
        return ruta;
    }

    // Pasa la respuesta de OpenRouteService a nuestro formato (RutaDto).
    private static RutaDto Convertir(OrsRespuesta datos)
    {
        var tramo = datos.Features.FirstOrDefault()
            ?? throw new InvalidOperationException("OpenRouteService no ha devuelto ninguna ruta.");

        return new RutaDto
        {
            // [lon, lat] → [lat, lon]
            Puntos = tramo.Geometry.Coordinates.Select(c => new[] { c[1], c[0] }).ToList(),
            DistanciaMetros = tramo.Properties.Summary.Distance,
            DuracionSegundos = tramo.Properties.Summary.Duration,
            Pasos = tramo.Properties.Segments
                .SelectMany(s => s.Steps)
                .Select(p => new PasoDto
                {
                    Instruccion = p.Instruction,
                    Calle = p.Name is null or "-" ? "" : p.Name,
                    DistanciaMetros = p.Distance,
                    DuracionSegundos = p.Duration,
                    Tipo = (TipoPaso)p.Type,
                    PuntoInicio = p.WayPoints[0],
                    PuntoFin = p.WayPoints[1]
                })
                .ToList()
        };
    }

    // ---- Formato de la respuesta de OpenRouteService (solo lo que usamos) ----
    private record OrsRespuesta([property: JsonPropertyName("features")] List<OrsFeature> Features);
    private record OrsFeature(
        [property: JsonPropertyName("geometry")] OrsGeometria Geometry,
        [property: JsonPropertyName("properties")] OrsPropiedades Properties);
    private record OrsGeometria([property: JsonPropertyName("coordinates")] List<double[]> Coordinates);
    private record OrsPropiedades(
        [property: JsonPropertyName("summary")] OrsResumen Summary,
        [property: JsonPropertyName("segments")] List<OrsSegmento> Segments);
    private record OrsResumen(
        [property: JsonPropertyName("distance")] double Distance,
        [property: JsonPropertyName("duration")] double Duration);
    private record OrsSegmento([property: JsonPropertyName("steps")] List<OrsPaso> Steps);
    private record OrsPaso(
        [property: JsonPropertyName("distance")] double Distance,
        [property: JsonPropertyName("duration")] double Duration,
        [property: JsonPropertyName("type")] int Type,
        [property: JsonPropertyName("instruction")] string Instruction,
        [property: JsonPropertyName("name")] string? Name,
        [property: JsonPropertyName("way_points")] int[] WayPoints);
}
