using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text.Json.Serialization;
using AmaSon.Shared.Dtos;

namespace AmaSonApi.Services;

// Pide a OpenRouteService (https://openrouteservice.org), que ahora está en api.heigit.org
// (la dirección antigua, api.openrouteservice.org, dejó de funcionar el 24/11/2026):
// - rutas en coche (respetan el sentido de las calles, las direcciones prohibidas y los giros no permitidos)
// - la posición exacta de una dirección ("Avenida de América 40, Madrid" → latitud y longitud)
// La clave va en user-secrets ("OpenRouteService:ApiKey"), nunca en el código ni en la app.
public class OpenRouteServiceCliente
{
    private readonly HttpClient _http;
    private readonly string? _clave;

    // Resultados ya pedidos: no se vuelven a pedir (el plan gratis tiene un límite diario).
    private static readonly ConcurrentDictionary<string, RutaDto> _rutas = new();
    private static readonly ConcurrentDictionary<string, (double Lat, double Lon)?> _direcciones = new();

    public OpenRouteServiceCliente(HttpClient http, IConfiguration config)
    {
        _http = http;
        _http.BaseAddress = new Uri(config["OpenRouteService:Url"] ?? "https://api.heigit.org/");
        _clave = config["OpenRouteService:ApiKey"];
    }

    public bool TieneClave => !string.IsNullOrWhiteSpace(_clave);

    // Calcula la ruta en coche entre dos puntos (latitud, longitud).
    public async Task<RutaDto> CalcularRutaAsync(double latOrigen, double lonOrigen, double latDestino, double lonDestino)
    {
        // Redondeado a 5 decimales (~1 metro): dos peticiones desde el mismo sitio usan la misma ruta
        var claveCache = string.Create(CultureInfo.InvariantCulture,
            $"{latOrigen:F5},{lonOrigen:F5}->{latDestino:F5},{lonDestino:F5}");
        if (_rutas.TryGetValue(claveCache, out var guardada)) return guardada;

        // OpenRouteService usa el orden [longitud, latitud]
        var peticion = new HttpRequestMessage(HttpMethod.Post, "openrouteservice/v2/directions/driving-car/geojson")
        {
            Content = JsonContent.Create(new
            {
                coordinates = new[] { new[] { lonOrigen, latOrigen }, new[] { lonDestino, latDestino } },
                language = "es",   // Indicaciones en español
                instructions = true,
                units = "m"
            })
        };
        var respuesta = await EnviarAsync(peticion);
        var datos = await respuesta.Content.ReadFromJsonAsync<OrsRespuesta>()
            ?? throw new InvalidOperationException("OpenRouteService no ha devuelto ninguna ruta.");

        var ruta = Convertir(datos);
        if (_rutas.Count > 500) _rutas.Clear(); // Que la memoria no crezca sin fin
        _rutas[claveCache] = ruta;
        return ruta;
    }

    // Busca la posición exacta de una dirección de España. Devuelve null si no la encuentra.
    public async Task<(double Lat, double Lon)?> BuscarDireccionAsync(string direccion)
    {
        if (_direcciones.TryGetValue(direccion, out var guardada)) return guardada;

        var url = "pelias/v1/search?size=1&boundary.country=ES&text=" + Uri.EscapeDataString(direccion);
        var respuesta = await EnviarAsync(new HttpRequestMessage(HttpMethod.Get, url));
        var datos = await respuesta.Content.ReadFromJsonAsync<OrsBusqueda>();

        // Solo nos vale si ha encontrado el número de la calle (no solo la calle o la ciudad)
        var encontrada = datos?.Features.FirstOrDefault();
        (double Lat, double Lon)? posicion =
            encontrada != null && encontrada.Properties.Confidence >= 0.8
                ? (encontrada.Geometry.Coordinates[1], encontrada.Geometry.Coordinates[0])
                : null;

        _direcciones[direccion] = posicion;
        return posicion;
    }

    // Envía la petición con la clave y traduce los errores típicos a mensajes claros.
    private async Task<HttpResponseMessage> EnviarAsync(HttpRequestMessage peticion)
    {
        peticion.Headers.TryAddWithoutValidation("Authorization", _clave);
        var respuesta = await _http.SendAsync(peticion);

        if (respuesta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new InvalidOperationException("OpenRouteService rechaza la clave. Revisa 'OpenRouteService:ApiKey'.");
        if (respuesta.StatusCode == HttpStatusCode.TooManyRequests)
            throw new InvalidOperationException("Se ha gastado el cupo gratis de OpenRouteService por hoy.");
        if (respuesta.StatusCode == HttpStatusCode.NotFound && peticion.Method == HttpMethod.Post)
            throw new InvalidOperationException("No hay ninguna carretera cerca de tu posición.");
        respuesta.EnsureSuccessStatusCode();
        return respuesta;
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
                    SalidaRotonda = p.ExitNumber,
                    PuntoInicio = p.WayPoints[0],
                    PuntoFin = p.WayPoints[1]
                })
                .ToList()
        };
    }

    // ---- Formato de las respuestas de OpenRouteService (solo lo que usamos) ----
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
        [property: JsonPropertyName("exit_number")] int? ExitNumber, // Solo en las rotondas
        [property: JsonPropertyName("way_points")] int[] WayPoints);

    private record OrsBusqueda([property: JsonPropertyName("features")] List<OrsLugar> Features);
    private record OrsLugar(
        [property: JsonPropertyName("geometry")] OrsPunto Geometry,
        [property: JsonPropertyName("properties")] OrsLugarPropiedades Properties);
    private record OrsPunto([property: JsonPropertyName("coordinates")] double[] Coordinates);
    private record OrsLugarPropiedades([property: JsonPropertyName("confidence")] double Confidence);
}
