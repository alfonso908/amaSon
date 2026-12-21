using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.CajaNegra;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace AmaSon.Api.Middleware;

/// <summary>Nombre de la acción para la caja negra; también hace que se registre una consulta (por ejemplo, abrir un documento).</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AccionAttribute(string nombre, string? tabla = null) : Attribute
{
    public string Nombre { get; } = nombre;
    public string? Tabla { get; } = tabla;
}

/// <summary>La acción no se registra (por ejemplo, renovar el token cada pocos minutos).</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class SinCajaNegraAttribute : Attribute;

/// <summary>
/// Guarda en registro_actividad cada acción de un usuario (todo lo que cambia datos, lo marcado con [Accion]
/// y los accesos denegados) con su resultado. Nunca guarda el cuerpo de la petición.
/// </summary>
public sealed class CajaNegraMiddleware(RequestDelegate next, ServicioCajaNegra cajaNegra)
{
    public async Task InvokeAsync(HttpContext contexto)
    {
        await next(contexto);

        var endpoint = contexto.GetEndpoint();
        if (endpoint is null || endpoint.Metadata.GetMetadata<SinCajaNegraAttribute>() is not null)
            return;

        var accion = endpoint.Metadata.GetMetadata<AccionAttribute>();
        var metodo = contexto.Request.Method;
        var cambiaDatos = !HttpMethods.IsGet(metodo) && !HttpMethods.IsHead(metodo) && !HttpMethods.IsOptions(metodo);
        var estado = contexto.Response.StatusCode;
        if (accion is null && !cambiaDatos && estado != StatusCodes.Status403Forbidden)
            return;

        var controlador = endpoint.Metadata.GetMetadata<ControllerActionDescriptor>()?.ControllerName;
        var idUsuario = contexto.User.IdUsuario() ?? contexto.Items[ClavesContexto.IdUsuario] as int?;
        var idAfectado = contexto.Items[ClavesContexto.IdAfectado] as long?
            ?? (long.TryParse(contexto.GetRouteValue("id")?.ToString(), out var id) ? id : null);
        var correcto = estado < 400;
        var detalle = correcto
            ? $"{metodo} {contexto.Request.Path} -> {estado}"
            : $"{metodo} {contexto.Request.Path} -> {estado}: {contexto.Items[ClavesContexto.MensajeError]}";

        if (!correcto && contexto.Items["CuentaIntentada"] is string cuenta)
            detalle += $" (cuenta {cuenta})";

        await cajaNegra.RegistrarAsync(new EntradaCajaNegra(
            idUsuario,
            accion?.Nombre ?? NombreAccion(metodo),
            accion?.Tabla ?? controlador?.ToLowerInvariant(),
            idAfectado,
            detalle,
            correcto));
    }

    private static string NombreAccion(string metodo) => metodo switch
    {
        "POST" => "crear",
        "PUT" or "PATCH" => "modificar",
        "DELETE" => "borrar",
        _ => "consultar"
    };
}
