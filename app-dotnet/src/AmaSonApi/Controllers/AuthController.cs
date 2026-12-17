using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AmaSon.Shared.Dtos;
using AmaSonApi.Models;
using AmaSonApi.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace AmaSonApi.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IRepartidorRepository _repartidores;
    private readonly IConfiguration _config;

    // ASP.NET nos "inyecta" el repositorio y la configuración (los registramos en Program.cs).
    public AuthController(IRepartidorRepository repartidores, IConfiguration config)
    {
        _repartidores = repartidores;
        _config = config;
    }

    // POST api/auth/login   con un JSON: { "email": "...", "password": "..." }
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(
        LoginRequest peticion, CancellationToken cancellationToken)
    {
        // 1. ¿Existe un repartidor con ese email?
        var repartidor = await _repartidores.BuscarPorEmailAsync(peticion.Email, cancellationToken);

        // 2. ¿La contraseña coincide con su hash? (ver VerificarPassword)
        if (repartidor == null || !VerificarPassword(peticion.Password, repartidor.PasswordHash))
        {
            // Mismo mensaje en los dos casos para no dar pistas a un atacante.
            return Unauthorized("Email o contraseña incorrectos");
        }

        // Igual que en la web: un punto de recogida solo entra si su solicitud está aprobada.
        if (!repartidor.PuntoAprobado)
        {
            return Problem(statusCode: 403, detail: "Tu punto de recogida todavía no está aprobado o está dado de baja.");
        }

        // 3. Todo bien: le damos su token.
        return new LoginResponse
        {
            Token = CrearToken(repartidor.Id, repartidor.Nombre, repartidor.Rol),
            RepartidorId = repartidor.Id,
            Nombre = repartidor.Nombre,
            Rol = repartidor.Rol
        };
    }

    // En la base hay dos formatos: BCrypt (empieza por "$2") y el de ASP.NET Identity, con el que la web
    // guarda las cuentas que se registran en ella. Un hash roto no deja entrar, pero tampoco da un error 500.
    private static bool VerificarPassword(string password, string hash)
    {
        if (hash.StartsWith("$2", StringComparison.Ordinal))
            return hash.Length == 60 && BCrypt.Net.BCrypt.Verify(password, hash);

        try
        {
            return new PasswordHasher<Repartidor>().VerifyHashedPassword(new Repartidor(), hash, password)
                != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    // Crea un JWT: un texto firmado que dice "soy el usuario X, con rol Y" y caduca en 8 horas.
    // Como va firmado con nuestra clave secreta, nadie puede falsificarlo ni cambiarse el rol.
    // Más adelante, [Authorize(Roles = Roles.Administrador)] usará este rol para proteger
    // lo que solo puede ver el administrador (por ejemplo, todas las rutas).
    private string CrearToken(int id, string nombre, string rol)
    {
        var clave = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));

        var token = new JwtSecurityToken(
            claims:
            [
                new Claim(ClaimTypes.NameIdentifier, id.ToString()),
                new Claim(ClaimTypes.Name, nombre),
                new Claim(ClaimTypes.Role, rol)
            ],
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: new SigningCredentials(clave, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
