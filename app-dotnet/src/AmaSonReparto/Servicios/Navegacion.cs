using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Servicios;

// Lo que hay que enseñar en pantalla en cada momento, como en un navegador.
public record EstadoNavegacion(
    PasoDto? Maniobra,          // Siguiente indicación (girar, rotonda, llegada...)
    double MetrosHastaManiobra,
    PasoDto? Luego,             // La indicación de después, para avisar con tiempo
    double MetrosRestantes,
    double SegundosRestantes,
    double Lat, double Lon,     // Dónde pintar la furgoneta: encima de la carretera si va por la ruta
    double Rumbo,               // Hacia dónde va, en grados (0 = norte, 90 = este)
    bool FueraDeRuta,           // Se ha salido de la ruta o va en sentido contrario
    bool HayQueRecalcular,      // Lleva varias lecturas fuera: hay que pedir una ruta nueva
    bool HaLlegado,
    int Tramo = 0);

// Sigue el avance del repartidor por la ruta y decide qué indicación toca.
// No sabe nada de la pantalla: solo hace cuentas con la ruta y la posición.
public class Navegacion
{
    private const double MetrosParaLlegar = 25;      // A menos de esto del final, ya ha llegado
    private const double MetrosFueraDeRuta = 35;     // Más lejos de la línea = se ha salido
    private const int LecturasParaRecalcular = 3;    // Para no recalcular por un fallo puntual del GPS
    private const double VelocidadParaRumbo = 2;     // m/s: más despacio, el rumbo del GPS no es fiable

    private readonly RutaDto _ruta;
    private readonly double[] _acumulado; // Metros desde el inicio de la ruta hasta cada punto
    private readonly double[] _rumbos;    // Rumbo de cada trozo de la línea (punto i → i+1)

    private double _recorrido = -1; // Metros recorridos en la lectura anterior (-1 = aún ninguna)
    private int _lecturasFuera;

    public Navegacion(RutaDto ruta)
    {
        _ruta = ruta;
        var n = ruta.Puntos.Count;
        _acumulado = new double[n];
        _rumbos = new double[Math.Max(1, n - 1)];
        for (var i = 1; i < n; i++)
        {
            _acumulado[i] = _acumulado[i - 1] + Metros(ruta.Puntos[i - 1], ruta.Puntos[i]);
            _rumbos[i - 1] = Rumbo(ruta.Puntos[i - 1], ruta.Puntos[i]);
        }
    }

    public double LongitudTotal => _acumulado.Length == 0 ? 0 : _acumulado[^1];

    // Calcula qué indicación toca estando en (lat, lon).
    // rumbo y velocidad vienen del GPS (pueden ser null si no los da).
    public EstadoNavegacion Actualizar(double lat, double lon, double? rumbo = null, double? velocidad = null)
    {
        // El rumbo del GPS solo vale si se está moviendo
        var rumboGps = velocidad >= VelocidadParaRumbo ? rumbo : null;
        var (tramo, recorrido, distancia, latRuta, lonRuta) = Ajustar(lat, lon, rumboGps);

        // ¿Va por la ruta? Cerca de la línea y en el sentido de la ruta (no en contra)
        var sentidoContrario = rumboGps != null && DiferenciaAngulo(rumboGps.Value, _rumbos[tramo]) > 120;
        var fuera = distancia > MetrosFueraDeRuta || sentidoContrario;
        _lecturasFuera = fuera ? _lecturasFuera + 1 : 0;

        if (!fuera) _recorrido = recorrido; // Solo avanza cuando va por la ruta

        // Si va por la ruta, la furgoneta se pinta encima de la carretera (el GPS siempre "baila" unos metros)
        var (latPintar, lonPintar) = fuera ? (lat, lon) : (latRuta, lonRuta);
        var rumboPintar = fuera ? (rumboGps ?? _rumbos[tramo]) : _rumbos[tramo];

        var restantes = Math.Max(0, LongitudTotal - recorrido);
        var segundos = LongitudTotal > 0 ? _ruta.DuracionSegundos * restantes / LongitudTotal : 0;

        if (restantes <= MetrosParaLlegar && !fuera)
            return new EstadoNavegacion(_ruta.Pasos.LastOrDefault(), 0, null, 0, 0,
                latPintar, lonPintar, rumboPintar, false, false, true, tramo);

        // Paso en el que estamos: el que contiene el trozo de la línea donde está la furgoneta.
        // La maniobra que hay que anunciar es la del paso SIGUIENTE (al final del actual).
        var actual = _ruta.Pasos.FindIndex(p => tramo >= p.PuntoInicio && tramo < p.PuntoFin);
        if (actual < 0) actual = _ruta.Pasos.Count - 1;

        var maniobra = actual + 1 < _ruta.Pasos.Count ? _ruta.Pasos[actual + 1] : null;
        var luego = actual + 2 < _ruta.Pasos.Count ? _ruta.Pasos[actual + 2] : null;
        if (maniobra != null && (uint)maniobra.PuntoInicio >= _acumulado.Length)
            maniobra = luego = null;
        var hastaManiobra = maniobra == null
            ? restantes
            : Math.Max(0, _acumulado[maniobra.PuntoInicio] - recorrido);

        return new EstadoNavegacion(maniobra, hastaManiobra, luego, restantes, segundos,
            latPintar, lonPintar, rumboPintar, fuera, _lecturasFuera >= LecturasParaRecalcular, false, tramo);
    }

