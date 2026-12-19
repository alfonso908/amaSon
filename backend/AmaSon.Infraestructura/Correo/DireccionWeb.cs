using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace AmaSon.Infraestructura.Correo;

/// <summary>
/// Dirección de la web para lo que la API manda abrir fuera de ella: la vuelta del pago y los enlaces de los correos.
/// Si la petición viene de la propia web, se usa la dirección con la que se ha entrado (localhost, la IP del ordenador
/// o el dominio); si no, como en lo que se hace en segundo plano, la de la configuración (Correo:UrlWeb).
/// </summary>
public sealed class DireccionWeb(IOptions<OpcionesCorreo> opciones, IHttpContextAccessor contexto)
{
    /// <summary>La de la petición o, si no la hay, la configurada. Sin barra al final.</summary>
    public string Base => DeLaPeticion ?? opciones.Value.UrlWeb.TrimEnd('/');

    /// <summary>Página para elegir una contraseña nueva.</summary>
    public string Restablecer => DeLaPeticion is { } web ? $"{web}/restablecer" : opciones.Value.UrlRestablecer;

    /// <summary>
    /// La web desde la que se ha hecho la petición, o null. Se toma del Origin (o, si no viene, del Referer) solo
    /// cuando coincide con el host al que ha llegado la petición: es la propia web, a través del proxy de ng serve
    /// o del servidor que la sirve. Así otra página no puede hacer que los enlaces apunten a ella.
    /// </summary>
    public string? DeLaPeticion
    {
        get
        {
            var peticion = contexto.HttpContext?.Request;
            if (peticion is null || !peticion.Host.HasValue) return null;
            var origen = peticion.Headers.Origin.ToString() is { Length: > 0 } o && o != "null" ? o : peticion.Headers.Referer.ToString();
            if (!Uri.TryCreate(origen, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return null;
            return string.Equals(uri.Authority, peticion.Host.Value, StringComparison.OrdinalIgnoreCase)
                ? uri.GetLeftPart(UriPartial.Authority)
                : null;
        }
    }
}
