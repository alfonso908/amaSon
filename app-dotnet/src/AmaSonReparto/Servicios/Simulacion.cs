using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Servicios;

// Cronómetro independiente de la frecuencia de dibujo. La salida lateral conserva
// el avance en ruta, incluso si al desviarse cruza otra calle del recorrido.
public sealed class Simulacion
{
    public const double MaximoLateral = 800;
    public bool EnElLimite => Lateral == MaximoLateral;
    public double Avance { get; private set; }
    public double Lateral { get; private set; }
    public bool Desviar { get; set; }
    public int Factor { get; set; } = 4;
    private double _salida;

    public EstadoNavegacion Paso(Navegacion ruta, double segundos)
    {
        var metros = 15 * Factor * Math.Clamp(segundos, 0, .25);
        if (!Desviar && Lateral == 0)
            Avance = Math.Min(Avance + metros, ruta.LongitudTotal);
        var (lat, lon, rumbo) = ruta.PuntoA(Avance);
        if (Desviar && Lateral == 0)
        {
            // Escoger el lado más despejado del trazado, también en curvas y retornos.
            _salida = new[] { 90, -90, 60, -60, 120, -120 }.Select(g => (rumbo + g + 360) % 360)
                .MaxBy(g =>
                {
                    var destino = Desplazar(lat, lon, g, MaximoLateral);
                    return ruta.DistanciaAlTrazado(destino.Lat, destino.Lon);
                });
        }
        Lateral = Math.Clamp(Lateral + (Desviar ? metros : -metros), 0, MaximoLateral);
        var estado = ruta.Actualizar(lat, lon, rumbo, 15 * Factor);
        if (Lateral == 0) return estado;
        var punto = Desplazar(lat, lon, _salida, Lateral);
        return estado with
        {
            Lat = punto.Lat, Lon = punto.Lon, Rumbo = Desviar ? _salida : (_salida + 180) % 360,
            FueraDeRuta = true, HaLlegado = false, HayQueRecalcular = false
        };
    }

    private static (double Lat, double Lon) Desplazar(double lat, double lon, double rumbo, double metros)
    {
        var angulo = rumbo * Math.PI / 180;
        return (lat + metros * Math.Cos(angulo) / 111195,
            lon + metros * Math.Sin(angulo) / (111195 * Math.Cos(lat * Math.PI / 180)));
    }

    public static PosicionFurgonetaDto Interpolar(PosicionFurgonetaDto a, PosicionFurgonetaDto b, double t)
    {
        if (a.Simulada != b.Simulada || a.IdRuta != b.IdRuta || a.IdRepartidor != b.IdRepartidor || t >= 1
            || Math.Abs(a.Latitud - b.Latitud) > .003 || Math.Abs(a.Longitud - b.Longitud) > .004)
            return b;
        var giro = a.Rumbo is double inicio && b.Rumbo is double fin
            ? (inicio + ((fin - inicio + 540) % 360 - 180) * t + 360) % 360 : b.Rumbo;
        return b with { Latitud = a.Latitud + (b.Latitud - a.Latitud) * t,
            Longitud = a.Longitud + (b.Longitud - a.Longitud) * t, Rumbo = giro };
    }
}
