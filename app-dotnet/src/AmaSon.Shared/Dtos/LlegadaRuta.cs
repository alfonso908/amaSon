namespace AmaSon.Shared.Dtos;

public sealed record FinalizarRutaRequest(double Latitud, double Longitud);

public static class LlegadaRuta
{
    public static bool EnDestino(CoordenadaDto? posicion, CoordenadaDto? destino)
    {
        if (posicion is null || destino is null)
            return false;

        const double rad = Math.PI / 180;
        var lat = (destino.Latitud - posicion.Latitud) * rad;
        var lon = (destino.Longitud - posicion.Longitud) * rad;
        var a = Math.Pow(Math.Sin(lat / 2), 2) + Math.Cos(posicion.Latitud * rad)
            * Math.Cos(destino.Latitud * rad) * Math.Pow(Math.Sin(lon / 2), 2);
        return a >= 0 && 12_742_000 * Math.Asin(Math.Sqrt(Math.Min(a, 1))) <= 100;
    }
}