    // Punto de la ruta a 'metros' del inicio y su rumbo (lo usa el simulador para mover la furgoneta).
    public (double Lat, double Lon, double Rumbo) PuntoA(double metros)
    {
        var puntos = _ruta.Puntos;
        for (var i = 1; i < puntos.Count; i++)
        {
            if (_acumulado[i] < metros) continue;
            var largo = _acumulado[i] - _acumulado[i - 1];
            var t = largo > 0 ? Math.Max(0, metros - _acumulado[i - 1]) / largo : 0;
            return (puntos[i - 1][0] + (puntos[i][0] - puntos[i - 1][0]) * t,
                    puntos[i - 1][1] + (puntos[i][1] - puntos[i - 1][1]) * t,
                    _rumbos[i - 1]);
        }
        return (puntos[^1][0], puntos[^1][1], _rumbos[^1]);
    }

    public double DistanciaAlTrazado(double lat, double lon) => Ajustar(lat, lon, null, false).Distancia;

    // Busca el trozo de la ruta donde está la furgoneta ("ajustar a la carretera").
    // No basta con el trozo más cercano: en una rotonda, en una avenida con dos sentidos
    // o en una calle por la que la ruta pasa dos veces, hay trozos casi en el mismo sitio.
    // Por eso se tiene en cuenta también:
    //  - el sentido de la marcha: un trozo que va al revés de como se mueve la furgoneta no vale;
    //  - el avance: la furgoneta no salta hacia atrás ni muy adelante de golpe.
    private (int Tramo, double Recorrido, double Distancia, double Lat, double Lon) Ajustar(double lat, double lon, double? rumbo, bool usarProgreso = true)
    {
        var puntos = _ruta.Puntos;
        var mejor = (Tramo: 0, Recorrido: 0.0, Distancia: double.MaxValue, Lat: lat, Lon: lon);
        if (puntos.Count < 2) return mejor;

        var mejorPuntos = double.MaxValue; // Cuanto menos, mejor candidato
        // Todos los segmentos se proyectan con la misma latitud de referencia en esta lectura.
        var cosLatitud = Math.Cos(lat * Math.PI / 180);
        var (px, py) = AMetros(lat, lon, cosLatitud);
        var (ax, ay) = AMetros(puntos[0][0], puntos[0][1], cosLatitud);

        for (var i = 0; i < puntos.Count - 1; i++)
        {
            var (bx, by) = AMetros(puntos[i + 1][0], puntos[i + 1][1], cosLatitud);
            var dx = bx - ax;
            var dy = by - ay;
            var largo2 = dx * dx + dy * dy;

            // t = dónde cae la posición dentro del trozo (0 = al principio, 1 = al final)
            var t = largo2 > 0 ? Math.Clamp(((px - ax) * dx + (py - ay) * dy) / largo2, 0, 1) : 0;
            var cx = ax + t * dx;
            var cy = ay + t * dy;
            var distancia2 = (px - cx) * (px - cx) + (py - cy) * (py - cy);
            (ax, ay) = (bx, by);
            // Las penalizaciones solo suman. Un tramo más lejos que la mejor puntuación no puede ganar.
            if (distancia2 > mejorPuntos * mejorPuntos) continue;

            var distancia = Math.Sqrt(distancia2);
            var recorrido = _acumulado[i] + t * (_acumulado[i + 1] - _acumulado[i]);

            // Puntuación: la distancia, más penalizaciones si no encaja con cómo se está moviendo
            var puntosTramo = distancia;
            if (rumbo != null)
                puntosTramo += DiferenciaAngulo(rumbo.Value, _rumbos[i]) > 90 ? 100 : 0;
            if (usarProgreso && _recorrido >= 0 && recorrido < _recorrido - 30)
                puntosTramo += 60;  // Hacia atrás
            if (usarProgreso && _recorrido >= 0 && recorrido > _recorrido + 500)
                puntosTramo += 150; // Demasiado adelante: pesa más que ir en contra, para que
                                    // ir al revés por una calle que la ruta usa luego se detecte

            if (puntosTramo < mejorPuntos)
            {
                mejorPuntos = puntosTramo;
                mejor = (i, recorrido, distancia,
                    puntos[i][0] + (puntos[i + 1][0] - puntos[i][0]) * t,
                    puntos[i][1] + (puntos[i + 1][1] - puntos[i][1]) * t);
            }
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

    // Rumbo de a hacia b, en grados: 0 = norte, 90 = este, 180 = sur, 270 = oeste.
    private static double Rumbo(double[] a, double[] b)
    {
        var cosLatitud = Math.Cos(a[0] * Math.PI / 180);
        var (ax, ay) = AMetros(a[0], a[1], cosLatitud);
        var (bx, by) = AMetros(b[0], b[1], cosLatitud);
        return (Math.Atan2(bx - ax, by - ay) * 180 / Math.PI + 360) % 360;
    }

    // Cuántos grados hay entre dos rumbos (de 0 a 180).
    private static double DiferenciaAngulo(double a, double b)
    {
        var d = Math.Abs(a - b) % 360;
        return d > 180 ? 360 - d : d;
    }

    // Pasa (lat, lon) a metros en un plano, suficiente para distancias de una ciudad.
    private static (double X, double Y) AMetros(double lat, double lon, double cosLatitudReferencia) =>
        (lon * 111320 * cosLatitudReferencia, lat * 110540);

    public static string? Portal(string direccion)
    {
        // El llamador ya ha eliminado el CP final. Evitar pisos y puertas tras otra coma.
        var partes = direccion.Split(',', 3, StringSplitOptions.TrimEntries);
        const string numero = @"[0-9]{1,4}(?:\s*(?:[a-zA-Z]|[Bb]is))?$";
        if (partes.Length > 1 && System.Text.RegularExpressions.Regex.IsMatch(partes[1], "^" + numero))
            return partes[1];
        var portal = System.Text.RegularExpressions.Regex.Match(partes[0], @"(?<=\s)" + numero);
        return portal.Success ? portal.Value : null;
    }

    public static bool Aproximacion(EstadoNavegacion estado) =>
        !estado.FueraDeRuta && !estado.HaLlegado && estado.MetrosRestantes <= 200;

    internal static readonly TimeSpan EsperaEntreRecalculos = TimeSpan.FromSeconds(30);
    internal static bool PuedeRecalcular(EstadoNavegacion estado, bool sinRed, bool simulacion, TimeSpan desdeUltimo) =>
        estado.HayQueRecalcular && !sinRed && !simulacion && desdeUltimo > EsperaEntreRecalculos;

    internal static bool EsNoche(int modo, int hora) => modo == 2 || (modo == 0 && (hora >= 20 || hora < 7));

    public static int NivelZoom(double metros, int anterior) => metros switch
    {
        <= 100 => 18,
        <= 130 when anterior == 18 => 18,
        <= 350 => 17,
        <= 410 when anterior == 17 => 17,
        <= 900 => 16,
        <= 1000 when anterior == 16 => 16,
        _ => 15
    };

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

    // "2ª salida" para las rotondas; vacío para el resto de maniobras
    public static string TextoSalida(PasoDto? paso) =>
        paso?.SalidaRotonda is int salida and > 0 ? $"{salida}ª salida" : "";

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
