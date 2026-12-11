using System.Text.RegularExpressions;

namespace AmaSon.Aplicacion.Comun;

public static partial class Validaciones
{
    private const string LetrasDni = "TRWAGMYFPDXBNJZSQVHLCKE";

    /// <summary>DNI (8 cifras y letra) o NIE (X, Y o Z, 7 cifras y letra), con la letra de control correcta.</summary>
    public static bool EsDniONie(string? valor)
    {
        var v = valor?.Trim().ToUpperInvariant();
        if (v is null || !DniONie().IsMatch(v)) return false;
        var numero = v[0] switch { 'X' => "0" + v[1..8], 'Y' => "1" + v[1..8], 'Z' => "2" + v[1..8], _ => v[..8] };
        return LetrasDni[int.Parse(numero) % 23] == v[8];
    }

    /// <summary>CIF de empresa: letra de tipo, 7 cifras y un carácter de control.</summary>
    public static bool EsCif(string? valor) => valor is not null && Cif().IsMatch(valor.Trim().ToUpperInvariant());

    public static bool EsCodigoPostal(string? valor) => valor is not null && CodigoPostal().IsMatch(valor.Trim());

    public static bool EsEmail(string? valor) => valor is not null && valor.Length <= 150 && Email().IsMatch(valor.Trim());

    public static string? Limpio(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    [GeneratedRegex(@"^([0-9]{8}|[XYZ][0-9]{7})[A-Z]$")]
    private static partial Regex DniONie();

    [GeneratedRegex(@"^[ABCDEFGHJNPQRSUVW][0-9]{7}[0-9A-J]$")]
    private static partial Regex Cif();

    [GeneratedRegex(@"^[0-9]{5}$")]
    private static partial Regex CodigoPostal();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex Email();
}

public static class Geo
{
    /// <summary>Distancia en línea recta (fórmula del haversine), en km.</summary>
    public static double DistanciaKm(double lat1, double lng1, double lat2, double lng2)
    {
        const double radioTierra = 6371.0;
        double Rad(double g) => g * Math.PI / 180;
        var dLat = Rad(lat2 - lat1);
        var dLng = Rad(lng2 - lng1);
        var a = Math.Pow(Math.Sin(dLat / 2), 2) + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Pow(Math.Sin(dLng / 2), 2);
        return 2 * radioTierra * Math.Asin(Math.Sqrt(a));
    }
}
