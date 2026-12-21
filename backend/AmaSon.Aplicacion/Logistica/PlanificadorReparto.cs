using AmaSon.Aplicacion.Comun;

namespace AmaSon.Aplicacion.Logistica;

/// <summary>
/// Optimizar: las menos furgonetas posibles y los menos km, sin pasar de la jornada.
/// Equilibrar: el trabajo repartido entre todos los repartidores libres.
/// </summary>
public enum CriterioReparto { Optimizar, Equilibrar }

public sealed record VehiculoLibre(int Id, decimal CapacidadKg);

/// <param name="JornadaMinutos">Lo que puede durar una ruta, ida y vuelta al almacén.</param>
public sealed record ParametrosReparto(double VelocidadKmh = 25, int MinutosPorParada = 5, int JornadaMinutos = 480,
    CriterioReparto Criterio = CriterioReparto.Optimizar);

/// <summary>Por qué una parada se queda sin ruta. Se lo explica a logística.</summary>
public static class MotivoSinRuta
{
    /// <summary>No se ha encontrado su dirección en el mapa.</summary>
    public const string SinMapa = "sin_mapa";
    /// <summary>Pesa más de lo que carga el mayor vehículo libre.</summary>
    public const string DemasiadoPesado = "demasiado_pesado";
    /// <summary>Los vehículos libres ya van llenos.</summary>
    public const string SinSitio = "sin_sitio";
    /// <summary>Ese día no hay repartidor con un vehículo libre.</summary>
    public const string SinVehiculos = "sin_vehiculos";
}

public sealed record ParadaSinRuta(Parada Parada, string Motivo);

/// <param name="Paradas">En el orden en que se hacen.</param>
public sealed record RutaPropuesta(VehiculoLibre Vehiculo, List<Parada> Paradas, decimal CargaKg, double DistanciaKm, int Minutos);

public sealed record PropuestaReparto(List<RutaPropuesta> Rutas, List<ParadaSinRuta> SinRuta);

/// <summary>
/// Reparte las paradas entre los vehículos libres y ordena cada ruta. No necesita la base de datos.
/// <list type="number">
/// <item>Unidades: las paradas a menos de <see cref="ZonasReparto.CercaKm"/> y la recogida de un paquete con su entrega van
/// siempre en el mismo vehículo. Una unidad solo se parte si no cabe en ningún vehículo o si llenaría media jornada.</item>
/// <item>Cuántos vehículos: con Optimizar, los mínimos con los que todo cabe y ninguna ruta pasa de la jornada; con Equilibrar, todos.</item>
/// <item>Barrido: las unidades, por su ángulo alrededor del almacén, en sectores con un trabajo parecido. Lo que no cabe en su
/// sector va a la ruta con sitio que pasa más cerca. Si falta sitio, entra antes lo atrasado.</item>
/// <item>Orden de cada ruta: la parada más cercana y después 2-opt y or-opt, sin entregar antes de recoger y respetando
/// lo atrasado primero, las recogidas de mañana y las de tarde.</item>
/// <item>Mejora: pasa unidades de una ruta a otra mientras baje el coste (km, horas extra y desequilibrio entre repartidores).</item>
/// </list>
/// La carga de un vehículo es la suma de lo que entrega y lo que recoge (devoluciones incluidas) y nunca pasa de su capacidad.
/// </summary>
public static class PlanificadorReparto
{
    /// <summary>Cuántas veces, como mucho, se prueba a mover una unidad de ruta. Acota el tiempo con muchas paradas.</summary>
    private const int MaxPruebas = 20_000;

    /// <summary>Lo que ocupa en el vehículo: cada paquete una vez (su recogida no suma otra vez) y cada devolución.</summary>
    public static decimal Carga(IEnumerable<Parada> paradas) => paradas.Where(p => p.Tipo != TipoParada.Recogida).Sum(p => p.PesoKg);

    public static int Minutos(double km, int paradas, ParametrosReparto p) => (int)Math.Round(km / p.VelocidadKmh * 60 + paradas * p.MinutosPorParada);

