namespace AmaSon.Shared.Dtos;

// Escanear la etiqueta de un paquete: el QR que crea la web al hacer el pedido (paquete.codigo_qr) o, si está
// dañado, el número de seguimiento impreso al lado (paquete.numero_seguimiento, "AMS000000001").

// POST api/reparto/escanear
public sealed record EscanearRequest(string? Codigo);

public enum AccionEscaneo
{
    Cargado = 0,    // Sale del almacén: está en la furgoneta
    EnReparto = 1,  // Se ha cargado con la ruta ya en marcha
    Recogida = 2,   // Era una devolución: se la lleva el repartidor
    Entregar = 3    // Ya estaba en reparto: no cambia nada, hay que abrir su entrega en el mapa
}

public sealed record EscaneoDto(int IdPaquete, string Numero, AccionEscaneo Accion);

public static class CodigoPaquete
{
    public const int Maximo = 64;   // Lo que mide paquete.codigo_qr

    public static bool EsValido(string? leido) => leido?.Trim().Length is > 0 and <= Maximo;

    // ¿Lo leído es la etiqueta de este paquete? Vale el QR o el número, en mayúsculas o en minúsculas.
    public static bool Es(string? leido, string codigoQr, string? numero)
    {
        var texto = leido?.Trim();
        return !string.IsNullOrEmpty(texto)
            && (texto.Equals(codigoQr, StringComparison.OrdinalIgnoreCase)
                || texto.Equals(numero, StringComparison.OrdinalIgnoreCase));
    }

    // El número de seguimiento completo a partir de lo que dicta alguien: entero (AMS000000011),
    // sin los ceros (AMS11) o solo la cifra (11). Null si no tiene esa forma (por ejemplo, el QR).
    public static string? NumeroCompleto(string? leido)
    {
        var texto = leido?.Replace(" ", "").Trim().ToUpperInvariant() ?? "";
        if (texto.StartsWith("AMS", StringComparison.Ordinal))
            texto = texto[3..];
        return texto.Length is > 0 and <= 9 && texto.All(char.IsAsciiDigit) ? "AMS" + texto.PadLeft(9, '0') : null;
    }

    // La cifra sola (11) puede ser también el id del paquete
    public static int? Id(string? leido) =>
        int.TryParse(leido?.Trim(), System.Globalization.NumberStyles.None, null, out var id) && id > 0 ? id : null;
}
