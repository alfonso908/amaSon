using System.Net;
using System.Net.Http.Json;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto;

// Llamadas a la API del punto de recogida (api/punto). Usa el mismo HttpClient y token que el resto.
internal static class PuntoClient
{
    public static async Task<PuntoRecogidaDto> ObtenerAsync(CancellationToken cancellationToken)
    {
        using var peticion = await RutaRepartoClient.CrearPeticionAsync(HttpMethod.Get, "api/punto");
        using var respuesta = await RutaRepartoClient.Api.SendAsync(peticion, cancellationToken);
        if (respuesta.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.ServiceUnavailable)
        {
            // La API explica el problema (sin punto asociado, sin base de datos...)
            var problema = await respuesta.Content.ReadFromJsonAsync<RutaRepartoClient.Problema>(cancellationToken);
            throw new HttpRequestException(problema?.Detail ?? "No se pudo cargar el punto.", null, respuesta.StatusCode);
        }
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<PuntoRecogidaDto>(cancellationToken))!;
    }

    public static string MensajeError(Exception error) => error switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } => "Vuelve a iniciar sesión.",
        HttpRequestException { StatusCode: HttpStatusCode.Forbidden } => "Esta pantalla es solo para puntos de recogida.",
        HttpRequestException { StatusCode: HttpStatusCode.NotFound or HttpStatusCode.ServiceUnavailable } => error.Message,
        _ => "No se pudieron cargar los datos. Comprueba la conexión e inténtalo de nuevo."
    };
}
