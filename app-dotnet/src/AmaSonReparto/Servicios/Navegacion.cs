using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Servicios;

// Lo que hay que enseñar en pantalla en cada momento, como en un navegador.
public record EstadoNavegacion(
    PasoDto? Maniobra,          // Siguiente indicación (girar, rotonda, llegada...)
    double MetrosHastaManiobra,
    PasoDto? Luego,             // La indicación de después, para avisar con tiempo
    double MetrosRestantes,
    double SegundosRestantes,
    double MetrosFueraDeRuta,   // Distancia de la furgoneta a la línea de la ruta
    bool HaLlegado);

// Sigue el avance del repartidor por la ruta y decide qué indicación toca.
// No sabe nada de la pantalla: solo hace cuentas con la ruta y la posición.
public class Navegacion
{
    private const double MetrosParaLlegar = 25; // A menos de esto del final, ya ha llegado

    private readonly RutaDto _ruta;
    private readonly double[] _acumulado; // Metros desde el inicio de la ruta hasta cada punto

    public Navegacion(RutaDto ruta)
    {
        _ruta = ruta;
        _acumulado = new double[ruta.Puntos.Count];
        for (var i = 1; i < ruta.Puntos.Count; i++)
            _acumulado[i] = _acumulado[i - 1] + Metros(ruta.Puntos[i - 1], ruta.Puntos[i]);
    }

    public double LongitudTotal => _acumulado.Length == 0 ? 0 : _acumulado[^1];

    // Calcula qué indicación toca estando en (lat, lon).
    public EstadoNavegacion Actualizar(double lat, double lon)
    {
        var (tramo, recorrido, fuera) = Proyectar(lat, lon);
        var restantes = Math.Max(0, LongitudTotal - recorrido);
        var segundos = LongitudTotal > 0 ? _ruta.DuracionSegundos * restantes / LongitudTotal : 0;

        if (restantes <= MetrosParaLlegar)
            return new EstadoNavegacion(_ruta.Pasos.LastOrDefault(), 0, null, 0, 0, fuera, true);

        // Paso en el que estamos: el que contiene el tramo de la línea donde está la furgoneta.
        // La maniobra que hay que anunciar es la del paso SIGUIENTE (al final del actual).
        var actual = _ruta.Pasos.FindIndex(p => tramo >= p.PuntoInicio && tramo < p.PuntoFin);
        if (actual < 0) actual = _ruta.Pasos.Count - 1;

        var maniobra = actual + 1 < _ruta.Pasos.Count ? _ruta.Pasos[actual + 1] : null;
        var luego = actual + 2 < _ruta.Pasos.Count ? _ruta.Pasos[actual + 2] : null;
        var hastaManiobra = maniobra == null
            ? restantes
            : Math.Max(0, _acumulado[maniobra.PuntoInicio] - recorrido);

        return new EstadoNavegacion(maniobra, hastaManiobra, luego, restantes, segundos, fuera, false);
    }

    // Punto de la ruta a 'metros' del inicio (lo usa el simulador para mover la furgoneta).
    public (double Lat, double Lon) PuntoA(double metros)
    {
        var puntos = _ruta.Puntos;
        if (metros <= 0) return (puntos[0][0], puntos[0][1]);
        for (var i = 1; i < puntos.Count; i++)
        {
            if (_acumulado[i] < metros) continue;
            var largo = _acumulado[i] - _acumulado[i - 1];
            var t = largo > 0 ? (metros - _acumulado[i - 1]) / largo : 0;
            return (puntos[i - 1][0] + (puntos[i][0] - puntos[i - 1][0]) * t,
                    puntos[i - 1][1] + (puntos[i][1] - puntos[i - 1][1]) * t);
        }
        return (puntos[^1][0], puntos[^1][1]);
    }

    // Busca el trozo de línea más cercano a la posición.
    // Devuelve: índice del trozo, metros recorridos desde el inicio y distancia a la línea.
    private (int Tramo, double Recorrido, double Fuera) Proyectar(double lat, double lon)
    {
        var puntos = _ruta.Puntos;
        var mejor = (Tramo: 0, Recorrido: 0.0, Fuera: double.MaxValue);
        var (px, py) = AMetros(lat, lon, lat);

        for (var i = 0; i < puntos.Count - 1; i++)
        {
            var (ax, ay) = AMetros(puntos[i][0], puntos[i][1], lat);
            var (bx, by) = AMetros(puntos[i + 1][0], puntos[i + 1][1], lat);
            var dx = bx - ax;
            var dy = by - ay;
            var largo2 = dx * dx + dy * dy;

            // t = dónde cae la posición dentro del trozo (0 = al principio, 1 = al final)
            var t = largo2 > 0 ? Math.Clamp(((px - ax) * dx + (py - ay) * dy) / largo2, 0, 1) : 0;
            var cx = ax + t * dx;
            var cy = ay + t * dy;
            var distancia = Math.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));

            if (distancia < mejor.Fuera)
                mejor = (i, _acumulado[i] + t * (_acumulado[i + 1] - _acumulado[i]), distancia);
        }
        return mejor;
    }

    // Distancia en metros entre dos puntos [lat, lon] (fórmula de Haversine).
    private static double Metros(double[] a, double[] b)
    {
        const double radioTierra = 6371000;
        var dLat = (b[0] - a[0]) * Math.PI / 180;
        var dLon = (b[1] - a[1]) * Math.PI / 180;
        var h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(a[0] * Math.PI / 180) * Math.Cos(b[0] * Math.PI / 180) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * radioTierra * Math.Asin(Math.Sqrt(h));
    }

    // Pasa (lat, lon) a metros en un plano, suficiente para distancias de una ciudad.
    private static (double X, double Y) AMetros(double lat, double lon, double latReferencia) =>
        (lon * 111320 * Math.Cos(latReferencia * Math.PI / 180), lat * 110540);

    // ---- Textos para la pantalla ----

    public static string FormatearDistancia(double metros) =>
        metros >= 1000
            ? $"{metros / 1000:0.0} km"
            : $"{Math.Max(10, Math.Round(metros / 10) * 10):0} m";

    public static string FormatearTiempo(double segundos)
    {
        var minutos = (int)Math.Ceiling(segundos / 60);
        return minutos >= 60 ? $"{minutos / 60} h {minutos % 60} min" : $"{minutos} min";
    }

    // Flecha para cada tipo de maniobra
    public static string Flecha(TipoPaso? tipo) => tipo switch
    {
        TipoPaso.Izquierda or TipoPaso.IzquierdaCerrada => "↰",
        TipoPaso.Derecha or TipoPaso.DerechaCerrada => "↱",
        TipoPaso.LigeramenteIzquierda or TipoPaso.MantenerIzquierda => "↖",
        TipoPaso.LigeramenteDerecha or TipoPaso.MantenerDerecha => "↗",
        TipoPaso.EntrarRotonda or TipoPaso.SalirRotonda => "⟳",
        TipoPaso.CambioDeSentido => "↶",
        TipoPaso.Llegada => "⚑",
        _ => "↑"
    };
}
