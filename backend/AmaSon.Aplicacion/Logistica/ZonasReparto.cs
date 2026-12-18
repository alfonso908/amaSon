using AmaSon.Aplicacion.Comun;

namespace AmaSon.Aplicacion.Logistica;

/// <param name="Atrasada">Se quedó sin entregar en la ruta de otro día: va antes que las demás.</param>
public sealed record Parada(string Tipo, int Id, (double Lat, double Lng) Punto, decimal PesoKg, string Numero, string? Franja = null, bool Atrasada = false);

/// <summary>Cuándo dos paradas son de la misma zona: la misma calle o la de al lado. No se manda a dos repartidores al mismo sitio.</summary>
public static class ZonasReparto
{
    /// <summary>Hasta esta distancia, en línea recta, dos paradas son de la misma zona.</summary>
    public const double CercaKm = 0.3;

    public static double DistanciaKm(Parada a, Parada b) => Geo.DistanciaKm(a.Punto.Lat, a.Punto.Lng, b.Punto.Lat, b.Punto.Lng);
}
