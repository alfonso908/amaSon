using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto;

internal static class RutaRepartoClient
{
    private static readonly HttpClient Api = new()
    {
        BaseAddress = new Uri(Constantes.UrlApi),
        Timeout = TimeSpan.FromSeconds(35)
    };

    public static Task<RutaRepartoDto?> ObtenerRutaActualAsync(CancellationToken cancellationToken) =>
        ObtenerAsync<RutaRepartoDto>("api/reparto/ruta-actual", cancellationToken);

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
        var token = await SecureStorage.GetAsync("token");
        if (string.IsNullOrEmpty(token))
            throw new HttpRequestException("Sesión sin token.", null, HttpStatusCode.Unauthorized);

        using var peticion = new HttpRequestMessage(HttpMethod.Get, ruta);
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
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

    public static string MensajeError(Exception error) => error switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } => "Vuelve a iniciar sesión para ver tu ruta.",
        HttpRequestException { StatusCode: HttpStatusCode.Forbidden } => "Las rutas asignadas están disponibles para repartidores.",
        HttpRequestException { StatusCode: HttpStatusCode.NotFound } => error.Message,
        _ => "No se pudo cargar la ruta. Comprueba la conexión e inténtalo de nuevo."
    };

    private sealed record Problema(string? Detail);
}
