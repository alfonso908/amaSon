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

    public static async Task<string?> ActualizarJornadaAsync(int idRuta, ActualizarJornadaRequest cambio)
    {
        try
        {
            using var peticion = await CrearPeticionAsync(HttpMethod.Post, $"api/reparto/rutas/{idRuta}/jornada");
            peticion.Content = JsonContent.Create(cambio);
            using var respuesta = await Api.SendAsync(peticion);
            if (respuesta.IsSuccessStatusCode)
                return null;
            if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
                return "Vuelve a iniciar sesión para actualizar tu ruta.";
            var problema = await respuesta.Content.ReadFromJsonAsync<Problema>();
            return problema?.Detail ?? "No se pudo actualizar la ruta.";
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            return MensajeError(error);
        }
    }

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

    public static async Task<string?> ConfirmarEntregaAsync(ConfirmarEntregaRequest entrega)
    {
        try
        {
            using var peticion = await CrearPeticionAsync(HttpMethod.Post, "api/entregas");
            peticion.Content = JsonContent.Create(entrega);
            using var respuesta = await Api.SendAsync(peticion);
            if (respuesta.IsSuccessStatusCode)
                return null;

            if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
                return "Vuelve a iniciar sesión para confirmar la entrega.";

            var problema = await respuesta.Content.ReadFromJsonAsync<Problema>();
            return problema?.Detail ?? "No se pudo confirmar la entrega.";
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            return MensajeError(error);
        }
    }

    // Manda dónde está la furgoneta para que el administrador la vea en su mapa.
    // Si falla (sin cobertura, por ejemplo) no pasa nada: se vuelve a mandar unos segundos después.
    public static async Task EnviarPosicionAsync(double latitud, double longitud, double? rumbo)
    {
        try
        {
            using var peticion = await CrearPeticionAsync(HttpMethod.Put, "api/reparto/posicion");
            peticion.Content = JsonContent.Create(new EnviarPosicionRequest(latitud, longitud, rumbo));
            using var plazo = new CancellationTokenSource(TimeSpan.FromSeconds(5));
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
