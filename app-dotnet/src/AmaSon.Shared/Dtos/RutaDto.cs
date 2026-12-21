namespace AmaSon.Shared.Dtos;

// Ruta en coche por las calles, tal como la calcula OpenRouteService.
// La API la devuelve a la app para pintarla y guiar al repartidor.
public record RutaDto
{
    public string Matricula { get; init; } = "";
    public int? IdPaquete { get; init; }
    public int NumeroParada { get; init; }
    public int? PaquetesParada { get; init; }
    public int? RecogidasParada { get; init; }
    public int TotalParadas { get; init; }
    public PlanRutaDto? Plan { get; init; }
    public string? Aviso { get; init; }

    // Sin paradas pendientes: el trayecto es la vuelta al almacén, donde termina la jornada
    public bool Vuelta { get; init; }
    public int? IdRuta { get; init; }
    public bool VueltaABase { get; init; }
    public bool EsCarga { get; init; }
    public bool PermiteCargar { get; init; }

    // Puntos de la línea de la ruta, en orden: [latitud, longitud]
    public List<double[]> Puntos { get; set; } = [];

    public double DistanciaMetros { get; set; }
    public double DuracionSegundos { get; set; }

    // Las indicaciones, como en un navegador: "Gire a la derecha por Calle de Alcalá"
    public List<PasoDto> Pasos { get; set; } = [];

    // Código del paquete y dirección de la entrega
    public string Destino { get; set; } = "";
    public string DireccionDestino { get; set; } = "";

    // true si la posición del destino es la exacta del portal (buscada por la dirección)
    public bool DestinoExacto { get; set; }

    // Dónde está de verdad el destino [latitud, longitud]. La ruta acaba en la calle más
    // cercana, que puede estar a unos metros (la app los une con una línea de puntos).
    public CoordenadaDto? PuntoDestino { get; init; }

    // El pedido que se entrega al llegar
    public string CodigoPedido { get; init; } = "";   // Lo que lleva el QR
    public string? Numero { get; init; }              // El número de seguimiento impreso en la etiqueta
    // En un punto de recogida: a cuál va y el código de su QR (para comprobar al escanearlo que es ese)
    public string? NombrePunto { get; init; }
    public string? CodigoPunto { get; init; }
    public TipoEntrega TipoEntrega { get; init; }
    public bool PermiteConfirmar { get; init; }

    // Los pedidos ya entregados hoy: se marcan en el mapa donde se dejaron
    public IReadOnlyList<EntregaHechaDto> EntregasHechas { get; init; } = [];
}

// Una indicación de la ruta.
public class PasoDto
{
    public string Instruccion { get; set; } = ""; // Texto en español que da OpenRouteService
    public string Calle { get; set; } = "";
    public double DistanciaMetros { get; set; }     // Lo que dura este tramo
    public double DuracionSegundos { get; set; }
    public TipoPaso Tipo { get; set; }
    public int? SalidaRotonda { get; set; }         // En las rotondas: qué salida tomar (1ª, 2ª...)

    // Este tramo va del punto PuntoInicio al PuntoFin de la lista Puntos de la ruta
    public int PuntoInicio { get; set; }
    public int PuntoFin { get; set; }
}

// Tipos de maniobra. Los números son los que usa OpenRouteService.
public enum TipoPaso
{
    Izquierda = 0,
    Derecha = 1,
    IzquierdaCerrada = 2,
    DerechaCerrada = 3,
    LigeramenteIzquierda = 4,
    LigeramenteDerecha = 5,
    Recto = 6,
    EntrarRotonda = 7,
    SalirRotonda = 8,
    CambioDeSentido = 9,
    Llegada = 10,
    Salida = 11,
    MantenerIzquierda = 12,
    MantenerDerecha = 13
}
