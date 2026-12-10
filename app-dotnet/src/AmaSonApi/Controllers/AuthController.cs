using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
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
    public ActionResult<LoginResponse> Login(LoginRequest peticion)
    {
        // 1. ¿Existe un repartidor con ese email?
        var repartidor = _repartidores.BuscarPorEmail(peticion.Email);

        // 2. ¿La contraseña coincide con su hash? (BCrypt hace la comprobación)
        if (repartidor == null || !BCrypt.Net.BCrypt.Verify(peticion.Password, repartidor.PasswordHash))
        {
            // Mismo mensaje en los dos casos para no dar pistas a un atacante.
            return Unauthorized("Email o contraseña incorrectos");
        }

        // 3. Todo bien: le damos su token.
        return new LoginResponse
        {
            Token = CrearToken(repartidor.Id, repartidor.Nombre),
            RepartidorId = repartidor.Id,
            Nombre = repartidor.Nombre
        };
    }

    // Crea un JWT: un texto firmado que dice "soy el repartidor X" y caduca en 8 horas.
    // Como va firmado con nuestra clave secreta, nadie puede falsificarlo.
    private string CrearToken(int id, string nombre)
    {
        var clave = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));

        var token = new JwtSecurityToken(
            claims:
            [
                new Claim(ClaimTypes.NameIdentifier, id.ToString()),
                new Claim(ClaimTypes.Name, nombre)
            ],
            expires: DateTime.UtcNow.AddHours(8),
            signingCredentials: new SigningCredentials(clave, SecurityAlgorithms.HmacSha256));

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
