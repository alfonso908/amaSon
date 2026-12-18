using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Amason.Api.Controllers;

// Respuestas de error con el mismo formato en toda la API (ProblemDetails, el estándar de ASP.NET Core):
//   400 -> { "errors": { "campo": ["mensaje"] } }     datos no válidos
//   409 -> { "detail": "mensaje" }                    choca con lo que ya hay en la BD
public static class RespuestasError
{
    public static ActionResult Invalido(this ControllerBase c, string campo, string mensaje)
    {
        c.ModelState.AddModelError(campo, mensaje);
        return c.ValidationProblem();
    }

    public static ActionResult Conflicto(this ControllerBase c, string mensaje) =>
        c.Problem(detail: mensaje, statusCode: StatusCodes.Status409Conflict, title: "Conflicto");

    // Errores de UserManager: un duplicado es un 409; lo demás (contraseña que no cumple las reglas...) un 400.
    public static ActionResult ErroresIdentity(this ControllerBase c, IdentityResult resultado, string campo)
    {
        var duplicado = resultado.Errors.FirstOrDefault(e => e.Code.StartsWith("Duplicate", StringComparison.Ordinal));
        if (duplicado is not null)
            return c.Conflicto(duplicado.Description);

        foreach (var error in resultado.Errors)
            c.ModelState.AddModelError(campo, error.Description);
        return c.ValidationProblem();
    }
}
