using System.Security.Claims;
using System.Text;
using Amason.Api.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Amason.Api.Auth;

public class OpcionesJwt
{
    public string Emisor { get; set; } = "amason-api";
    public string Audiencia { get; set; } = "amason-clientes";
    public string Clave { get; set; } = ""; // mínimo 32 caracteres. En producción, por user-secrets o variable de entorno
    public int HorasValidez { get; set; } = 8;

    public SymmetricSecurityKey ClaveFirma() => new(Encoding.UTF8.GetBytes(Clave));
}

// Genera los tokens que usa la app MAUI.
public class GeneradorJwt(IOptions<OpcionesJwt> opciones)
{
    public (string Token, DateTime Expira) Generar(Usuario usuario)
    {
        var o = opciones.Value;
        var expira = DateTime.UtcNow.AddHours(o.HorasValidez);

        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(ClaimsUsuario.ParaJwt(usuario)),
            Expires = expira,
            Issuer = o.Emisor,
            Audience = o.Audiencia,
            SigningCredentials = new SigningCredentials(o.ClaveFirma(), SecurityAlgorithms.HmacSha256)
        };

        return (new JsonWebTokenHandler().CreateToken(descriptor), expira);
    }
}
