using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AmaSon.Aplicacion.Autenticacion;

public sealed class OpcionesJwt
{
    /// <summary>Secreto de firma (al menos 32 caracteres). Va en user-secrets o en una variable de entorno.</summary>
    public string Clave { get; set; } = "";
    public string Emisor { get; set; } = "amason-api";
    public string Audiencia { get; set; } = "amason-web";
    public int MinutosAcceso { get; set; } = 15;
    public int DiasRefresh { get; set; } = 7;
    public int MinutosRecuperacion { get; set; } = 30;

    public SymmetricSecurityKey ClaveFirma()
    {
        if (Encoding.UTF8.GetByteCount(Clave) < 32)
            throw new InvalidOperationException("Jwt:Clave debe tener al menos 32 caracteres (user-secrets o variable de entorno).");
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Clave));
    }
}

public enum PropositoToken { Acceso, Refresh, Recuperacion }

public sealed record TokenEmitido(string Token, DateTime Expira);

public sealed record TokenValidado(int IdUsuario, string? Sello);

/// <summary>
/// Tokens firmados sin guardar en la base de datos (no hay tabla para ellos).
/// Todos llevan un sello del password_hash: si cambia la contraseña, dejan de valer.
/// Cada propósito tiene su audiencia, así que un refresh no sirve como token de acceso.
/// </summary>
public sealed class ServicioTokens(IOptions<OpcionesJwt> opciones)
{
    private readonly JsonWebTokenHandler _handler = new();
    private OpcionesJwt O => opciones.Value;

    public string Audiencia(PropositoToken p) => p switch
    {
        PropositoToken.Acceso => O.Audiencia,
        PropositoToken.Refresh => O.Audiencia + "-refresh",
        _ => O.Audiencia + "-recuperacion"
    };

    public TokenEmitido CrearAcceso(int idUsuario, string nombre, string rol, string passwordHash) =>
        Crear(PropositoToken.Acceso, TimeSpan.FromMinutes(O.MinutosAcceso), new()
        {
            ["sub"] = idUsuario.ToString(),
            ["name"] = nombre,
            ["role"] = rol,
            ["sello"] = Sello(passwordHash)
        });

    public TokenEmitido CrearRefresh(int idUsuario, string passwordHash) =>
        Crear(PropositoToken.Refresh, TimeSpan.FromDays(O.DiasRefresh), new()
        {
            ["sub"] = idUsuario.ToString(),
            ["sello"] = Sello(passwordHash)
        });

    public TokenEmitido CrearRecuperacion(int idUsuario, string passwordHash) =>
        Crear(PropositoToken.Recuperacion, TimeSpan.FromMinutes(O.MinutosRecuperacion), new()
        {
            ["sub"] = idUsuario.ToString(),
            ["sello"] = Sello(passwordHash)
        });

    public async Task<TokenValidado?> ValidarAsync(string token, PropositoToken proposito)
    {
        var resultado = await _handler.ValidateTokenAsync(token, Parametros(proposito));
        if (!resultado.IsValid || !int.TryParse(Claim(resultado.Claims, "sub"), out var id))
            return null;
        return new TokenValidado(id, Claim(resultado.Claims, "sello"));
    }

    private static string? Claim(IDictionary<string, object> claims, string nombre) =>
        claims.TryGetValue(nombre, out var valor) ? valor as string : null;

    public TokenValidationParameters Parametros(PropositoToken proposito) => new()
    {
        ValidIssuer = O.Emisor,
        ValidAudience = Audiencia(proposito),
        IssuerSigningKey = O.ClaveFirma(),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = "name",
        RoleClaimType = "role"
    };

    public static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public static string Sello(string passwordHash) =>
        Base64UrlEncoder.Encode(SHA256.HashData(Encoding.UTF8.GetBytes(passwordHash)))[..22];

    private TokenEmitido Crear(PropositoToken proposito, TimeSpan duracion, Dictionary<string, object> claims)
    {
        var expira = DateTime.UtcNow.Add(duracion);
        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = O.Emisor,
            Audience = Audiencia(proposito),
            Expires = expira,
            Claims = new Dictionary<string, object>(claims) { ["jti"] = Guid.NewGuid().ToString("N") },   // dos tokens del mismo segundo no coinciden (token_hash es único)
            SigningCredentials = new SigningCredentials(O.ClaveFirma(), SecurityAlgorithms.HmacSha256)
        });
        return new TokenEmitido(token, expira);
    }
}
