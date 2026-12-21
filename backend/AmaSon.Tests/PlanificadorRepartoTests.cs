using System.Diagnostics;
using AmaSon.Aplicacion.Logistica;

namespace AmaSon.Tests;

/// <summary>Qué vehículo lleva cada parada y en qué orden. No necesita la base de datos.</summary>
public class PlanificadorRepartoTests
{
    private static readonly (double, double) Almacen = (36.7196, -4.4200);
    private static readonly ParametrosReparto Optimizar = new();
    private static readonly ParametrosReparto Equilibrar = new(Criterio: CriterioReparto.Equilibrar);

    private static Parada En(int id, double lat, double lng, decimal kg = 1, bool atrasada = false) =>
        new(TipoParada.Paquete, id, (lat, lng), kg, $"P{id}", Atrasada: atrasada);

    private static Parada Recogida(int id, double lat, double lng, decimal kg = 1, string? franja = null) =>
        new(TipoParada.Recogida, id, (lat, lng), kg, $"P{id}", franja);

    private static Parada Devolucion(int id, double lat, double lng, decimal kg) =>
        new(TipoParada.Devolucion, id, (lat, lng), kg, $"D{id}");

    private static List<VehiculoLibre> Vehiculos(params decimal[] capacidades) =>
        [.. capacidades.Select((c, i) => new VehiculoLibre(i + 1, c))];

    private static int RutaDe(PropuestaReparto r, Parada p) => r.Rutas.FindIndex(x => x.Paradas.Any(y => y.Tipo == p.Tipo && y.Id == p.Id));

    private static List<Parada> AlAzar(Random azar, int n, decimal maxKg = 1) =>
        [.. Enumerable.Range(1, n).Select(i => En(i, 36.69 + azar.NextDouble() * .06, -4.46 + azar.NextDouble() * .08, 1 + (decimal)azar.Next((int)maxKg)))];

    /// <summary>Lo que se cumple siempre: cada parada una vez, sin pasar de la capacidad, y recogida antes que entrega en la misma ruta.</summary>
    private static void Comprobar(PropuestaReparto r, List<Parada> paradas, List<VehiculoLibre> vehiculos)
    {
        var todas = r.Rutas.SelectMany(x => x.Paradas).Concat(r.SinRuta.Select(x => x.Parada)).Select(p => (p.Tipo, p.Id)).ToList();
        Assert.Equal(paradas.Select(p => (p.Tipo, p.Id)).Order(), todas.Order());
        Assert.Equal(r.Rutas.Count, r.Rutas.Select(x => x.Vehiculo.Id).Distinct().Count());
        foreach (var ruta in r.Rutas)
        {
            Assert.True(ruta.CargaKg <= ruta.Vehiculo.CapacidadKg, $"La ruta del vehículo {ruta.Vehiculo.Id} lleva {ruta.CargaKg} kg de {ruta.Vehiculo.CapacidadKg}.");
            Assert.Equal(PlanificadorReparto.Carga(ruta.Paradas), ruta.CargaKg);
            Assert.Contains(ruta.Vehiculo, vehiculos);
            for (var i = 0; i < ruta.Paradas.Count; i++)
                if (ruta.Paradas[i].Tipo == TipoParada.Recogida)
                    Assert.Contains(ruta.Paradas.Skip(i + 1), p => p.Tipo == TipoParada.Paquete && p.Id == ruta.Paradas[i].Id);
        }
    }

    [Fact]
    public void Las_calles_de_al_lado_van_en_la_misma_furgoneta()
    {
        // Dos calles a unos 150 m, justo donde el reparto a partes iguales las separaría, y otras dos lejos
        var paradas = new List<Parada> { En(1, 36.7300, -4.4200), En(2, 36.7300, -4.4183), En(3, 36.7100, -4.4400), En(4, 36.7100, -4.4000) };

        var r = PlanificadorReparto.Repartir(Almacen, paradas, Vehiculos(100, 100, 100, 100), Equilibrar);

        Comprobar(r, paradas, Vehiculos(100, 100, 100, 100));
        Assert.Empty(r.SinRuta);
        Assert.Equal(RutaDe(r, paradas[0]), RutaDe(r, paradas[1]));
        Assert.NotEqual(RutaDe(r, paradas[2]), RutaDe(r, paradas[3]));
    }

