using System.Security.Claims;
using Amason.Api.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Auth;

// Una cookie o un JWT siguen siendo válidos hasta que caducan, aunque el admin dé de baja a la
// persona. Por eso, en cada petición con sesión se comprueba en la BD que la cuenta:
//   · sigue activa y validada (no se ha dado de baja ni se ha rechazado el punto de recogida), y
//   · tiene el mismo sello de seguridad que cuando entró (no se ha cambiado su contraseña ni su rol).
// Si no, la petición sigue como si no hubiera sesión: los endpoints protegidos devuelven 401
// y los públicos (login) funcionan. Con cookie, además, se borra.
public class MiddlewareSesionValida(RequestDelegate siguiente)
{
    public async Task InvokeAsync(HttpContext contexto, AmasonDbContext db)
    {
        var id = ClaimsUsuario.IdUsuario(contexto.User);
        if (id is not null)
        {
            var sello = contexto.User.FindFirstValue(ClaimsUsuario.SelloSeguridad);
            var cuenta = await db.Usuarios.AsNoTracking()
                .Where(u => u.Id == id)
                .Select(u => new { u.Activo, u.Validado, u.SecurityStamp })
                .FirstOrDefaultAsync();

            bool valida = cuenta is { Activo: true, Validado: true } &&
                          !string.IsNullOrEmpty(sello) && sello == cuenta.SecurityStamp;
            if (!valida)
            {
                if (!contexto.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                    await contexto.SignOutAsync(IdentityConstants.ApplicationScheme);
                contexto.User = new ClaimsPrincipal(new ClaimsIdentity());
            }
        }

        await siguiente(contexto);
    }
}
