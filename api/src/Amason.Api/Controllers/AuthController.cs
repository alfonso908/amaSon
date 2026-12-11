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
public class AuthController(AmasonDbContext db, SignInManager<Usuario> signIn, GeneradorJwt jwt) : ControllerBase
{
    // WEB (Angular): crea la cookie de sesión.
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

        var (token, expira) = jwt.Generar(usuario);
        return new TokenDto(token, expira, UsuarioActualDto.Desde(usuario));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync(); // borra la cookie (con JWT no hace nada: la app borra su token)
        return NoContent();
    }

    // Quién soy y qué rol tengo. Angular lo usará para mostrar u ocultar menús.
    [Authorize]
    [HttpGet("yo")]
    public async Task<ActionResult<UsuarioActualDto>> Yo()
    {
        var id = ClaimsUsuario.IdUsuario(User);
        var usuario = id is null ? null : await db.Usuarios.FindAsync(id.Value);
        if (usuario is null || !usuario.Activo) return Unauthorized();
        return UsuarioActualDto.Desde(usuario);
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
}

public record LoginDto(string Email, string Password);

public record TokenDto(string Token, DateTime Expira, UsuarioActualDto Usuario);

public record UsuarioActualDto(int Id, string Nombre, string Email, Rol Rol, string? Departamento)
{
    public static UsuarioActualDto Desde(Usuario u) => new(u.Id, u.Nombre, u.Email ?? "", u.Rol, u.Departamento);
}
