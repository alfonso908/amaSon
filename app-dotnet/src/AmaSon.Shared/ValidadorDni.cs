namespace AmaSon.Shared;

// Comprueba que un DNI o NIE español es correcto (lo usan la app y la API).
//   DNI: 8 números + letra de control          → 12345678Z
//   NIE: X, Y o Z + 7 números + letra de control → X1234567L
// La letra de control es la del número dividido entre 23 (el resto) en la tabla oficial.
public static class ValidadorDni
{
    private const string Letras = "TRWAGMYFPDXBNJZSQVHLCKE";

    // Quita espacios y guiones y lo pasa a mayúsculas: "12345678-z" → "12345678Z"
    public static string Normalizar(string? dni) =>
        (dni ?? "").Trim().ToUpperInvariant().Replace("-", "").Replace(" ", "").Replace(".", "");

    public static bool EsValido(string? dni) => Error(dni) == null;

    // Devuelve qué está mal (para enseñárselo al repartidor), o null si es correcto
    public static string? Error(string? dni)
    {
        dni = Normalizar(dni);
        if (dni.Length == 0) return "Escribe el DNI o NIE.";
        if (dni.Length != 9) return "El DNI tiene 8 números y una letra (el NIE: X, Y o Z, 7 números y una letra).";

        // En el NIE, la primera letra cuenta como un número: X = 0, Y = 1, Z = 2
        var numero = dni[0] switch { 'X' => "0", 'Y' => "1", 'Z' => "2", _ => dni[0].ToString() } + dni[1..8];
        if (!numero.All(char.IsAsciiDigit)) return "El número del DNI o NIE no es correcto.";

        var letra = dni[8];
        if (!char.IsAsciiLetterUpper(letra)) return "Falta la letra al final del DNI o NIE.";

        var correcta = Letras[int.Parse(numero) % 23];
        return letra == correcta ? null : $"La letra no corresponde a ese número (debería ser {correcta}).";
    }
}