    [Theory]
    [InlineData(CriterioReparto.Optimizar)]
    [InlineData(CriterioReparto.Equilibrar)]
    public void Nunca_hay_dos_paradas_cercanas_en_furgonetas_distintas(CriterioReparto criterio)
    {
        var azar = new Random(7);
        for (var vez = 0; vez < 30; vez++)
        {
            var paradas = AlAzar(azar, 30);
            var r = PlanificadorReparto.Repartir(Almacen, paradas, Vehiculos(100, 100, 100), new ParametrosReparto(Criterio: criterio));

            Comprobar(r, paradas, Vehiculos(100, 100, 100));
            Assert.Empty(r.SinRuta);
            foreach (var a in paradas)
                foreach (var b in paradas.Where(b => ZonasReparto.DistanciaKm(a, b) <= ZonasReparto.CercaKm))
                    Assert.Equal(RutaDe(r, a), RutaDe(r, b));
        }
    }

    [Fact]
    public void Ningun_vehiculo_pasa_de_su_carga_y_lo_atrasado_entra_antes()
    {
        var paradas = new List<Parada> { En(1, 36.73, -4.42, 8), En(2, 36.73, -4.42, 8), En(3, 36.70, -4.40, 8, true), En(4, 36.71, -4.45, 8, true) };

        var r = PlanificadorReparto.Repartir(Almacen, paradas, Vehiculos(10, 10), Optimizar);

        Comprobar(r, paradas, Vehiculos(10, 10));
        Assert.Equal([3, 4], r.Rutas.SelectMany(g => g.Paradas).Select(p => p.Id).Order());
        Assert.Equal([1, 2], r.SinRuta.Select(p => p.Parada.Id).Order());
        Assert.All(r.SinRuta, p => Assert.Equal(MotivoSinRuta.SinSitio, p.Motivo));
    }

    [Fact]
    public void La_capacidad_nunca_se_supera_con_pesos_y_flotas_al_azar()
    {
        var azar = new Random(11);
        for (var vez = 0; vez < 40; vez++)
        {
            var paradas = AlAzar(azar, 40, maxKg: 60);
            paradas.AddRange(Enumerable.Range(1, 5).Select(i => Devolucion(i, 36.69 + azar.NextDouble() * .06, -4.46 + azar.NextDouble() * .08, 1 + azar.Next(40))));
            var vehiculos = Vehiculos([.. Enumerable.Range(0, 1 + azar.Next(4)).Select(_ => (decimal)(40 + azar.Next(400)))]);
            var criterio = vez % 2 == 0 ? Optimizar : Equilibrar;

            var r = PlanificadorReparto.Repartir(Almacen, paradas, vehiculos, criterio);

            Comprobar(r, paradas, vehiculos);
            Assert.All(r.SinRuta, p => Assert.Contains(p.Motivo, new[] { MotivoSinRuta.SinSitio, MotivoSinRuta.DemasiadoPesado }));
        }
    }

    [Fact]
    public void Las_devoluciones_ocupan_sitio_en_el_vehiculo()
    {
        var paradas = new List<Parada> { En(1, 36.73, -4.42, 60), Devolucion(1, 36.731, -4.421, 50) };

        var r = PlanificadorReparto.Repartir(Almacen, paradas, Vehiculos(100), Optimizar);

        Comprobar(r, paradas, Vehiculos(100));
        Assert.Single(r.SinRuta);
    }

    [Fact]
    public void Dice_por_que_se_queda_algo_sin_ruta()
    {
        var paradas = new List<Parada> { En(1, 36.73, -4.42, 900), En(2, 36.70, -4.40, 5) };

        var pesado = PlanificadorReparto.Repartir(Almacen, paradas, Vehiculos(800, 40), Optimizar);
        var sinNadie = PlanificadorReparto.Repartir(Almacen, paradas, [], Optimizar);

        Assert.Equal(MotivoSinRuta.DemasiadoPesado, Assert.Single(pesado.SinRuta).Motivo);
        Assert.Equal(2, Assert.Single(pesado.Rutas).Paradas.Single().Id);
        Assert.All(sinNadie.SinRuta, p => Assert.Equal(MotivoSinRuta.SinVehiculos, p.Motivo));
        Assert.Empty(sinNadie.Rutas);
    }

