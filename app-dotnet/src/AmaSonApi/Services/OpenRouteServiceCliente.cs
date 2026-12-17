using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using AmaSon.Shared.Dtos;
using Microsoft.Extensions.Caching.Memory;

namespace AmaSonApi.Services;

public sealed class OpenRouteServiceCliente(HttpClient http, IConfiguration config, IMemoryCache cache)
{
    private readonly string? _clave = (config["OpenRouteService:ApiKey"] ?? config["Rutas:ApiKey"])?.Trim();

    public bool TieneClave => !string.IsNullOrWhiteSpace(_clave);
    // Los simuladores con una URL propia pueden seguir usando las rutas de la API anterior.
    private bool UsaHeiGit => http.BaseAddress?.Host == "api.heigit.org";

    // «Prado, 12, 3º A» y «Prado 12, 3º A» conservan el portal y omiten el piso.
    public static string CalleYPortal(string direccion)
    {
        var partes = direccion.Split(',', 3, StringSplitOptions.TrimEntries);
        if (partes.Length < 2 || System.Text.RegularExpressions.Regex.IsMatch(partes[0], @"\d+\s*[a-zA-Z]?$"))
            return partes[0];
        return System.Text.RegularExpressions.Regex.IsMatch(partes[1], @"^\d{1,5}(?:\s*[a-zA-Z]| bis)?$")
            ? $"{partes[0]} {partes[1]}" : partes[0];
    }

    public async Task<DestinoGeocodificado?> BuscarEntregaAsync(EntregaDto entrega, CancellationToken token)
    {
        // El piso o la puerta no cambian la parada. Solo se envían la calle y el código postal.
        var calle = CalleYPortal(entrega.Direccion);
        if (calle.Length == 0) return null;
        var claveCache = ("geocodigo", calle, entrega.CodigoPostal);
        if (cache.TryGetValue<DestinoGeocodificado>(claveCache, out var guardado))
            return guardado;

        var texto = Uri.EscapeDataString($"{calle}, {entrega.CodigoPostal}");
        var geocodificador = UsaHeiGit ? "pelias/v1/search" : "geocode/search";
        var opciones = await EnviarAsync<OrsBusqueda>(HttpMethod.Get,
            $"{geocodificador}?text={texto}&boundary.country=ESP&layers=address,street&size=5", null, token);
        var candidata = opciones.Features
            .Where(lugar => lugar.Properties.PostalCode == entrega.CodigoPostal && lugar.Properties.Confidence >= 0.8
                && CoordenadaValida(lugar.Geometry.Coordinates)
                && (lugar.Properties is { Layer: "address", MatchType: "exact" or "interpolated" }
                    || lugar.Properties.Layer == "street"))
            .OrderByDescending(lugar => lugar.Properties.Layer == "address")
            .ThenByDescending(lugar => lugar.Properties.MatchType == "exact")
            .FirstOrDefault();

        if (candidata is null)
        {
            cache.Set<DestinoGeocodificado?>(claveCache, null, TimeSpan.FromMinutes(5));
            return null;
        }

        var posicion = new DestinoGeocodificado(
            DesdeLongLat(candidata.Geometry.Coordinates),
            candidata.Properties is { Layer: "address", MatchType: "exact", Accuracy: "point" });
        cache.Set(claveCache, posicion, TimeSpan.FromHours(12));
        return posicion;
    }

    public async Task<int[]> OptimizarAsync(
        CoordenadaDto salida, IReadOnlyList<ParadaDto> paradas, CancellationToken token)
    {
        if (paradas.Count == 1)
            return [paradas[0].IdPaquete];

        var peticion = new
        {
            vehicles = new[] { new { id = 1, profile = "driving-car", start = ALongLat(salida) } },
            jobs = paradas.Select((parada, indice) => new { id = indice + 1, location = ALongLat(parada.Ubicacion) }).ToArray()
        };
        var optimizador = UsaHeiGit ? "vroom/v0" : "optimization";
        var respuesta = await EnviarAsync<OrsOptimizacion>(HttpMethod.Post, optimizador, peticion, token);
        var orden = respuesta.Routes.SelectMany(ruta => ruta.Steps)
            .Where(paso => paso.Type == "job")
            .Select(paso => paso.Id)
            .ToArray();

        if (orden.Length != paradas.Count || !Enumerable.Range(1, paradas.Count).ToHashSet().SetEquals(orden))
            throw new InvalidDataException("OpenRouteService no ha devuelto todas las paradas.");

        return orden.Select(id => paradas[id - 1].IdPaquete).ToArray();
    }

    public async Task<(CoordenadaDto[] Puntos, double Metros, double Segundos, double Primera, double MetrosPrimera)> TrazarAsync(IEnumerable<CoordenadaDto> puntos, CancellationToken token)
    {
        var tramo = await PedirDireccionesAsync(puntos, true, token);
        var datos = tramo.Properties ?? throw new InvalidDataException("Recorrido sin tiempos.");
        // El desglose es opcional, incluso al pedir instrucciones.
        var primera = datos.Segments?.FirstOrDefault();
        return (tramo.Geometry.Coordinates.Select(DesdeLongLat).ToArray(), datos.Summary.Distance,
            datos.Summary.Duration, primera?.Duration ?? 0, primera?.Distance ?? 0);
    }

