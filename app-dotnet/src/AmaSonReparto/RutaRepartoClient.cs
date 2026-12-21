using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto;

internal static class RutaRepartoClient
{
    internal static readonly HttpClient Api = new()
    {
        BaseAddress = new Uri(Constantes.UrlApi),
        Timeout = TimeSpan.FromSeconds(35)
    };

    public static Task<RutaRepartoDto?> ObtenerRutaActualAsync(CancellationToken cancellationToken) =>
        ObtenerAsync<RutaRepartoDto>("api/reparto/ruta-actual", cancellationToken);

    public static Task<DevolucionDto[]?> DevolucionesAsync(CancellationToken cancellationToken) =>
        ObtenerAsync<DevolucionDto[]>("api/reparto/devoluciones", cancellationToken);

    public static Task<ResumenRutaDto[]?> HistorialAsync(CancellationToken cancellationToken) =>
        ObtenerAsync<ResumenRutaDto[]>("api/reparto/historial", cancellationToken);

    public static Task<RutaDto?> ObtenerTrayectoAsync(
        int? idPaquete, double? lat, double? lon, CancellationToken cancellationToken)
    {
        var parametros = new List<string>();
        if (idPaquete.HasValue)
            parametros.Add(string.Create(CultureInfo.InvariantCulture, $"idPaquete={idPaquete}"));
        if (lat.HasValue && lon.HasValue)
            parametros.Add(string.Create(CultureInfo.InvariantCulture, $"lat={lat:F6}&lon={lon:F6}"));

        var ruta = "api/rutas/mia";
        if (parametros.Count > 0)
            ruta += "?" + string.Join("&", parametros);

        return ObtenerAsync<RutaDto>(ruta, cancellationToken);
    }

    public static async Task<PuntoCercanoDto> PuntoCercanoAsync(
        string codigo, CoordenadaDto posicion, CancellationToken cancellationToken) =>
        (await ObtenerAsync<PuntoCercanoDto>(string.Create(CultureInfo.InvariantCulture,
            $"api/entregas/punto-cercano?codigo={Uri.EscapeDataString(codigo)}&lat={posicion.Latitud:F6}&lon={posicion.Longitud:F6}"),
            cancellationToken))!;

    // El cliente no está: su paquete pasa al punto de recogida. Devuelve el error, o null si va bien.
    public static Task<string?> ClienteAusenteAsync(ClienteAusenteRequest ausente) =>
        EnviarAsync("api/entregas/ausente", ausente, "No se pudo cambiar el destino del paquete.");

    private static async Task<T?> ObtenerAsync<T>(string ruta, CancellationToken cancellationToken)
    {
        using var peticion = await CrearPeticionAsync(HttpMethod.Get, ruta);
        using var respuesta = await Api.SendAsync(peticion, cancellationToken);
        if (respuesta.StatusCode == HttpStatusCode.NoContent)
            return default;

        if (respuesta.StatusCode == HttpStatusCode.NotFound)
        {
            var problema = await respuesta.Content.ReadFromJsonAsync<Problema>(cancellationToken);
            throw new HttpRequestException(problema?.Detail ?? "No se encontró la entrega.", null, respuesta.StatusCode);
        }
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<T>(cancellationToken);
    }

    public static Task<string?> ConfirmarEntregaAsync(ConfirmarEntregaRequest entrega) =>
        EnviarAsync("api/entregas", entrega, "No se pudo confirmar la entrega.");

    // Escanea la etiqueta de un paquete de su ruta: lo carga, recoge la devolución o dice que toca entregarlo.
    public static async Task<(EscaneoDto? Escaneo, string? Error)> EscanearAsync(string codigo)
    {
        const string errorPorDefecto = "No se pudo registrar el paquete. Inténtalo de nuevo.";
        try
        {
            using var peticion = await CrearPeticionAsync(HttpMethod.Post, "api/reparto/escanear");
            peticion.Content = JsonContent.Create(new EscanearRequest(codigo));
            using var respuesta = await Api.SendAsync(peticion);
            if (respuesta.IsSuccessStatusCode)
                return (await respuesta.Content.ReadFromJsonAsync<EscaneoDto>(), null);
            if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
                return (null, "Vuelve a iniciar sesión para continuar.");

            var problema = await respuesta.Content.ReadFromJsonAsync<Problema>();
            return (null, problema?.Detail ?? errorPorDefecto);
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
        {
            return (null, "No hay conexión con el servidor. Compruébala y vuelve a escanear.");
        }
        catch (System.Text.Json.JsonException)
        {
            return (null, errorPorDefecto);
        }
    }

    // La ruta pasa a "en curso" en la base de datos. Devuelve el error, o null si va bien.
    public static Task<string?> ComenzarRutaAsync(int idRuta) =>
        EnviarAsync(string.Create(CultureInfo.InvariantCulture, $"api/reparto/rutas/{idRuta}/comenzar"), null,
            "No se pudo comenzar la ruta.");

    public static Task<string?> FinalizarRutaAsync(int idRuta, CoordenadaDto posicion) =>
        EnviarAsync(string.Create(CultureInfo.InvariantCulture, $"api/reparto/rutas/{idRuta}/finalizar"),
            new FinalizarRutaRequest(posicion.Latitud, posicion.Longitud), "No se pudo finalizar la ruta.");

    private static async Task<string?> EnviarAsync(string ruta, object? contenido, string errorPorDefecto)
    {
        try
        {
            using var peticion = await CrearPeticionAsync(HttpMethod.Post, ruta);
            if (contenido is not null)
                peticion.Content = JsonContent.Create(contenido, contenido.GetType());
            using var respuesta = await Api.SendAsync(peticion);
            if (respuesta.IsSuccessStatusCode)
                return null;

            if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
                return "Vuelve a iniciar sesión para continuar.";

            var problema = await respuesta.Content.ReadFromJsonAsync<Problema>();
            return problema?.Detail ?? errorPorDefecto;
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            return MensajeError(error);
        }
    }

    // Manda dónde está la furgoneta para que el administrador la vea en su mapa.
    // Si falla (sin cobertura, por ejemplo) no pasa nada: se vuelve a mandar unos segundos después.
    public static async Task EnviarPosicionAsync(double latitud, double longitud, bool simulada, CancellationToken ct = default)
    {
        try
        {
            using var peticion = await CrearPeticionAsync(HttpMethod.Put, "api/reparto/posicion");
            peticion.Content = JsonContent.Create(new EnviarPosicionRequest(latitud, longitud, simulada));
            using var plazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
            plazo.CancelAfter(TimeSpan.FromSeconds(5));
            using var _ = await Api.SendAsync(peticion, plazo.Token);
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
        {
        }
    }

    internal static async Task<HttpRequestMessage> CrearPeticionAsync(HttpMethod metodo, string ruta)
    {
        var token = await SecureStorage.GetAsync("token");
        if (string.IsNullOrEmpty(token))
            throw new HttpRequestException("Sesión sin token.", null, HttpStatusCode.Unauthorized);

        var peticion = new HttpRequestMessage(metodo, ruta);
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return peticion;
    }

    public static string MensajeError(Exception error) => error switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } => "Vuelve a iniciar sesión para ver tu ruta.",
        HttpRequestException { StatusCode: HttpStatusCode.Forbidden } => "Las rutas asignadas están disponibles para repartidores.",
        HttpRequestException { StatusCode: HttpStatusCode.NotFound } => error.Message,
        _ => "No se pudo cargar la ruta. Comprueba la conexión e inténtalo de nuevo."
    };

    internal sealed record Problema(string? Detail);
}
