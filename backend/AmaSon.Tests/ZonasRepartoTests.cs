using AmaSon.Aplicacion.Logistica;

namespace AmaSon.Tests;

/// <summary>Qué furgoneta lleva cada parada. No necesita la base de datos.</summary>
public class ZonasRepartoTests
{
    private static readonly (double, double) Almacen = (36.7196, -4.4200);

    private static Parada En(int id, double lat, double lng, decimal kg = 1, bool atrasada = false) =>
        new(TipoParada.Paquete, id, (lat, lng), kg, $"P{id}", Atrasada: atrasada);

    private static int RutaDe(List<List<Parada>> grupos, int id) => grupos.FindIndex(g => g.Any(p => p.Id == id));

    [Fact]
    public void Las_calles_de_al_lado_van_en_la_misma_furgoneta()
    {
        // Dos calles a unos 150 m, justo donde el reparto a partes iguales las separaría, y otras dos lejos
        var paradas = new List<Parada> { En(1, 36.7300, -4.4200), En(2, 36.7300, -4.4183), En(3, 36.7100, -4.4400), En(4, 36.7100, -4.4000) };

        var (grupos, sinSitio) = ZonasReparto.Repartir(Almacen, paradas, [100, 100, 100, 100]);

        Assert.Empty(sinSitio);
        Assert.Equal(4, grupos.Sum(g => g.Count));
        Assert.Equal(RutaDe(grupos, 1), RutaDe(grupos, 2));
        Assert.NotEqual(RutaDe(grupos, 3), RutaDe(grupos, 4));
    }

    [Fact]
    public void Nunca_hay_dos_paradas_cercanas_en_furgonetas_distintas()
    {
        var azar = new Random(7);
        for (var vez = 0; vez < 50; vez++)
        {
            var paradas = Enumerable.Range(1, 30).Select(i => En(i, 36.70 + azar.NextDouble() * .05, -4.45 + azar.NextDouble() * .06)).ToList();
            var (grupos, sinSitio) = ZonasReparto.Repartir(Almacen, paradas, [100, 100, 100]);

            Assert.Empty(sinSitio);
            Assert.Equal(Enumerable.Range(1, 30), grupos.SelectMany(g => g).Select(p => p.Id).Order());
            foreach (var a in paradas)
                foreach (var b in paradas.Where(b => ZonasReparto.DistanciaKm(a, b) <= ZonasReparto.CercaKm))
                    Assert.Equal(RutaDe(grupos, a.Id), RutaDe(grupos, b.Id));
        }
    }

    [Fact]
    public void Ningun_vehiculo_pasa_de_su_carga_y_lo_atrasado_entra_antes()
    {
        var paradas = new List<Parada> { En(1, 36.73, -4.42, 8), En(2, 36.73, -4.42, 8), En(3, 36.70, -4.40, 8, true), En(4, 36.71, -4.45, 8, true) };

        var (grupos, sinSitio) = ZonasReparto.Repartir(Almacen, paradas, [10, 10]);

        Assert.All(grupos, g => Assert.True(g.Sum(p => p.PesoKg) <= 10));
        Assert.Equal([3, 4], grupos.SelectMany(g => g).Select(p => p.Id).Order());
        Assert.Equal([1, 2], sinSitio.Select(p => p.Id).Order());
    }
}
