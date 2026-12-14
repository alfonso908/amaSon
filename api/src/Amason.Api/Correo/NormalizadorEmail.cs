namespace Amason.Api.Correo;

// Convierte un email a su forma canónica para comparar. Es la MISMA regla que la columna
// email_base y la función fn_correo_base de la base de datos (esquema v11):
//   · siempre: minúsculas y sin lo que va tras '+'   Ana+Promo@Empresa.es -> ana@empresa.es
//   · en Gmail, además, sin puntos                   Juan.Amason+Logistica@Gmail.com -> juanamason@gmail.com
public static class NormalizadorEmail
{
    public static string Normalizar(string email)
    {
        if (!TryNormalizar(email, out var normalizado))
            throw new ArgumentException($"Email no válido: '{email}'", nameof(email));
        return normalizado;
    }

    public static bool TryNormalizar(string? email, out string normalizado)
    {
        normalizado = "";
        if (string.IsNullOrWhiteSpace(email)) return false;

        var partes = email.Trim().ToLowerInvariant().Split('@');
        if (partes.Length != 2 || partes[0].Length == 0 || partes[1].Length == 0 || !partes[1].Contains('.'))
            return false;

        var usuario = partes[0];
        var dominio = partes[1];

        var mas = usuario.IndexOf('+');
        if (mas >= 0) usuario = usuario[..mas];

        if (dominio is "gmail.com" or "googlemail.com")
        {
            usuario = usuario.Replace(".", "");
            dominio = "gmail.com";
        }
        if (usuario.Length == 0) return false;

        normalizado = $"{usuario}@{dominio}";
        return true;
    }
}
