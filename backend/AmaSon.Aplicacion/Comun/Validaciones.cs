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

    /// <summary>Cinco cifras que empiezan por una provincia (01 a 52).</summary>
    public static bool EsCodigoPostal(string? valor) => valor is not null && CodigoPostal().IsMatch(valor.Trim());

    /// <summary>De 9 a 15 cifras, con prefijo si lo lleva. Se admiten espacios, puntos, guiones y paréntesis.</summary>
    public static bool EsTelefono(string? valor) =>
        valor is not null && Telefono().IsMatch(valor.Trim()) && valor.Count(char.IsAsciiDigit) is >= 9 and <= 15;

    /// <summary>Teléfono limpio, o null si no se ha escrito. Si no vale, error.</summary>
    public static string? TelefonoLimpio(string? valor)
    {
        var limpio = Limpio(valor);
        if (limpio is not null && (limpio.Length > 20 || !EsTelefono(limpio)))
            throw new ExcepcionNegocio(400, "Escribe un teléfono válido, por ejemplo 600 123 456.");
        return limpio;
    }

    public static bool EsEmail(string? valor) => valor is not null && valor.Length <= 150 && Email().IsMatch(valor.Trim());

    public static string? Limpio(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    [GeneratedRegex(@"^([0-9]{8}|[XYZ][0-9]{7})[A-Z]$")]
    private static partial Regex DniONie();

    [GeneratedRegex(@"^[ABCDEFGHJNPQRSUVW][0-9]{7}[0-9A-J]$")]
    private static partial Regex Cif();

    [GeneratedRegex(@"^(0[1-9]|[1-4][0-9]|5[0-2])[0-9]{3}$")]
    private static partial Regex CodigoPostal();

    [GeneratedRegex(@"^\+?[0-9 ().-]+$")]
    private static partial Regex Telefono();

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

/// <summary>
/// Un recorrido como línea quebrada entre paradas. Para distancias de una ciudad basta con proyectar
/// en un plano local (error despreciable en pocos km).
/// </summary>
public sealed class Recorrido
{
    private const double KmPorGradoLat = 110.574;
    private readonly (double Lat, double Lng)[] puntos;
    private readonly double[] acumulado;
    private readonly double kmPorGradoLng;

    public Recorrido(IReadOnlyList<(double Lat, double Lng)> puntos)
    {
        if (puntos.Count == 0) throw new ArgumentException("El recorrido no tiene puntos.", nameof(puntos));
        this.puntos = [.. puntos];
        kmPorGradoLng = 111.320 * Math.Cos(puntos[0].Lat * Math.PI / 180);
        acumulado = new double[puntos.Count];
        for (var i = 1; i < puntos.Count; i++)
            acumulado[i] = acumulado[i - 1] + Plano(puntos[i - 1], puntos[i]);
    }

    /// <summary>Lee el JSON de ruta.recorrido_previsto: [[lat, lng], ...]. Null si está vacío o mal formado.</summary>
    public static Recorrido? DesdeJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var p = System.Text.Json.JsonSerializer.Deserialize<double[][]>(json);
            return p is { Length: > 0 } && p.All(x => x.Length == 2) ? new Recorrido([.. p.Select(x => (x[0], x[1]))]) : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    public int Paradas => puntos.Length;
    public double LongitudKm => acumulado[^1];
    public IReadOnlyList<(double Lat, double Lng)> Puntos => puntos;

    /// <summary>Km desde la salida hasta la parada i (0 es la salida).</summary>
    public double KmHastaParada(int i) => acumulado[Math.Clamp(i, 0, puntos.Length - 1)];

    /// <summary>El punto que está a "km" desde la salida, siguiendo el recorrido.</summary>
    public (double Lat, double Lng) PuntoEn(double km)
    {
        if (km <= 0 || puntos.Length == 1) return puntos[0];
        if (km >= LongitudKm) return puntos[^1];
        var i = Array.FindIndex(acumulado, a => a >= km);
        var tramo = acumulado[i] - acumulado[i - 1];
        var t = tramo == 0 ? 0 : (km - acumulado[i - 1]) / tramo;
        var (a, b) = (puntos[i - 1], puntos[i]);
        return (a.Lat + (b.Lat - a.Lat) * t, a.Lng + (b.Lng - a.Lng) * t);
    }

    /// <summary>
    /// El punto del recorrido más cercano: cuántos km lleva recorridos y a qué distancia está de la ruta.
    /// "desdeKm" evita que, en un recorrido de ida y vuelta, la vuelta al almacén se confunda con la salida.
    /// </summary>
    public (double Km, double DistanciaKm) Proyectar(double lat, double lng, double desdeKm = 0)
    {
        if (puntos.Length == 1) return (0, Plano(puntos[0], (lat, lng)));
        (double Km, double Distancia) mejor = (0, double.MaxValue);
        for (var i = 1; i < puntos.Length; i++)
        {
            if (acumulado[i] < desdeKm) continue;
            var (a, b) = (puntos[i - 1], puntos[i]);
            var (ax, ay) = (0.0, 0.0);
            var (bx, by) = ((b.Lng - a.Lng) * kmPorGradoLng, (b.Lat - a.Lat) * KmPorGradoLat);
            var (px, py) = ((lng - a.Lng) * kmPorGradoLng, (lat - a.Lat) * KmPorGradoLat);
            var largo2 = bx * bx + by * by;
            var t = largo2 == 0 ? 0 : Math.Clamp((px * bx + py * by) / largo2, 0, 1);
            var d = Math.Sqrt(Math.Pow(px - (ax + bx * t), 2) + Math.Pow(py - (ay + by * t), 2));
            if (d < mejor.Distancia) mejor = (acumulado[i - 1] + Math.Sqrt(largo2) * t, d);
        }
        return mejor;
    }

    private double Plano((double Lat, double Lng) a, (double Lat, double Lng) b) =>
        Math.Sqrt(Math.Pow((b.Lng - a.Lng) * kmPorGradoLng, 2) + Math.Pow((b.Lat - a.Lat) * KmPorGradoLat, 2));
}
