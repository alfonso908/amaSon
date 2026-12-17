using AmaSon.Dominio.Entidades;
using Microsoft.AspNetCore.Identity;

namespace AmaSon.Aplicacion.Autenticacion;

/// <summary>
/// El de ASP.NET Identity, que además entiende las contraseñas en BCrypt ($2a$, $2b$, $2y$) que trae la base de datos
/// compartida del equipo. No las pasa al formato nuevo: otras partes del proyecto pueden seguir leyendo BCrypt
/// (está pendiente de decidir en equipo). Las contraseñas nuevas o cambiadas sí se guardan en el formato de Identity.
/// </summary>
public sealed class HasherCompatible : PasswordHasher<Usuario>
{
    public override PasswordVerificationResult VerifyHashedPassword(Usuario usuario, string hashedPassword, string providedPassword)
    {
        if (!hashedPassword.StartsWith("$2", StringComparison.Ordinal))
            return base.VerifyHashedPassword(usuario, hashedPassword, providedPassword);
        try
        {
            return BCrypt.Net.BCrypt.Verify(providedPassword, hashedPassword)
                ? PasswordVerificationResult.Success
                : PasswordVerificationResult.Failed;
        }
        catch (Exception ex) when (ex is BCrypt.Net.SaltParseException or ArgumentException)
        {
            return PasswordVerificationResult.Failed;   // un hash roto no deja entrar, pero tampoco da un error 500
        }
    }
}