    /// <summary>Del almacén, por las paradas en ese orden, y vuelta al almacén.</summary>
    public static double LongitudKm((double Lat, double Lng) origen, IReadOnlyList<Parada> orden)
    {
        var km = 0.0;
        var aqui = origen;
        foreach (var p in orden)
        {
            km += Geo.DistanciaKm(aqui.Lat, aqui.Lng, p.Punto.Lat, p.Punto.Lng);
            aqui = p.Punto;
        }
        return km + Geo.DistanciaKm(aqui.Lat, aqui.Lng, origen.Lat, origen.Lng);
    }

    /// <summary>El mejor orden para hacer unas paradas saliendo del almacén y volviendo a él.</summary>
    public static List<Parada> Ordenar((double Lat, double Lng) origen, List<Parada> paradas)
    {
        var red = new Red(origen, paradas);
        return [.. red.Secuenciar(Enumerable.Range(0, paradas.Count)).Select(i => paradas[i])];
    }

    /// <param name="vehiculos">Los vehículos libres, con su repartidor, por orden de preferencia.</param>
    public static PropuestaReparto Repartir((double Lat, double Lng) origen, List<Parada> paradas, List<VehiculoLibre> vehiculos, ParametrosReparto p)
    {
        if (paradas.Count == 0) return new([], []);
        if (vehiculos.Count == 0) return new([], [.. paradas.Select(x => new ParadaSinRuta(x, MotivoSinRuta.SinVehiculos))]);

        var red = new Red(origen, paradas);
        var sinRuta = new List<ParadaSinRuta>();
        var unidades = Unidades(red, vehiculos.Max(v => v.CapacidadKg), p, sinRuta);
        if (unidades.Count == 0) return new([], sinRuta);

        Solucion? mejor = null;
        foreach (var k in CuantosVehiculos(red, unidades, vehiculos, p))
        {
            var s = Construir(red, unidades, vehiculos.Take(k).ToList(), p);
            if (mejor is null || s.EsMejorQue(mejor)) mejor = s;
            if (s.SinSitio.Count == 0 && s.MinutosExtra == 0) break;
        }

        sinRuta.AddRange(mejor!.SinSitio.SelectMany(u => u.Paradas).Select(i => new ParadaSinRuta(paradas[i], MotivoSinRuta.SinSitio)));
        var rutas = mejor.Rutas.Where(r => r.Orden.Count > 0).Select(r =>
        {
            var orden = r.Orden.Select(i => paradas[i]).ToList();
            return new RutaPropuesta(r.Vehiculo, orden, r.Peso, r.Km, Minutos(r.Km, orden.Count, p));
        }).ToList();
        return new(rutas, sinRuta);
    }

    // ---------------------------------------------------------------------

    /// <summary>Con Optimizar, de los mínimos que hacen falta por peso y por tiempo de parada hasta todos; con Equilibrar, todos.</summary>
    private static IEnumerable<int> CuantosVehiculos(Red red, List<Unidad> unidades, List<VehiculoLibre> vehiculos, ParametrosReparto p)
    {
        var maximo = Math.Min(vehiculos.Count, unidades.Count);
        if (p.Criterio == CriterioReparto.Equilibrar)
        {
            yield return maximo;
            yield break;
        }
        var peso = unidades.Sum(u => u.Peso);
        var porPeso = 1;
        for (var suma = vehiculos[0].CapacidadKg; suma < peso && porPeso < vehiculos.Count; porPeso++) suma += vehiculos[porPeso].CapacidadKg;
        var porTiempo = (int)Math.Ceiling(red.N * p.MinutosPorParada / (double)p.JornadaMinutos);
        for (var k = Math.Min(maximo, Math.Max(porPeso, porTiempo)); k <= maximo; k++) yield return k;
    }

