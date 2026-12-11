using System.Security.Claims;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Amason.Api.Auth;

// Los claims son los datos del usuario que viajan dentro de la cookie o del JWT.
// El rol sale de Usuario.Rol, y así [Authorize(Roles = "JefeAdministracion")] funciona igual
// para la web (cookie) y para la app (JWT).
public static class ClaimsUsuario
{
    public const string Nombre = "nombre";

    public static IEnumerable<Claim> Extra(Usuario u) =>
    [
        new(ClaimTypes.Role, u.Rol.ToString()),
        new(Nombre, u.Nombre)
    ];

    public static List<Claim> ParaJwt(Usuario u) =>
    [
        new(ClaimTypes.NameIdentifier, u.Id.ToString()),
        new(ClaimTypes.Name, u.Email ?? ""),
        new(ClaimTypes.Email, u.Email ?? ""),
        .. Extra(u)
    ];

    public static int? IdUsuario(ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
}

// Añade el rol y el nombre a la cookie de sesión de la web.
public class FabricaClaimsUsuario(UserManager<Usuario> userManager, IOptions<IdentityOptions> opciones)
    : UserClaimsPrincipalFactory<Usuario>(userManager, opciones)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(Usuario user)
    {
        var identidad = await base.GenerateClaimsAsync(user);
        identidad.AddClaims(ClaimsUsuario.Extra(user));
        return identidad;
    }
}
