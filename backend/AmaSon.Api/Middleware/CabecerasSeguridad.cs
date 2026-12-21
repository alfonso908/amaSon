namespace AmaSon.Api.Middleware;

/// <summary>
/// Cabeceras de seguridad en cada respuesta: no adivinar el tipo de los ficheros, no enmarcar la página
/// (la pasarela de pago y el resto), no filtrar la dirección en el Referer y una CSP que solo permite lo que
/// usa la pasarela simulada (su propio estilo y script en línea y su formulario al mismo origen).
/// </summary>
public sealed class CabecerasSeguridad(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext contexto)
    {
        var h = contexto.Response.Headers;
        h["X-Content-Type-Options"] = "nosniff";
        h["X-Frame-Options"] = "DENY";
        h["Referrer-Policy"] = "no-referrer";
        h["Content-Security-Policy"] =
            "default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'";
        return next(contexto);
    }
}
