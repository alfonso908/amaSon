using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AmaSon.Shared.Dtos;
using AmaSonApi.Repositories;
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
        LoginRequest peticion, [FromServices] IWebHostEnvironment entorno, CancellationToken cancellationToken)
    {
        // 1. ¿Existe un repartidor con ese email?
        var repartidor = await _repartidores.BuscarPorEmailAsync(peticion.Email, cancellationToken);

        // 2. ¿La contraseña coincide con su hash? (BCrypt hace la comprobación)
        if (repartidor == null || !VerificarPassword(peticion.Password, repartidor.PasswordHash, entorno.IsDevelopment()))
        {
            // Mismo mensaje en los dos casos para no dar pistas a un atacante.
            return Unauthorized("Email o contraseña incorrectos");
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

    private static bool VerificarPassword(string password, string hash, bool desarrollo)
    {
        if (hash.Length == 60 && hash.StartsWith("$2", StringComparison.Ordinal))
            return BCrypt.Net.BCrypt.Verify(password, hash);

        // El SQL de bdTest usa SHA-256 sin sal para sus cuentas de prueba.
        return desarrollo && hash.Length == 64 && hash.All(Uri.IsHexDigit)
            && CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(hash), SHA256.HashData(Encoding.UTF8.GetBytes(password)));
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
