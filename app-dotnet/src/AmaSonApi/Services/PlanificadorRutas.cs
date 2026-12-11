using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using AmaSon.Shared.Dtos;
using Microsoft.Extensions.Caching.Memory;

namespace AmaSonApi.Services;

public sealed class PlanificadorRutas(
    HttpClient cliente, IConfiguration config, IMemoryCache cache, ILogger<PlanificadorRutas> logger)
{
    public async Task<RutaRepartoDto> PlanificarAsync(RutaRepartoDto ruta, CancellationToken cancellationToken)
    {
        if (ruta.Entregas.Count == 0)
            return ruta;

        var clave = config["Rutas:ApiKey"];
        var salida = LeerSalida();
        if (string.IsNullOrWhiteSpace(clave) || salida is null)
            return ruta with { AvisoPlan = "El cálculo del recorrido aún no está configurado." };

        // Las dos pantallas consultan el mismo plan mientras no cambien sus entregas.
        var claveCache = JsonSerializer.Serialize(new { ruta, salida });
        if (cache.TryGetValue<RutaRepartoDto>(claveCache, out var guardada) && guardada is not null)
            return guardada;

        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        plazo.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            var destinos = new Dictionary<int, CoordenadaDto>();
            var ubicaciones = new Dictionary<(string Direccion, string CodigoPostal), CoordenadaDto>();
            foreach (var entrega in ruta.Entregas)
            {
                var direccion = (entrega.Direccion, entrega.CodigoPostal);
                if (!ubicaciones.TryGetValue(direccion, out var ubicacion))
                {
                    var destino = await GeocodificarAsync(entrega, clave, plazo.Token);
                    if (destino is null)
                        return ruta with { AvisoPlan = $"Revisa la dirección del paquete {entrega.Codigo} para poder trazar la ruta." };

                    ubicacion = destino;
                    ubicaciones.Add(direccion, ubicacion);
                }
                destinos.Add(entrega.IdPaquete, ubicacion);
            }

            var orden = await OptimizarAsync(salida, destinos, clave, plazo.Token);
            var paradas = orden.Select(id => new ParadaDto(id, destinos[id])).ToArray();
            var trazado = await TrazarAsync(salida, paradas, clave, plazo.Token);
            var entregas = ruta.Entregas.ToDictionary(entrega => entrega.IdPaquete);
            var resultado = ruta with
            {
                Entregas = orden.Select(id => entregas[id]).ToArray(),
                Plan = new(salida, paradas, trazado)
            };
            cache.Set(claveCache, resultado, TimeSpan.FromHours(12));
            return resultado;
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidDataException
            or InvalidOperationException or FormatException
            || error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("No se pudo calcular la ruta {RutaId} con openrouteservice ({TipoError}).",
                ruta.Id, error.GetType().Name);
            return ruta with { AvisoPlan = "No se pudo calcular el recorrido. Vuelve a intentarlo." };
        }
    }

    private CoordenadaDto? LeerSalida()
    {
        if (double.TryParse(config["Rutas:Almacen:Latitud"], CultureInfo.InvariantCulture, out var latitud)
            && double.TryParse(config["Rutas:Almacen:Longitud"], CultureInfo.InvariantCulture, out var longitud)
            && CoordenadasValidas(latitud, longitud))
            return new(latitud, longitud);

        return null;
    }

    private async Task<CoordenadaDto?> GeocodificarAsync(EntregaDto entrega, string clave, CancellationToken token)
    {
        // Se envían la calle y el código postal. El piso o la puerta no cambian la parada.
        var calle = entrega.Direccion.Split(',', 2)[0].Trim();
        var texto = Uri.EscapeDataString($"{calle}, {entrega.CodigoPostal}");
        using var respuesta = await EnviarAsync(HttpMethod.Get,
            $"geocode/search?text={texto}&boundary.country=ESP&layers=address&size=5", clave, null, token);

        foreach (var resultado in Campo(respuesta.RootElement, "features").EnumerateArray())
        {
            var propiedades = Campo(resultado, "properties");
            if (propiedades.TryGetProperty("postalcode", out var postal) && postal.GetString() == entrega.CodigoPostal)
                return LeerCoordenada(Campo(Campo(resultado, "geometry"), "coordinates"));
        }
        return null;
    }

    private async Task<int[]> OptimizarAsync(
        CoordenadaDto salida, Dictionary<int, CoordenadaDto> destinos, string clave, CancellationToken token)
    {
        if (destinos.Count == 1)
            return destinos.Keys.ToArray();

        var peticion = new
        {
            vehicles = new[] { new { id = 1, profile = "driving-car", start = ALongLat(salida) } },
            jobs = destinos.Select(par => new { id = par.Key, location = ALongLat(par.Value) }).ToArray()
        };
        using var respuesta = await EnviarAsync(HttpMethod.Post, "optimization", clave, peticion, token);
        var orden = Campo(respuesta.RootElement, "routes").EnumerateArray()
            .SelectMany(ruta => Campo(ruta, "steps").EnumerateArray())
            .Where(paso => Campo(paso, "type").GetString() == "job")
            .Select(paso => Campo(paso, "id").GetInt32())
            .ToArray();

        if (orden.Length != destinos.Count || !destinos.Keys.ToHashSet().SetEquals(orden))
            throw new InvalidDataException("El optimizador no devolvió todas las entregas.");

        return orden;
    }

    private async Task<CoordenadaDto[]> TrazarAsync(
        CoordenadaDto salida, ParadaDto[] paradas, string clave, CancellationToken token)
    {
        var puntos = paradas.Select(parada => parada.Ubicacion).Prepend(salida).Select(ALongLat).ToArray();
        using var respuesta = await EnviarAsync(HttpMethod.Post, "v2/directions/driving-car/geojson",
            clave, new { coordinates = puntos, instructions = false }, token);
        var rutas = Campo(respuesta.RootElement, "features");
        if (rutas.GetArrayLength() == 0)
            throw new InvalidDataException("El servicio no devolvió ningún trazado.");

        var trazado = Campo(Campo(rutas[0], "geometry"), "coordinates").EnumerateArray()
            .Select(LeerCoordenada).ToArray();
        if (trazado.Length < 2)
            throw new InvalidDataException("El trazado no tiene suficientes puntos.");

        return trazado;
    }

    private async Task<JsonDocument> EnviarAsync(
        HttpMethod metodo, string ruta, string clave, object? datos, CancellationToken token)
    {
        using var peticion = new HttpRequestMessage(metodo, ruta);
        peticion.Headers.Add("Authorization", clave);
        if (datos is not null)
            peticion.Content = JsonContent.Create(datos);

        using var respuesta = await cliente.SendAsync(peticion, token);
        respuesta.EnsureSuccessStatusCode();
        await using var contenido = await respuesta.Content.ReadAsStreamAsync(token);
        return await JsonDocument.ParseAsync(contenido, cancellationToken: token);
    }

    private static JsonElement Campo(JsonElement objeto, string nombre) =>
        objeto.ValueKind == JsonValueKind.Object && objeto.TryGetProperty(nombre, out var valor)
            ? valor
            : throw new InvalidDataException($"Falta el campo {nombre} en la respuesta.");

    private static double[] ALongLat(CoordenadaDto punto) => [punto.Longitud, punto.Latitud];

    private static CoordenadaDto LeerCoordenada(JsonElement punto)
    {
        if (punto.ValueKind == JsonValueKind.Array && punto.GetArrayLength() >= 2
            && punto[0].TryGetDouble(out var longitud) && punto[1].TryGetDouble(out var latitud)
            && CoordenadasValidas(latitud, longitud))
            return new(latitud, longitud);

        throw new InvalidDataException("El servicio devolvió unas coordenadas inválidas.");
    }

    private static bool CoordenadasValidas(double latitud, double longitud) =>
        latitud is >= -85 and <= 85 && longitud is >= -180 and <= 180;
}