    private static Solucion Construir(Red red, List<Unidad> unidades, List<VehiculoLibre> vehiculos, ParametrosReparto p)
    {
        var rutas = vehiculos.Select(v => new RutaEnObra(v)).ToList();
        var pendientes = Barrer(red, unidades, rutas, p);

        // Lo que no cabe en su sector, a la ruta con sitio que pasa más cerca; lo atrasado y lo más pesado, antes
        var sinSitio = new List<Unidad>();
        foreach (var u in pendientes.OrderByDescending(u => u.Atrasada).ThenByDescending(u => u.Peso).ThenBy(u => u.Clave))
            if (!Colocar(red, u, rutas)) sinSitio.Add(u);
        HacerSitioALoAtrasado(red, rutas, sinSitio);

        foreach (var r in rutas) red.Calcular(r);
        Mejorar(red, rutas, p);
        return new Solucion(rutas, sinSitio, p);
    }

    /// <summary>Sectores alrededor del almacén con un trabajo parecido, sin pasar de la carga de cada vehículo.</summary>
    private static List<Unidad> Barrer(Red red, List<Unidad> unidades, List<RutaEnObra> rutas, ParametrosReparto p)
    {
        var pendientes = new List<Unidad>();
        var porAngulo = unidades.OrderBy(u => u.Angulo).ThenBy(u => u.Clave).ToList();
        // Se empieza después del mayor hueco entre ángulos, para no partir un grupo de unidades por la mitad
        var corte = 0;
        var hueco = -1.0;
        for (var i = 0; i < porAngulo.Count; i++)
        {
            var antes = porAngulo[(i - 1 + porAngulo.Count) % porAngulo.Count].Angulo;
            var h = (porAngulo[i].Angulo - antes + 2 * Math.PI) % (2 * Math.PI);
            if (h > hueco) (hueco, corte) = (h, i);
        }
        porAngulo = [.. porAngulo.Skip(corte), .. porAngulo.Take(corte)];

        double Trabajo(Unidad u) => u.Paradas.Count * p.MinutosPorParada + red.D(-1, u.Paradas[0]) / p.VelocidadKmh * 60;
        var objetivo = porAngulo.Sum(Trabajo) / rutas.Count;
        var r = 0;
        var hecho = 0.0;
        foreach (var u in porAngulo)
        {
            // Se pasa a la siguiente ruta cuando más de media unidad sobraría en esta o cuando ya no cabe
            while (r < rutas.Count - 1 && rutas[r].Unidades.Count > 0
                   && (hecho + Trabajo(u) / 2 > objetivo || rutas[r].Peso + u.Peso > rutas[r].Vehiculo.CapacidadKg))
            {
                r++;
                hecho = 0;
            }
            if (rutas[r].Peso + u.Peso <= rutas[r].Vehiculo.CapacidadKg)
            {
                rutas[r].Anadir(u);
                hecho += Trabajo(u);
            }
            else pendientes.Add(u);
        }
        return pendientes;
    }

    /// <summary>En la ruta con sitio que pasa más cerca (una vacía cuenta la ida y la vuelta desde el almacén).</summary>
    private static bool Colocar(Red red, Unidad u, List<RutaEnObra> rutas)
    {
        var mejor = rutas.Where(r => r.Peso + u.Peso <= r.Vehiculo.CapacidadKg)
            .OrderBy(r => r.Unidades.Count == 0 ? 2 * red.D(-1, u.Paradas[0]) : red.Cercania(u, r.Unidades))
            .FirstOrDefault();
        mejor?.Anadir(u);
        return mejor is not null;
    }

    /// <summary>Si algo atrasado se ha quedado fuera, se le hace sitio sacando de una ruta lo que no está atrasado.</summary>
    private static void HacerSitioALoAtrasado(Red red, List<RutaEnObra> rutas, List<Unidad> sinSitio)
    {
        foreach (var u in sinSitio.Where(u => u.Atrasada).OrderByDescending(u => u.Peso).ToList())
        {
            var ruta = rutas.Where(r => r.Vehiculo.CapacidadKg - r.Unidades.Where(x => x.Atrasada).Sum(x => x.Peso) >= u.Peso)
                .OrderBy(r => r.Unidades.Count == 0 ? 2 * red.D(-1, u.Paradas[0]) : red.Cercania(u, r.Unidades)).FirstOrDefault();
            if (ruta is null) continue;
            // Salen primero las más lejanas a la atrasada
            foreach (var fuera in ruta.Unidades.Where(x => !x.Atrasada).OrderByDescending(x => red.Cercania(u, [x])).ToList())
            {
                if (ruta.Peso + u.Peso <= ruta.Vehiculo.CapacidadKg) break;
                ruta.Quitar(fuera);
                sinSitio.Add(fuera);
            }
            ruta.Anadir(u);
            sinSitio.Remove(u);
        }
        // Lo que ha salido busca sitio en otra ruta
        foreach (var u in sinSitio.Where(u => !u.Atrasada).OrderByDescending(u => u.Peso).ToList())
            if (Colocar(red, u, rutas)) sinSitio.Remove(u);
    }

