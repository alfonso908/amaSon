namespace AmaSon.Shared.Dtos;

public sealed record RutaRepartoDto(
    int Id, DateOnly Fecha, string Estado, string Matricula, IReadOnlyList<EntregaDto> Entregas)
{
    // De un día anterior y con algo sin hacer
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Atrasada => Estado != "finalizada" && Fecha < DateOnly.FromDateTime(DateTime.Today)
        && (Entregas.Count > 0 || Devoluciones.Any(devolucion => !devolucion.Recogida));

    public int EntregadosPrevios { get; init; }
    public int Cancelados { get; init; }
    public int Total => EntregadosPrevios + EntregasHechas.Count + Cancelados + Entregas.Count;
    public IReadOnlyList<DevolucionDto> Devoluciones { get; init; } = [];
    public IReadOnlyList<EntregaDto> PaquetesNoPendientes { get; init; } = [];
    public IReadOnlyList<EntregaDto> CargasPendientes { get; init; } = [];
    public CoordenadaDto? Salida { get; init; }
    public string? NombreBase { get; init; }

    // Para navegación, las claves negativas identifican recogidas y nunca se confirman como entregas.
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<EntregaDto> Visitas
    {
        get
        {
            var tareas = CargasPendientes.Count > 0 ? CargasPendientes : Entregas.Concat(Devoluciones.Where(d => !d.Recogida)
                .Select(d => new EntregaDto(-d.Id, null, $"Devolución #{d.Id}", d.Direccion,
                    d.CodigoPostal, d.Tipo, d.Orden)));
            var pendientes = tareas.OrderBy(e => e.Orden ?? int.MaxValue).ToArray();
            if (Plan is null) return pendientes;
            var posiciones = new Dictionary<int, int>();
            foreach (var parada in Plan.Paradas)
                posiciones.TryAdd(parada.IdPaquete, posiciones.Count);
            return pendientes.OrderBy(e => posiciones.GetValueOrDefault(e.IdPaquete, int.MaxValue)).ToArray();
        }
    }
    // Cada portal cuenta una vez aunque se entreguen varios paquetes y se recoja una devolución.
    public static Dictionary<int, int> NumerarParadas(IEnumerable<EntregaDto> visitas)
    {
        var portales = new Dictionary<(string, string), int>();
        var numeros = new Dictionary<int, int>();
        foreach (var visita in visitas)
        {
            var clave = (visita.Direccion, visita.CodigoPostal);
            portales.TryAdd(clave, portales.Count + 1);
            numeros[visita.IdPaquete] = portales[clave];
        }
        return numeros;
    }

    public IReadOnlyList<ParadaDto> Localizadas { get; init; } = [];
    public PlanRutaDto? Plan { get; init; }
    public string? AvisoPlan { get; init; }
    public bool PermiteConfirmar { get; init; }
    public IReadOnlyList<EntregaHechaDto> EntregasHechas { get; init; } = [];
}

public sealed record ResumenRutaDto(
    int Id, DateOnly Fecha, string Matricula, int Entregados, int Cancelados);

public sealed record DevolucionDto(int Id, bool Recogida, string Direccion, string CodigoPostal,
    TipoEntrega Tipo, int? Orden);

public sealed record EntregaDto(
    int IdPaquete, int? IdPedido, string Codigo, string Direccion, string CodigoPostal,
    TipoEntrega Tipo = TipoEntrega.Cliente, int? Orden = null)
{
    public bool EsCarga { get; init; }
    public CoordenadaDto? Ubicacion { get; init; }
    public string? Estado { get; init; }
    public string? Numero { get; init; }   // Número de seguimiento: el que se lee en la etiqueta, junto al QR

    // Si se deja en un punto de recogida: su nombre y el código de su QR, que se escanea al dejarlo
    public string? NombrePunto { get; init; }
    public string? CodigoPunto { get; init; }
}

public sealed record CoordenadaDto(double Latitud, double Longitud);

public sealed record ParadaDto(int IdPaquete, CoordenadaDto Ubicacion, bool DestinoExacto);

public sealed record PlanRutaDto(
    CoordenadaDto Salida, IReadOnlyList<ParadaDto> Paradas, IReadOnlyList<CoordenadaDto> Trazado,
    double Metros, double Segundos, double SegundosPrimera, double MetrosPrimera);
