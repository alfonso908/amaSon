using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Dominio.Entidades;
using Microsoft.AspNetCore.Identity;

namespace AmaSon.Tests;

public class HasherCompatibleTests
{
    private readonly HasherCompatible hasher = new();

    [Fact]
    public void Entiende_bcrypt_sin_cambiarla()
    {
        var bcrypt = BCrypt.Net.BCrypt.HashPassword("Amason2026!", 10);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(new Usuario(), bcrypt, "Amason2026!"));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(new Usuario(), bcrypt, "otra"));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(new Usuario(), "$2a$10$roto", "Amason2026!"));
    }

    [Fact]
    public void Las_de_identity_siguen_igual()
    {
        var hash = hasher.HashPassword(new Usuario(), "Amason2026!");
        Assert.StartsWith("AQAAAA", hash);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(new Usuario(), hash, "Amason2026!"));
    }
}
