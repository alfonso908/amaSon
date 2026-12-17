using System.Collections.Concurrent;
using System.Globalization;
using AmaSon.Shared.Dtos;

namespace AmaSonApi.Services;

// Avisa si una furgoneta se sale de su ruta.
// Cada vez que se planifica una ruta (al abrirla el repartidor o el administrador) se guarda su trazado.
// Si no está guardado (la API se ha reiniciado), se vuelve a pedir al consultar las posiciones.
// Con cada posición que manda el móvil se mide la distancia hasta el trazado más cercano de esa ruta:
// si pasa de "Rutas:DesvioMetros" (150 m si no se configura), la furgoneta está desviada.
// Se guardan todos los trazados del día de esa ruta porque, tras cada entrega, el recorrido se vuelve
// a calcular solo con las paradas que faltan, y la furgoneta sigue estando en el recorrido de antes.
// Esto no son datos, es un cálculo: se queda en memoria y se rehace solo si la API se reinicia.
// Las posiciones sí se guardan en MySQL (posicion_vehiculo).
public sealed class VigilanciaRutas(IConfiguration config)
{
    private const double RadioTierra = 6_371_000; // metros

    // Si no se puede calcular el trazado, cuánto se espera para volver a intentarlo (cupo de OpenRouteService)
    private static readonly TimeSpan EsperaEntreIntentos = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<int, Estado> _estados = new();

    // Para volver a "en ruta" tiene que acercarse algo más: así no parpadea el aviso cerca del límite
    private double Umbral => double.TryParse(config["Rutas:DesvioMetros"], CultureInfo.InvariantCulture, out var metros)
        && metros > 0 ? metros : 150;

    public void Registrar(int idRepartidor, RutaRepartoDto ruta)
    {
        // Un recorrido incompleto (AvisoPlan) también se vigila: si no, una sola dirección sin localizar dejaría
        // la ruta sin avisos. A cambio, puede avisar cuando vaya a la parada que falta.
        if (ruta.Plan is not { Trazado.Count: >= 2 } plan)
            return;

        var estado = _estados.GetOrAdd(idRepartidor, _ => new Estado());
        lock (estado)
        {
            estado.UsarRuta(ruta.Id);
            if (!estado.Trazados.Any(trazado => ReferenceEquals(trazado, plan.Trazado) || trazado.SequenceEqual(plan.Trazado)))
                estado.Trazados.Add(plan.Trazado);
        }
    }

    // True si aún no se conoce el trazado de esa ruta y toca intentar calcularlo
    public bool FaltaTrazado(int idRepartidor, int idRuta)
    {
        var estado = _estados.GetOrAdd(idRepartidor, _ => new Estado());
        lock (estado)
        {
            estado.UsarRuta(idRuta);
            if (estado.Trazados.Count > 0 || DateTimeOffset.UtcNow - estado.UltimoIntento < EsperaEntreIntentos)
                return false;

            estado.UltimoIntento = DateTimeOffset.UtcNow;
            return true;
        }
    }

    // Se llama con cada posición de la furgoneta. Hora: cuándo se tomó
    public void Comprobar(int idRepartidor, double latitud, double longitud, DateTimeOffset hora)
    {
        if (!_estados.TryGetValue(idRepartidor, out var estado))
            return;

        lock (estado)
        {
            if (estado.Trazados.Count == 0)
                return;

            var distancia = estado.Trazados.Min(trazado => DistanciaALinea(latitud, longitud, trazado));
            estado.Distancia = distancia;
            if (estado.DesviadoDesde is null && distancia > Umbral)
                estado.DesviadoDesde = hora;
            else if (estado.DesviadoDesde is not null && distancia < Umbral * 0.7)
                estado.DesviadoDesde = null;
        }
    }

    // Distancia a la ruta (null si no se conoce su trazado) y desde cuándo está desviada (null si va por la ruta)
    public (double? Distancia, DateTimeOffset? DesviadoDesde) Buscar(int idRepartidor, int idRuta)
    {
        if (!_estados.TryGetValue(idRepartidor, out var estado))
            return (null, null);

        lock (estado)
            return estado.IdRuta == idRuta ? (estado.Distancia, estado.DesviadoDesde) : (null, null);
    }

    // Distancia en metros desde un punto a una línea quebrada. Para distancias de una ciudad basta con
    // aplanar la Tierra alrededor del punto (proyección equirectangular).
    private static double DistanciaALinea(double latitud, double longitud, IReadOnlyList<CoordenadaDto> linea)
    {
        var cosLatitud = Math.Cos(latitud * Math.PI / 180);
        (double X, double Y) Plano(CoordenadaDto c) => (
            (c.Longitud - longitud) * Math.PI / 180 * RadioTierra * cosLatitud,
            (c.Latitud - latitud) * Math.PI / 180 * RadioTierra);

        var minima = double.MaxValue;
        var anterior = Plano(linea[0]);
        for (var i = 1; i < linea.Count; i++)
        {
            var actual = Plano(linea[i]);
            minima = Math.Min(minima, DistanciaAlOrigen(anterior, actual));
            anterior = actual;
        }
        return minima;
    }

    // Distancia del punto (0, 0) al segmento a-b
    private static double DistanciaAlOrigen((double X, double Y) a, (double X, double Y) b)
    {
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var largo2 = dx * dx + dy * dy;
        var t = largo2 == 0 ? 0 : Math.Clamp(-(a.X * dx + a.Y * dy) / largo2, 0, 1);
        var x = a.X + t * dx;
        var y = a.Y + t * dy;
        return Math.Sqrt(x * x + y * y);
    }

    private sealed class Estado
    {
        public int IdRuta;
        public readonly List<IReadOnlyList<CoordenadaDto>> Trazados = [];
        public double? Distancia;
        public DateTimeOffset? DesviadoDesde;
        public DateTimeOffset UltimoIntento;

        // Con una ruta nueva se olvida lo de la anterior
        public void UsarRuta(int idRuta)
        {
            if (IdRuta == idRuta)
                return;

            IdRuta = idRuta;
            Trazados.Clear();
            Distancia = null;
            DesviadoDesde = null;
            UltimoIntento = default;
        }
    }
}
