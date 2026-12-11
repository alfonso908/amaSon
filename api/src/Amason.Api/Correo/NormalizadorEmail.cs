namespace Amason.Api.Correo;

// Convierte un email a su forma canónica para comparar.
// En Gmail los puntos y lo que va tras '+' no cuentan:
//   Juan.Amason+Logistica@Gmail.com  ->  juanamason@gmail.com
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

        if (dominio is "gmail.com" or "googlemail.com")
        {
            var mas = usuario.IndexOf('+');
            if (mas >= 0) usuario = usuario[..mas];
            usuario = usuario.Replace(".", "");
            dominio = "gmail.com";
            if (usuario.Length == 0) return false;
        }

        normalizado = $"{usuario}@{dominio}";
        return true;
    }
}
