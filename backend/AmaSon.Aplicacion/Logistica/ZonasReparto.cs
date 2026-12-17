using AmaSon.Aplicacion.Comun;

namespace AmaSon.Aplicacion.Logistica;

/// <param name="Atrasada">Se quedó sin entregar en la ruta de otro día: va antes que las demás.</param>
public sealed record Parada(string Tipo, int Id, (double Lat, double Lng) Punto, decimal PesoKg, string Numero, string? Franja = null, bool Atrasada = false);

/// <summary>
/// Qué furgoneta lleva cada parada. Las que están cerca (la misma calle o la de al lado) van siempre en la misma:
/// no se manda a dos repartidores al mismo sitio.
/// </summary>
public static class ZonasReparto
{
    /// <summary>Hasta esta distancia, en línea recta, dos paradas son de la misma zona.</summary>
    public const double CercaKm = 0.3;

    public static double DistanciaKm(Parada a, Parada b) => Geo.DistanciaKm(a.Punto.Lat, a.Punto.Lng, b.Punto.Lat, b.Punto.Lng);

    /// <summary>
    /// Junta las paradas cercanas en zonas y las reparte por su ángulo alrededor del almacén, en partes parecidas y sin pasar
    /// de la carga de cada vehículo. Una zona solo se divide si no cabe entera en ningún vehículo.
    /// Si no hay sitio para todo, entra antes lo atrasado.
    /// </summary>
    public static (List<List<Parada>> Grupos, List<Parada> SinSitio) Repartir(
        (double Lat, double Lng) origen, List<Parada> paradas, List<decimal> capacidades)
    {
        if (capacidades.Count == 0) return ([], paradas);
        var resultado = Barrer(origen, paradas, capacidades);
        if (!resultado.SinSitio.Any(p => p.Atrasada)) return resultado;

        var (grupos, sinSitio) = Barrer(origen, paradas.Where(p => p.Atrasada).ToList(), capacidades);
        foreach (var zona in Zonas(paradas.Where(p => !p.Atrasada).ToList(), capacidades.Max()))
            if (!Colocar(zona, grupos, capacidades)) sinSitio.AddRange(zona);
        return (grupos, sinSitio);
    }

    private static (List<List<Parada>> Grupos, List<Parada> SinSitio) Barrer(
        (double Lat, double Lng) origen, List<Parada> paradas, List<decimal> capacidades)
    {
        var grupos = capacidades.Select(_ => new List<Parada>()).ToList();
        var sinSitio = new List<Parada>();
        var porRuta = Math.Ceiling(paradas.Count / (double)capacidades.Count);
        var zonas = Zonas(paradas, capacidades.Max())
            .OrderBy(z => Math.Atan2(z.Average(p => p.Punto.Lat) - origen.Lat, z.Average(p => p.Punto.Lng) - origen.Lng))
            .ThenBy(z => z.Min(p => p.Id));
        var i = 0;
        foreach (var zona in zonas)
        {
            // Se pasa a la siguiente ruta cuando más de media zona sobraría en esta
            while (i < grupos.Count && (!Cabe(zona, grupos[i], capacidades[i])
                || (i < grupos.Count - 1 && grupos[i].Count > 0 && grupos[i].Count + zona.Count / 2.0 > porRuta))) i++;
            if (i < grupos.Count) grupos[i].AddRange(zona);
            else
            {
                if (!Colocar(zona, grupos, capacidades)) sinSitio.AddRange(zona);
                i = grupos.Count - 1;
            }
        }
        return (grupos, sinSitio);
    }

    /// <summary>En la ruta con sitio que pasa más cerca. Si no cabe entera en ninguna, parada a parada.</summary>
    private static bool Colocar(List<Parada> zona, List<List<Parada>> grupos, List<decimal> capacidades)
    {
        var mejor = Enumerable.Range(0, grupos.Count).Where(i => Cabe(zona, grupos[i], capacidades[i]))
            .OrderBy(i => grupos[i].Count == 0 ? double.MaxValue : grupos[i].Min(a => zona.Min(b => DistanciaKm(a, b))))
            .Select(i => (int?)i).FirstOrDefault();
        if (mejor is { } ruta)
        {
            grupos[ruta].AddRange(zona);
            return true;
        }
        if (zona.Count == 1) return false;
        zona.RemoveAll(p => Colocar([p], grupos, capacidades));
        return zona.Count == 0;
    }

    private static bool Cabe(List<Parada> zona, List<Parada> grupo, decimal capacidad) => Carga(zona) + Carga(grupo) <= capacidad;

    private static decimal Carga(List<Parada> paradas) => paradas.Sum(p => p.PesoKg);

    /// <summary>Paradas encadenadas por cercanía: cada una está a menos de CercaKm de otra de su zona.</summary>
    private static List<List<Parada>> Zonas(List<Parada> paradas, decimal capacidadMaxima)
    {
        var quedan = paradas.OrderBy(p => p.Id).ToList();
        var zonas = new List<List<Parada>>();
        while (quedan.Count > 0)
        {
            var zona = new List<Parada> { quedan[0] };
            quedan.RemoveAt(0);
            while (quedan.Count > 0)
            {
                // La más cercana a la zona que aún quepa en un vehículo
                var siguiente = quedan.Where(p => Carga(zona) + p.PesoKg <= capacidadMaxima)
                    .Select(p => (Parada: p, Distancia: zona.Min(z => DistanciaKm(z, p))))
                    .Where(x => x.Distancia <= CercaKm).OrderBy(x => x.Distancia).Select(x => x.Parada).FirstOrDefault();
                if (siguiente is null) break;
                zona.Add(siguiente);
                quedan.Remove(siguiente);
            }
            zonas.Add(zona);
        }
        return zonas;
    }
}
