using System.Text.RegularExpressions;

namespace Amason.Api.Correo;

// La única cuenta de Gmail por la que sale y entra el correo externo.
public class OpcionesCuentaEmpresa
{
    public string Email { get; set; } = "amason.empresa@gmail.com";
    public string Marca { get; set; } = "amaSón";        // nombre visible: "Juan Pérez · amaSón"
    public string PasswordAplicacion { get; set; } = ""; // SOLO por user-secrets o variable de entorno
}

// Direcciones de la empresa y etiquetas "+juan".
// La etiqueta solo sirve para saber A QUIÉN ENTREGAR un correo que llega, nunca para
// decidir si nos fiamos del remitente (eso lo decide PoliticaCorreo contra la BD).
public static partial class DireccionesEmpresa
{
    // amason.com NO es un dominio real: solo identifica las cuentas amaSón.
    public const string DominioInterno = "amason.com";

    // Letras minúsculas, números, '.', '-' y '_'; empieza y acaba por letra o número.
    [GeneratedRegex("^[a-z0-9]([a-z0-9._-]{0,62}[a-z0-9])?$")]
    private static partial Regex FormatoEtiqueta();

    // ¿Es una dirección @amason.com? Sirve para NO enviarla nunca por SMTP (regla 10),
    // nunca para dar permisos.
    public static bool EsDireccionInterna(string? email) =>
        NormalizadorEmail.TryNormalizar(email, out var normalizado) &&
        normalizado.EndsWith("@" + DominioInterno, StringComparison.Ordinal);

    public static bool EsEtiquetaValida(string? etiqueta) =>
        etiqueta is not null && FormatoEtiqueta().IsMatch(etiqueta);

    // juan.perez@amason.com -> "juan.perez"
    public static string EtiquetaDesdeEmail(string emailAmason)
    {
        if (!EsDireccionInterna(emailAmason))
            throw new ArgumentException($"No es una cuenta @{DominioInterno}: '{emailAmason}'", nameof(emailAmason));

        // Del email tal cual (sin normalizar), igual que el trigger trg_usuario_ins de la BD:
        // así "juan+algo@amason.com" no se convierte en "juan" sino que se rechaza
        var etiqueta = emailAmason.Trim().ToLowerInvariant().Split('@')[0];
        if (!EsEtiquetaValida(etiqueta))
            throw new ArgumentException($"El usuario '{etiqueta}' no sirve como etiqueta de correo", nameof(emailAmason));
        return etiqueta;
    }

    // ("amason.empresa@gmail.com", "juan") -> "amason.empresa+juan@gmail.com"
    public static string DireccionConEtiqueta(string cuentaEmpresa, string etiqueta)
    {
        if (!EsEtiquetaValida(etiqueta))
            throw new ArgumentException($"Etiqueta no válida: '{etiqueta}'", nameof(etiqueta));

        var arroba = cuentaEmpresa.IndexOf('@');
        return $"{cuentaEmpresa[..arroba]}+{etiqueta}@{cuentaEmpresa[(arroba + 1)..]}";
    }

    // "Amason.Empresa+Juan@gmail.com" -> "juan".
    // Null si la dirección no es la cuenta de empresa o no lleva una etiqueta válida.
    public static string? ExtraerEtiqueta(string cuentaEmpresa, string? direccion)
    {
        if (!NormalizadorEmail.TryNormalizar(direccion, out var normalizada) ||
            normalizada != NormalizadorEmail.Normalizar(cuentaEmpresa))
            return null;

        var usuario = direccion!.Trim().ToLowerInvariant().Split('@')[0];
        var mas = usuario.IndexOf('+');
        if (mas < 0) return null;

        var etiqueta = usuario[(mas + 1)..];
        return EsEtiquetaValida(etiqueta) ? etiqueta : null;
    }
}