    /// <summary>Pasa unidades a otra ruta mientras el coste total baje. Solo prueba las tres rutas que pasan más cerca.</summary>
    private static void Mejorar(Red red, List<RutaEnObra> rutas, ParametrosReparto p)
    {
        if (rutas.Count < 2) return;
        var pruebas = 0;
        var coste = Coste(rutas, p);
        for (var vuelta = 0; vuelta < 5; vuelta++)
        {
            var mejora = false;
            foreach (var a in rutas)
                foreach (var u in a.Unidades.ToList())
                {
                    var destinos = rutas.Where(b => b != a && b.Peso + u.Peso <= b.Vehiculo.CapacidadKg)
                        .OrderBy(b => b.Unidades.Count == 0 ? 2 * red.D(-1, u.Paradas[0]) : red.Cercania(u, b.Unidades)).Take(3);
                    foreach (var b in destinos)
                    {
                        if (++pruebas > MaxPruebas) return;
                        var (antesA, antesB) = (a.Copia(), b.Copia());
                        a.Quitar(u);
                        b.Anadir(u);
                        red.Calcular(a);
                        red.Calcular(b);
                        var nuevo = Coste(rutas, p);
                        if (nuevo < coste - 1e-6)
                        {
                            coste = nuevo;
                            mejora = true;
                            break;
                        }
                        a.Restaurar(antesA);
                        b.Restaurar(antesB);
                    }
                }
            if (!mejora) return;
        }
    }

    /// <summary>
    /// Km de todas las rutas, más las horas extra (cada minuto de más pesa como tres de conducción) y la diferencia entre la ruta más
    /// larga y la más corta (poco con Optimizar, como un km por cada minuto de conducción con Equilibrar).
    /// </summary>
    private static double Coste(List<RutaEnObra> rutas, ParametrosReparto p)
    {
        var kmPorMinuto = p.VelocidadKmh / 60;
        var usadas = rutas.Where(r => r.Orden.Count > 0).ToList();
        var km = usadas.Sum(r => r.Km);
        var extra = usadas.Sum(r => Math.Max(0, Minutos(r.Km, r.Orden.Count, p) - p.JornadaMinutos)) * kmPorMinuto * 3;
        var minutos = (p.Criterio == CriterioReparto.Equilibrar ? rutas : usadas).Select(r => Minutos(r.Km, r.Orden.Count, p)).DefaultIfEmpty(0).ToList();
        var peso = p.Criterio == CriterioReparto.Equilibrar ? 1.0 : 0.2;
        return km + extra + (minutos.Max() - minutos.Min()) * kmPorMinuto * peso;
    }

