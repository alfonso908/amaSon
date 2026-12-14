using Amason.Api.Auth;
using Amason.Api.Correo;
using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(
    AmasonDbContext db,
    UserManager<Usuario> usuarios,
    SignInManager<Usuario> signIn,
    GeneradorJwt jwt) : ControllerBase
{
    // WEB (Angular): crea la cookie de sesión.
    // Empleados con usuario@amason.com; puntos de recogida con su correo personal.
    [HttpPost("login")]
    public async Task<ActionResult<UsuarioActualDto>> Login(LoginDto dto)
    {
        var usuario = await ValidarCredencialesAsync(dto);
        if (usuario is null) return Unauthorized();

        await signIn.SignInAsync(usuario, isPersistent: false);
        return UsuarioActualDto.Desde(usuario);
    }

    // APP (MAUI): devuelve un JWT para enviar en "Authorization: Bearer ...".
    [HttpPost("token")]
    public async Task<ActionResult<TokenDto>> Token(LoginDto dto)
    {
        var usuario = await ValidarCredencialesAsync(dto);
        if (usuario is null) return Unauthorized();

        return CrearToken(usuario);
    }

    [Authorize]
    [PermitirConPasswordProvisional]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync(); // borra la cookie (con JWT no hace nada: la app borra su token)
        return NoContent();
    }

    // Quién soy y qué rol tengo. Angular lo usará para mostrar u ocultar menús
    // y para llevar al usuario a cambiar la contraseña si DebeCambiarPassword es true.
    [Authorize]
    [PermitirConPasswordProvisional]
    [HttpGet("yo")]
    public async Task<ActionResult<UsuarioActualDto>> Yo()
    {
        var usuario = await UsuarioAutenticadoAsync();
        if (usuario is null) return Unauthorized();
        return UsuarioActualDto.Desde(usuario);
    }

    // Primer acceso: cambiar la contraseña provisional que puso el admin (y en cualquier otro momento).
    // Con cookie, la renueva; con JWT, devuelve un token nuevo. Cambiar la contraseña cambia el sello
    // de seguridad: las demás sesiones abiertas (y el token anterior) dejan de valer.
    [Authorize]
    [PermitirConPasswordProvisional]
    [HttpPost("cambiar-password")]
    public async Task<IActionResult> CambiarPassword(CambiarPasswordDto dto)
    {
        var usuario = await UsuarioAutenticadoAsync();
        if (usuario is null) return Unauthorized();

        if (dto.PasswordNueva == dto.PasswordActual)
        {
            ModelState.AddModelError(nameof(dto.PasswordNueva), "La contraseña nueva tiene que ser distinta de la actual.");
            return ValidationProblem(); // 400 con los errores
        }

        // Identity comprueba la contraseña actual y las reglas de la nueva (longitud, mayúsculas, números...).
        var resultado = await usuarios.ChangePasswordAsync(usuario, dto.PasswordActual, dto.PasswordNueva);
        if (!resultado.Succeeded)
        {
            foreach (var error in resultado.Errors)
                ModelState.AddModelError(nameof(dto.PasswordNueva), error.Description);
            return ValidationProblem();
        }

        usuario.DebeCambiarPassword = false;
        await usuarios.UpdateAsync(usuario);

        if (UsaJwt())
            return Ok(CrearToken(usuario));

        await signIn.RefreshSignInAsync(usuario); // cookie nueva, ya sin el claim de contraseña provisional
        return Ok(UsuarioActualDto.Desde(usuario));
    }

    // Mismas reglas para la web y para la app. Siempre devuelve el mismo 401 sin decir
    // qué ha fallado, para no dar pistas de qué correos existen.
    private async Task<Usuario?> ValidarCredencialesAsync(LoginDto dto)
    {
        if (!NormalizadorEmail.TryNormalizar(dto.Email, out var normalizado) || string.IsNullOrEmpty(dto.Password))
            return null;

        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.EmailNormalizado == normalizado);
        if (usuario is null || !usuario.Activo || !usuario.Validado)
            return null;

        // Comprueba la contraseña y bloquea la cuenta tras varios intentos fallidos.
        var resultado = await signIn.CheckPasswordSignInAsync(usuario, dto.Password, lockoutOnFailure: true);
        return resultado.Succeeded ? usuario : null;
    }

    private async Task<Usuario?> UsuarioAutenticadoAsync()
    {
        var id = ClaimsUsuario.IdUsuario(User);
        var usuario = id is null ? null : await db.Usuarios.FindAsync(id.Value);
        return usuario is { Activo: true } ? usuario : null;
    }

    private bool UsaJwt() =>
        Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase);

    private TokenDto CrearToken(Usuario usuario)
    {
        var (token, expira) = jwt.Generar(usuario);
        return new TokenDto(token, expira, UsuarioActualDto.Desde(usuario));
    }
}

public record LoginDto(string Email, string Password);

public record CambiarPasswordDto(string PasswordActual, string PasswordNueva);

public record TokenDto(string Token, DateTime Expira, UsuarioActualDto Usuario);

public record UsuarioActualDto(
    int Id,
    string Nombre,
    string Email,
    Rol Rol,
    string? Departamento,
    bool PuedeEnviarExterno,
    bool DebeCambiarPassword)
{
    public static UsuarioActualDto Desde(Usuario u) =>
        new(u.Id, u.Nombre, u.Email ?? "", u.Rol, u.Departamento, u.PuedeEnviarExterno, u.DebeCambiarPassword);
}
