using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Middleware;

/// <summary>Datos que una petición deja para la caja negra.</summary>
public static class ClavesContexto
{
    public const string IdUsuario = "amason.idUsuario";
    public const string IdAfectado = "amason.idAfectado";
    /// <summary>La cuenta con la que se ha intentado entrar, para la caja negra. Nunca la contraseña.</summary>
    public const string Cuenta = "amason.cuenta";
    public const string MensajeError = "amason.mensajeError";
    /// <summary>En una descarga: "si" o "no" ha quedado guardada también en Archivos.</summary>
    public const string CabeceraGuardado = "X-Guardado";
}

public static class Respuestas
{
    /// <summary>Todos los errores salen igual: ProblemDetails con el mensaje para el usuario en "title".</summary>
    public static async Task ErrorAsync(HttpContext contexto, int estado, string mensaje)
    {
        contexto.Items[ClavesContexto.MensajeError] = mensaje;
        if (contexto.Response.HasStarted) return;
        contexto.Response.Clear();
        contexto.Response.StatusCode = estado;
        await contexto.Response.WriteAsJsonAsync(new ProblemDetails { Status = estado, Title = mensaje },
            options: null, contentType: "application/problem+json");
    }
}