    /// <summary>Paradas que van siempre juntas: las cercanas y la recogida de un paquete con su entrega.</summary>
    private static List<Unidad> Unidades(Red red, decimal capacidadMaxima, ParametrosReparto p, List<ParadaSinRuta> sinRuta)
    {
        var maxParadas = Math.Max(1, p.JornadaMinutos / 2 / Math.Max(1, p.MinutosPorParada));
        var unidades = new List<Unidad>();
        foreach (var grupo in red.Grupos(cercanas: true))
        {
            if (Carga(grupo.Select(i => red.P[i])) <= capacidadMaxima && grupo.Count <= maxParadas)
            {
                unidades.Add(new Unidad(red, grupo));
                continue;
            }
            // Se parte por paquetes (la recogida con su entrega), juntando los cercanos mientras quepan
            var piezas = red.Grupos(cercanas: false, grupo).ToList();
            foreach (var pieza in piezas.Where(x => Carga(x.Select(i => red.P[i])) > capacidadMaxima).ToList())
            {
                sinRuta.AddRange(pieza.Select(i => new ParadaSinRuta(red.P[i], MotivoSinRuta.DemasiadoPesado)));
                piezas.Remove(pieza);
            }
            while (piezas.Count > 0)
            {
                var unidad = new List<int>(piezas[0]);
                piezas.RemoveAt(0);
                while (true)
                {
                    var siguiente = piezas.Where(x => Carga(unidad.Concat(x).Select(i => red.P[i])) <= capacidadMaxima && unidad.Count + x.Count <= maxParadas)
                        .Select(x => (Pieza: x, Km: x.Min(i => unidad.Min(j => red.D(i, j)))))
                        .Where(x => x.Km <= ZonasReparto.CercaKm).OrderBy(x => x.Km).Select(x => x.Pieza).FirstOrDefault();
                    if (siguiente is null) break;
                    unidad.AddRange(siguiente);
                    piezas.Remove(siguiente);
                }
                unidades.Add(new Unidad(red, unidad));
            }
        }
        return unidades;
    }

    // ---------------------------------------------------------------------

    private sealed class Unidad
    {
        public Unidad(Red red, List<int> paradas)
        {
            Paradas = [.. paradas.OrderBy(i => i)];
            Peso = Carga(Paradas.Select(i => red.P[i]));
            Atrasada = Paradas.Any(i => red.P[i].Atrasada);
            Clave = Paradas[0];
            var lat = Paradas.Average(i => red.P[i].Punto.Lat) - red.Origen.Lat;
            var lng = (Paradas.Average(i => red.P[i].Punto.Lng) - red.Origen.Lng) * Math.Cos(red.Origen.Lat * Math.PI / 180);
            Angulo = Math.Atan2(lat, lng);
        }

        public List<int> Paradas { get; }
        public decimal Peso { get; }
        public bool Atrasada { get; }
        public int Clave { get; }
        public double Angulo { get; }
    }

    private sealed class RutaEnObra(VehiculoLibre vehiculo)
    {
        public VehiculoLibre Vehiculo { get; } = vehiculo;
        public List<Unidad> Unidades { get; private set; } = [];
        public decimal Peso { get; private set; }
        public List<int> Orden { get; set; } = [];
        public double Km { get; set; }

        public void Anadir(Unidad u)
        {
            Unidades.Add(u);
            Peso += u.Peso;
        }

        public void Quitar(Unidad u)
        {
            if (Unidades.Remove(u)) Peso -= u.Peso;
        }

        public (List<Unidad>, decimal, List<int>, double) Copia() => ([.. Unidades], Peso, Orden, Km);

        public void Restaurar((List<Unidad> Unidades, decimal Peso, List<int> Orden, double Km) c) =>
            (Unidades, Peso, Orden, Km) = c;
    }

    private sealed class Solucion(List<RutaEnObra> rutas, List<Unidad> sinSitio, ParametrosReparto p)
    {
        public List<RutaEnObra> Rutas { get; } = rutas;
        public List<Unidad> SinSitio { get; } = sinSitio;
        public int MinutosExtra { get; } = rutas.Where(r => r.Orden.Count > 0).Sum(r => Math.Max(0, Minutos(r.Km, r.Orden.Count, p) - p.JornadaMinutos));
        private int Fuera => SinSitio.Sum(u => u.Paradas.Count);
        private double Km => Rutas.Sum(r => r.Km);

        public bool EsMejorQue(Solucion otra) =>
            (Fuera, MinutosExtra, Km).CompareTo((otra.Fuera, otra.MinutosExtra, otra.Km)) < 0;
    }

    /// <summary>Las paradas, el almacén y la distancia entre cada dos. El almacén es el índice -1.</summary>
    private sealed class Red
    {
        private readonly double[,] distancias;
        /// <summary>Lo atrasado (-1), las recogidas de mañana (0), lo demás (1) y las recogidas de tarde (2). Una entrega nunca va antes que su recogida.</summary>
        private readonly int[] franja;
        /// <summary>De cada entrega, su recogida en la misma lista (-1 si sale del almacén); de cada recogida, su entrega.</summary>
        private readonly int[] pareja;

