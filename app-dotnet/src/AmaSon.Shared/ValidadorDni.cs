namespace AmaSon.Shared;

// DNI del receptor de una entrega a domicilio.
public static class ValidadorDni
{
    private const string Letras = "TRWAGMYFPDXBNJZSQVHLCKE";

    public static string Normalizar(string? dni) => (dni ?? "").ToUpperInvariant();

    // Solo el editor filtra el pegado. La API rechaza caracteres adicionales.
    public static string FiltrarEntrada(string? texto)
    {
        Span<char> dni = stackalloc char[9];
        var n = 0;
        foreach (var c in texto ?? "")
        {
            if (n < 8)
            {
                if (char.IsAsciiDigit(c)) dni[n++] = c;
            }
            else if (char.IsAsciiLetter(c))
            {
                dni[n++] = char.ToUpperInvariant(c);
                break;
            }
        }
        return new string(dni[..n]);
    }

    public static (string Texto, int Cursor) Editar(string anterior, string texto)
    {
        var limpio = FiltrarEntrada(texto);
        if (limpio == texto) return (limpio, limpio.Length);

        // Una inserción en medio no debe desplazar los números que ya cabían.
        var fin = texto.Length;
        var previo = anterior.Length;
        while (fin > 0 && previo > 0 && texto[fin - 1] == anterior[previo - 1])
        {
            fin--;
            previo--;
        }
        if (texto.Length > anterior.Length && anterior.Length >= 8 && previo < 8
            && texto[..fin].StartsWith(anterior[..previo], StringComparison.Ordinal))
            return (anterior, previo);
        return (limpio, Math.Min(limpio.Length, FiltrarEntrada(texto[..fin]).Length));
    }

    public static bool EsValido(string? dni) => Error(dni) == null;

    // Devuelve qué está mal (para enseñárselo al repartidor), o null si es correcto
    public static string? Error(string? dni)
    {
        dni = Normalizar(dni);
        if (dni.Length != 9 || !dni[..8].All(char.IsAsciiDigit) || !char.IsAsciiLetterUpper(dni[8]))
            return "El DNI debe tener ocho números y una letra.";
        var numero = dni[..8];
        var letra = dni[8];
        var correcta = Letras[int.Parse(numero) % 23];
        return letra == correcta ? null : $"La letra no corresponde a ese número (debería ser {correcta}).";
    }
}
