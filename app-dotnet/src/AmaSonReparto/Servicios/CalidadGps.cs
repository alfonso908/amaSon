namespace AmaSonReparto.Servicios;

internal static class CalidadGps
{
    internal static bool Coordenadas(double lat, double lon) =>
        lat is >= -90 and <= 90 && lon is >= -180 and <= 180;

    // Dos lecturas pueden discrepar hasta 60 m por precisión. Tras caducar se toma un origen nuevo.
    internal static bool DesplazamientoPlausible(double metros, TimeSpan intervalo) =>
        intervalo > TimeSpan.Zero && metros >= 0 && metros <= 60 + 55 * intervalo.TotalSeconds;

    internal static bool Reciente(DateTimeOffset lectura, DateTimeOffset ahora) =>
        (ahora - lectura).TotalSeconds is >= -2 and <= 20;

    internal static bool Fiable(double lat, double lon, double? precision, DateTimeOffset lectura, DateTimeOffset ahora) =>
        Coordenadas(lat, lon) && precision is > 0 and <= 30 && Reciente(lectura, ahora);
}
