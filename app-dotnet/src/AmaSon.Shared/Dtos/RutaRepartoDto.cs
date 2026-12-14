namespace AmaSon.Shared.Dtos;

public sealed record RutaRepartoDto(
    int Id, DateOnly Fecha, string Estado, string Matricula, IReadOnlyList<EntregaDto> Entregas)
{
    public PlanRutaDto? Plan { get; init; }
    public string? AvisoPlan { get; init; }
    public bool PermiteConfirmar { get; init; }
    public IReadOnlyList<EntregaHechaDto> EntregasHechas { get; init; } = [];
    public IReadOnlyList<EntregaDto> PaquetesEntregados { get; init; } = [];
    public IReadOnlyList<IncidenciaRutaDto> Incidencias { get; init; } = [];
}

public sealed record EntregaDto(
    int IdPaquete, int? IdPedido, string Codigo, string Direccion, string CodigoPostal,
    TipoEntrega Tipo = TipoEntrega.Cliente)
{
    public string? NombrePunto { get; init; }
}

public enum MotivoIncidencia { Ausente, DireccionIncorrecta, PaqueteDanado, Otro }
public enum AccionJornada { Empezar, Cerrar, Reintentar, LlevarABase, ConfirmarEnBase }
public enum EstadoIncidencia { Reintento, PorDevolver, Devuelto }

public sealed record IncidenciaRutaDto(EntregaDto Paquete, MotivoIncidencia Motivo, EstadoIncidencia Estado);
public sealed record ActualizarJornadaRequest(
    AccionJornada Accion, int? IdPaquete = null, MotivoIncidencia? Motivo = null);

public sealed record CoordenadaDto(double Latitud, double Longitud);

public sealed record ParadaDto(int IdPaquete, CoordenadaDto Ubicacion, bool DestinoExacto);

public sealed record PlanRutaDto(
    CoordenadaDto Salida, IReadOnlyList<ParadaDto> Paradas, IReadOnlyList<CoordenadaDto> Trazado);