        public Red((double Lat, double Lng) origen, List<Parada> paradas)
        {
            Origen = origen;
            P = paradas;
            var puntos = paradas.Select(x => x.Punto).Prepend(origen).ToArray();
            distancias = new double[puntos.Length, puntos.Length];
            for (var i = 0; i < puntos.Length; i++)
                for (var j = i + 1; j < puntos.Length; j++)
                    distancias[i, j] = distancias[j, i] = Geo.DistanciaKm(puntos[i].Lat, puntos[i].Lng, puntos[j].Lat, puntos[j].Lng);

            pareja = Enumerable.Repeat(-1, paradas.Count).ToArray();
            var recogidas = paradas.Select((x, i) => (x, i)).Where(t => t.x.Tipo == TipoParada.Recogida)
                .GroupBy(t => t.x.Id).ToDictionary(g => g.Key, g => g.First().i);
            for (var i = 0; i < paradas.Count; i++)
                if (paradas[i].Tipo == TipoParada.Paquete && recogidas.TryGetValue(paradas[i].Id, out var r))
                    (pareja[i], pareja[r]) = (r, i);

            int Base(Parada x) => x.Atrasada ? -1 : x.Tipo == TipoParada.Recogida ? x.Franja switch { "manana" => 0, "tarde" => 2, _ => 1 } : 1;
            franja = paradas.Select(Base).ToArray();
            for (var i = 0; i < paradas.Count; i++)
                if (EsEntregaConRecogida(i)) franja[i] = Math.Max(franja[i], franja[pareja[i]]);
        }

        public (double Lat, double Lng) Origen { get; }
        public List<Parada> P { get; }
        public int N => P.Count;

        public double D(int a, int b) => distancias[a + 1, b + 1];

        private bool EsEntregaConRecogida(int i) => P[i].Tipo == TipoParada.Paquete && pareja[i] >= 0;
        private bool EsRecogida(int i) => P[i].Tipo == TipoParada.Recogida && pareja[i] >= 0;

        /// <summary>Lo más cerca que pasa una ruta de una unidad.</summary>
        public double Cercania(Unidad u, IEnumerable<Unidad> ruta) => ruta.SelectMany(x => x.Paradas).Min(i => u.Paradas.Min(j => D(i, j)));

        /// <summary>Recogida y entrega juntas y, con cercanas, también las paradas encadenadas a menos de CercaKm.</summary>
        public IEnumerable<List<int>> Grupos(bool cercanas, IReadOnlyList<int>? solo = null)
        {
            var indices = solo ?? Enumerable.Range(0, N).ToList();
            var padre = Enumerable.Range(0, N).ToArray();
            int Raiz(int i) => padre[i] == i ? i : padre[i] = Raiz(padre[i]);
            void Unir(int a, int b) => padre[Raiz(a)] = Raiz(b);
            foreach (var i in indices)
                if (pareja[i] >= 0) Unir(i, pareja[i]);
            if (cercanas)
                for (var a = 0; a < indices.Count; a++)
                    for (var b = a + 1; b < indices.Count; b++)
                        if (D(indices[a], indices[b]) <= ZonasReparto.CercaKm) Unir(indices[a], indices[b]);
            return indices.GroupBy(Raiz).Select(g => g.OrderBy(i => i).ToList()).OrderBy(g => g[0]);
        }

        public void Calcular(RutaEnObra r)
        {
            r.Orden = Secuenciar(r.Unidades.SelectMany(u => u.Paradas));
            r.Km = Km(r.Orden);
        }

        public double Km(List<int> orden)
        {
            if (orden.Count == 0) return 0;
            var km = D(-1, orden[0]) + D(orden[^1], -1);
            for (var i = 1; i < orden.Count; i++) km += D(orden[i - 1], orden[i]);
            return km;
        }

