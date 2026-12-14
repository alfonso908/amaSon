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
    // Solo aparece mientras el usuario tenga la contraseña provisional que le puso el admin.
    public const string DebeCambiarPassword = "debe_cambiar_password";

    public static IEnumerable<Claim> Extra(Usuario u)
    {
        yield return new(ClaimTypes.Role, u.Rol.ToString());
        yield return new(Nombre, u.Nombre);
        if (u.DebeCambiarPassword)
            yield return new(DebeCambiarPassword, "true");
    }

    public static bool TienePasswordProvisional(ClaimsPrincipal user) =>
        user.HasClaim(DebeCambiarPassword, "true");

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