    [Fact]
    public void Se_recoge_antes_de_entregar_y_en_la_misma_ruta_con_las_franjas_en_orden()
    {
        // El paquete 1 se recoge por la mañana lejos de donde se entrega; el 2, por la tarde; el 3 está atrasado
        var paradas = new List<Parada>
        {
            Recogida(1, 36.74, -4.38, 5, "manana"), En(1, 36.70, -4.46, 5),
            Recogida(2, 36.70, -4.45, 5, "tarde"), En(2, 36.74, -4.39, 5),
            En(3, 36.72, -4.43, 5, atrasada: true), En(4, 36.71, -4.41), En(5, 36.73, -4.44),
        };

        var r = PlanificadorReparto.Repartir(Almacen, paradas, Vehiculos(100, 100), Equilibrar);

        Comprobar(r, paradas, Vehiculos(100, 100));
        Assert.Equal(RutaDe(r, paradas[0]), RutaDe(r, paradas[1]));
        Assert.Equal(RutaDe(r, paradas[2]), RutaDe(r, paradas[3]));
        var ruta3 = r.Rutas[RutaDe(r, paradas[4])].Paradas;
        Assert.Equal(3, ruta3[0].Id);
        var ruta1 = r.Rutas[RutaDe(r, paradas[0])].Paradas;
        var recogida1 = ruta1.FindIndex(p => p.Tipo == TipoParada.Recogida && p.Id == 1);
        Assert.True(recogida1 <= (ruta1[0].Atrasada ? 1 : 0), "La recogida de mañana va la primera, después de lo atrasado.");
    }

    [Fact]
    public void Con_optimizar_usa_las_menos_furgonetas_y_con_equilibrar_reparte_el_trabajo()
    {
        var paradas = AlAzar(new Random(3), 24, maxKg: 10);
        var vehiculos = Vehiculos(800, 800, 800, 800);

        var optimizado = PlanificadorReparto.Repartir(Almacen, paradas, vehiculos, Optimizar);
        var equilibrado = PlanificadorReparto.Repartir(Almacen, paradas, vehiculos, Equilibrar);

        Comprobar(optimizado, paradas, vehiculos);
        Comprobar(equilibrado, paradas, vehiculos);
        Assert.Single(optimizado.Rutas);
        Assert.Equal(4, equilibrado.Rutas.Count);
        var minutos = equilibrado.Rutas.Select(x => x.Minutos).ToList();
        Assert.True(minutos.Max() - minutos.Min() <= 30, $"Duraciones: {string.Join(", ", minutos)}");
        Assert.True(optimizado.Rutas.Sum(x => x.DistanciaKm) < equilibrado.Rutas.Sum(x => x.DistanciaKm));
    }

    [Fact]
    public void Con_optimizar_abre_otra_furgoneta_si_una_no_acaba_en_la_jornada()
    {
        // 80 paradas a 5 minutos son más de 6 horas sin contar el camino: con una jornada de 4 horas hacen falta varias
        var paradas = AlAzar(new Random(5), 80);
        var vehiculos = Vehiculos(800, 800, 800, 800);
        var corta = new ParametrosReparto(JornadaMinutos: 240);

        var r = PlanificadorReparto.Repartir(Almacen, paradas, vehiculos, corta);

        Comprobar(r, paradas, vehiculos);
        Assert.InRange(r.Rutas.Count, 2, 4);
        Assert.All(r.Rutas, x => Assert.True(x.Minutos <= corta.JornadaMinutos, $"{x.Minutos} min"));
    }

    [Fact]
    public void El_orden_es_el_mas_corto_en_rutas_pequenas()
    {
        var azar = new Random(13);
        for (var vez = 0; vez < 20; vez++)
        {
            var paradas = AlAzar(azar, 7);
            var orden = PlanificadorReparto.Ordenar(Almacen, paradas);
            var optimo = Permutaciones(paradas).Min(p => PlanificadorReparto.LongitudKm(Almacen, p));

            Assert.Equal(paradas.Select(p => p.Id).Order(), orden.Select(p => p.Id).Order());
            Assert.True(PlanificadorReparto.LongitudKm(Almacen, orden) <= optimo * 1.05, "El orden se aleja más de un 5 % del óptimo.");
        }
    }

    [Fact]
    public void Reparte_muchas_paradas_en_poco_tiempo()
    {
        var paradas = AlAzar(new Random(17), 400, maxKg: 20);
        var vehiculos = Vehiculos(800, 800, 800, 1000, 800, 800, 800, 800, 800, 800);
        var reloj = Stopwatch.StartNew();

        var r = PlanificadorReparto.Repartir(Almacen, paradas, vehiculos, Optimizar);

        Comprobar(r, paradas, vehiculos);
        Assert.True(reloj.Elapsed < TimeSpan.FromSeconds(10), $"Ha tardado {reloj.Elapsed}.");
    }

    private static IEnumerable<List<Parada>> Permutaciones(List<Parada> paradas) =>
        paradas.Count <= 1 ? [paradas] : paradas.SelectMany(p => Permutaciones([.. paradas.Where(x => x != p)]).Select(resto => (List<Parada>)[p, .. resto]));
}