        /// <summary>La más cercana que se pueda hacer ya, y después se mejora con 2-opt y or-opt.</summary>
        public List<int> Secuenciar(IEnumerable<int> paradas)
        {
            var quedan = paradas.ToHashSet();
            var orden = new List<int>(quedan.Count);
            var aqui = -1;
            while (quedan.Count > 0)
            {
                var siguiente = -1;
                var mejorFranja = int.MaxValue;
                var mejorDistancia = double.PositiveInfinity;
                foreach (var i in quedan)
                {
                    if (franja[i] > mejorFranja || (EsEntregaConRecogida(i) && quedan.Contains(pareja[i])))
                        continue;

                    var distancia = D(aqui, i);
                    if (franja[i] == mejorFranja && (distancia > mejorDistancia || (distancia == mejorDistancia && i > siguiente)))
                        continue;

                    siguiente = i;
                    mejorFranja = franja[i];
                    mejorDistancia = distancia;
                }
                if (siguiente < 0) throw new InvalidOperationException("No hay una parada disponible para continuar la ruta.");
                orden.Add(siguiente);
                quedan.Remove(siguiente);
                aqui = siguiente;
            }
            Mejorar(orden);
            return orden;
        }

        private void Mejorar(List<int> s)
        {
            var n = s.Count;
            if (n < 2) return;
            var dentro = s.Any(i => pareja[i] >= 0) ? new HashSet<int>() : null;
            int En(int i) => i < 0 || i >= n ? -1 : s[i];
            for (var vuelta = 0; vuelta < 50; vuelta++)
            {
                var mejora = false;
                // 2-opt: dar la vuelta a un tramo
                for (var i = 0; i < n - 1; i++)
                    for (var j = i + 1; j < n; j++)
                    {
                        var ahorro = D(En(i - 1), s[i]) + D(s[j], En(j + 1)) - D(En(i - 1), s[j]) - D(s[i], En(j + 1));
                        if (ahorro > 1e-9 && SeLePuedeDarLaVuelta(s, i, j, dentro))
                        {
                            s.Reverse(i, j - i + 1);
                            mejora = true;
                        }
                    }
                // Or-opt: llevar una parada a otro sitio
                for (var i = 0; i < n; i++)
                {
                    var x = s[i];
                    var quitar = D(En(i - 1), x) + D(x, En(i + 1)) - D(En(i - 1), En(i + 1));
                    s.RemoveAt(i);
                    var (mejor, donde) = (quitar - 1e-9, i);
                    for (var j = 0; j <= s.Count; j++)
                    {
                        var a = j == 0 ? -1 : s[j - 1];
                        var b = j == s.Count ? -1 : s[j];
                        var poner = D(a, x) + D(x, b) - D(a, b);
                        if (poner < mejor && SePuedePoner(s, x, j)) (mejor, donde) = (poner, j);
                    }
                    s.Insert(donde, x);
                    if (donde != i) mejora = true;
                }
                if (!mejora) return;
            }
        }

        /// <summary>Solo un tramo de la misma franja y que no tenga dentro a la vez una recogida y su entrega.</summary>
        private bool SeLePuedeDarLaVuelta(List<int> s, int i, int j, HashSet<int>? dentro)
        {
            // El orden por franja se conserva en todos los movimientos, así que basta mirar los extremos.
            if (franja[s[i]] != franja[s[j]]) return false;
            if (dentro is null) return true;

            dentro.Clear();
            for (var k = i; k <= j; k++)
            {
                var parada = s[k];
                if (pareja[parada] < 0) continue;
                if (dentro.Contains(pareja[parada])) return false;
                dentro.Add(parada);
            }
            return true;
        }

        /// <summary>Entre paradas de su franja, una entrega después de su recogida y una recogida antes de su entrega.</summary>
        private bool SePuedePoner(List<int> s, int x, int j)
        {
            if (j > 0 && franja[s[j - 1]] > franja[x]) return false;
            if (j < s.Count && franja[s[j]] < franja[x]) return false;
            if (EsEntregaConRecogida(x)) return s.IndexOf(pareja[x]) < j;   // -1 si su recogida no va en esta ruta
            if (EsRecogida(x)) return s.IndexOf(pareja[x]) is var e && (e < 0 || e >= j);
            return true;
        }
    }
}
