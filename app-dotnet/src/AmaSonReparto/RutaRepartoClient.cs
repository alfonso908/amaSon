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
        Timeout = TimeSpan.FromSeconds(30)
    };

    public static async Task<RutaRepartoDto?> ObtenerRutaActualAsync(CancellationToken cancellationToken)
    {
        var token = await SecureStorage.GetAsync("token");
        if (string.IsNullOrEmpty(token))
            throw new HttpRequestException("Sesión sin token.", null, HttpStatusCode.Unauthorized);

        using var peticion = new HttpRequestMessage(HttpMethod.Get, "api/reparto/ruta-actual");
        peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var respuesta = await Api.SendAsync(peticion, cancellationToken);
        if (respuesta.StatusCode == HttpStatusCode.NoContent)
            return null;

        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<RutaRepartoDto>(cancellationToken);
    }

    public static string MensajeError(Exception error) => error switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } => "Vuelve a iniciar sesión para ver tu ruta.",
        HttpRequestException { StatusCode: HttpStatusCode.Forbidden } => "Las rutas asignadas están disponibles para repartidores.",
        _ => "No se pudo cargar la ruta. Comprueba la conexión e inténtalo de nuevo."
    };
}
