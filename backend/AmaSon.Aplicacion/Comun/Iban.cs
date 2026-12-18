using System.Text.RegularExpressions;

namespace AmaSon.Aplicacion.Comun;

public static partial class Iban
{
    /// <summary>En mayúsculas y sin espacios, como se guarda; null si no se ha escrito.</summary>
    public static string? Limpio(string? valor) => Validaciones.Limpio(valor)?.Replace(" ", "").ToUpperInvariant();

    /// <summary>Con sus cifras de control bien calculadas; los españoles, además, de 24 caracteres.</summary>
    public static bool EsValido(string? valor) =>
        Limpio(valor) is { } v && Forma().IsMatch(v) && (!v.StartsWith("ES") || v.Length == 24) && Resto(v[4..] + v[..4]) == 1;

    /// <summary>Lo que se enseña en pantalla: el país y las cuatro últimas cifras.</summary>
    public static string Oculto(string iban) => $"{iban[..2]}** **** {iban[^4..]}";

    /// <summary>Resto al dividir entre 97 con las letras como números (A = 10 … Z = 35).</summary>
    internal static int Resto(string v) =>
        v.Aggregate(0, (r, c) => char.IsAsciiDigit(c) ? (r * 10 + c - '0') % 97 : (r * 100 + c - 'A' + 10) % 97);

    [GeneratedRegex("^[A-Z]{2}[0-9]{2}[A-Z0-9]{11,30}$")]
    private static partial Regex Forma();
}
