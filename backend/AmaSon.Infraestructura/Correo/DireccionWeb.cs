using System.Net;
using System.Net.NetworkInformation;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace AmaSon.Infraestructura.Correo;

/// <summary>
/// Dirección de la web para lo que la API manda abrir fuera de ella: la vuelta del pago y los enlaces de los correos.
/// </summary>
public sealed class DireccionWeb(IOptions<OpcionesCorreo> opciones, IHttpContextAccessor contexto)
{
    /// <summary>La web dice aquí en qué dirección está abierta. El Host no sirve: un túnel o un proxy lo cambian por localhost.</summary>
    public const string Cabecera = "X-Direccion-Web";

    private string Configurada => opciones.Value.UrlWeb.TrimEnd('/');
    private bool HayPublica => Uri.TryCreate(Configurada, UriKind.Absolute, out var u) && !u.IsLoopback;

    /// <summary>
    /// Para volver al navegador que hace la petición: la dirección en la que tiene abierta la web (localhost, una IP o un
    /// dominio). Quien se la invente solo se manda a sí mismo a otro sitio.
    /// </summary>
    public string DelNavegador => DeLaPeticion?.GetLeftPart(UriPartial.Authority) ?? Configurada;

    /// <summary>Para los enlaces de los correos: la pública si está configurada; si no, la de quien hace la petición.</summary>
    public string Base => HayPublica ? Configurada : DelNavegador;

    /// <summary>
    /// Página para elegir una contraseña nueva. Se pide sin haber entrado y para el correo de cualquiera, así que la dirección
    /// de la petición solo vale si es de este ordenador: si no, alguien podría recibir en su web el enlace de otra persona.
    /// </summary>
    public string Restablecer => (HayPublica || DeLaPeticion is not { } u || !EsDeEsteOrdenador(u) ? Configurada : DelNavegador) + "/restablecer";

    private Uri? DeLaPeticion =>
        Uri.TryCreate(contexto.HttpContext?.Request.Headers[Cabecera].ToString(), UriKind.Absolute, out var u) && (u.Scheme is "http" or "https") ? u : null;

    private static bool EsDeEsteOrdenador(Uri u) => u.IsLoopback || IPAddress.TryParse(u.Host, out var ip)
        && NetworkInterface.GetAllNetworkInterfaces().Any(r => r.GetIPProperties().UnicastAddresses.Any(a => a.Address.Equals(ip)));
}