    public async Task<RutaDto> CalcularRutaAsync(CoordenadaDto origen, CoordenadaDto destino, CancellationToken token)
    {
        var claveCache = ("instrucciones", Redondear(origen), Redondear(destino));
        if (cache.TryGetValue<RutaDto>(claveCache, out var guardada) && guardada is not null)
            return guardada;

        var tramo = await PedirDireccionesAsync([origen, destino], true, token);
        var puntos = tramo.Geometry.Coordinates.Select(punto => new[] { punto[1], punto[0] }).ToList();
        var propiedades = tramo.Properties
            ?? throw new InvalidDataException("OpenRouteService no ha devuelto los datos del trayecto.");
        var ruta = new RutaDto
        {
            Puntos = puntos,
            DistanciaMetros = propiedades.Summary.Distance,
            DuracionSegundos = propiedades.Summary.Duration,
            Pasos = (propiedades.Segments ?? [])
                .SelectMany(segmento => segmento.Steps ?? [])
                .Where(paso => paso.WayPoints is [>= 0, >= 0] && paso.WayPoints[0] < puntos.Count
                    && paso.WayPoints[1] < puntos.Count)
                .Select(paso => new PasoDto
                {
                    // La traducción de OpenRouteService dice "Camina hacia..." también en coche
                    Instruccion = paso.Instruction.StartsWith("Camina ", StringComparison.Ordinal)
                        ? "Conduce " + paso.Instruction["Camina ".Length..]
                        : paso.Instruction,
                    Calle = paso.Name is null or "-" ? "" : paso.Name,
                    DistanciaMetros = paso.Distance,
                    DuracionSegundos = paso.Duration,
                    Tipo = (TipoPaso)paso.Type,
                    SalidaRotonda = paso.ExitNumber,
                    PuntoInicio = paso.WayPoints[0],
                    PuntoFin = paso.WayPoints[1]
                }).ToList()
        };

        cache.Set(claveCache, ruta, TimeSpan.FromMinutes(10));
        return ruta;
    }

    private async Task<OrsFeature> PedirDireccionesAsync(
        IEnumerable<CoordenadaDto> puntos, bool instrucciones, CancellationToken token)
    {
        var datos = new { coordinates = puntos.Select(ALongLat).ToArray(), instructions = instrucciones, language = "es", units = "m" };
        var direcciones = UsaHeiGit ? "openrouteservice/v2/directions/driving-car/geojson" : "v2/directions/driving-car/geojson";
        var respuesta = await EnviarAsync<OrsRespuesta>(HttpMethod.Post, direcciones, datos, token);
        var tramo = respuesta.Features.FirstOrDefault();
        if (tramo?.Geometry.Coordinates is not { Count: >= 2 } coordenadas || !coordenadas.All(CoordenadaValida))
            throw new InvalidDataException("OpenRouteService no ha devuelto un trayecto válido.");

        return tramo;
    }

    private async Task<T> EnviarAsync<T>(HttpMethod metodo, string ruta, object? datos, CancellationToken token)
    {
        using var peticion = new HttpRequestMessage(metodo, ruta);
        // HeiGIT recibe la clave opaca como valor completo, sin esquema de autenticación.
        if (_clave is not { Length: > 0 } || _clave.Any(c => c is <= ' ' or > '~')
            || !peticion.Headers.TryAddWithoutValidation("Authorization", _clave))
            throw new InvalidOperationException("La clave de OpenRouteService no tiene un formato válido.");
        if (datos is not null)
            peticion.Content = JsonContent.Create(datos);

        using var respuesta = await http.SendAsync(peticion, token);
        if (respuesta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new InvalidOperationException("OpenRouteService rechaza la clave. Revisa OpenRouteService:ApiKey.");
        if (respuesta.StatusCode == HttpStatusCode.TooManyRequests)
            throw new InvalidOperationException("Se ha agotado el cupo de OpenRouteService.");
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<T>(token)
            ?? throw new InvalidDataException("OpenRouteService ha devuelto una respuesta vacía.");
    }

    public static bool CoordenadasValidas(double latitud, double longitud) =>
        latitud is >= -85 and <= 85 && longitud is >= -180 and <= 180;

    private static bool CoordenadaValida(double[] punto) =>
        punto is [var lon, var lat, ..] && CoordenadasValidas(lat, lon);

    private static CoordenadaDto DesdeLongLat(double[] punto) => new(punto[1], punto[0]);
    private static double[] ALongLat(CoordenadaDto punto) => [punto.Longitud, punto.Latitud];
    private static (double Latitud, double Longitud) Redondear(CoordenadaDto punto) =>
        (Math.Round(punto.Latitud, 5), Math.Round(punto.Longitud, 5));

    private record OrsRespuesta(List<OrsFeature> Features);
    private record OrsFeature(OrsGeometria Geometry, OrsPropiedades? Properties);
    private record OrsGeometria(List<double[]> Coordinates);
    private record OrsPropiedades(OrsResumen Summary, List<OrsSegmento>? Segments);
    private record OrsResumen(double Distance, double Duration);
    private record OrsSegmento(List<OrsPaso>? Steps, double Duration, double Distance);
    private record OrsPaso(double Distance, double Duration, int Type, string Instruction, string? Name,
        [property: JsonPropertyName("exit_number")] int? ExitNumber,
        [property: JsonPropertyName("way_points")] int[] WayPoints);

    private record OrsBusqueda(List<OrsLugar> Features);
    private record OrsLugar(OrsPunto Geometry, OrsLugarPropiedades Properties);
    private record OrsPunto(double[] Coordinates);
    private record OrsLugarPropiedades(string? PostalCode, double Confidence, string? Layer, string? Accuracy,
        [property: JsonPropertyName("match_type")] string? MatchType);

    private record OrsOptimizacion(List<OrsRutaOptimizada> Routes);
    private record OrsRutaOptimizada(List<OrsPasoOptimizado> Steps);
    private record OrsPasoOptimizado(string Type, int Id);
}

public sealed record DestinoGeocodificado(CoordenadaDto Ubicacion, bool Exacto);
