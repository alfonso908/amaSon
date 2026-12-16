namespace AmaSon.Shared.Dtos;

public sealed record RutaRepartoDto(
    int Id, DateOnly Fecha, string Estado, string Matricula, IReadOnlyList<EntregaDto> Entregas)
{
    public int EntregadosPrevios { get; init; }
    public int Cancelados { get; init; }
    public int Total => EntregadosPrevios + EntregasHechas.Count + Cancelados + Entregas.Count;
    public IReadOnlyList<DevolucionDto> Devoluciones { get; init; } = [];
    public IReadOnlyList<EntregaDto> PaquetesNoPendientes { get; init; } = [];

    // Para navegación, las claves negativas identifican recogidas y nunca se confirman como entregas.
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<EntregaDto> Visitas
    {
        get
        {
            var pendientes = Entregas.Concat(Devoluciones.Where(d => !d.Recogida)
                .Select(d => new EntregaDto(-d.Id, null, $"Devolución #{d.Id}", d.Direccion,
                    d.CodigoPostal, d.Tipo, d.Orden))).OrderBy(e => e.Orden ?? int.MaxValue).ToArray();
            if (Plan is null) return pendientes;
            var posiciones = Plan.Paradas.Select((p, i) => (p.IdPaquete, i)).ToDictionary(x => x.IdPaquete, x => x.i);
            return pendientes.OrderBy(e => posiciones.GetValueOrDefault(e.IdPaquete, int.MaxValue)).ToArray();
        }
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
    public string? Estado { get; init; }
}

public sealed record CoordenadaDto(double Latitud, double Longitud);

public sealed record ParadaDto(int IdPaquete, CoordenadaDto Ubicacion, bool DestinoExacto);

public sealed record PlanRutaDto(
    CoordenadaDto Salida, IReadOnlyList<ParadaDto> Paradas, IReadOnlyList<CoordenadaDto> Trazado,
    double Metros, double Segundos, double SegundosPrimera, double MetrosPrimera);
