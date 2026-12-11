namespace AmaSon.Shared.Dtos;

public sealed record RutaRepartoDto(
    int Id, DateOnly Fecha, string Estado, string Matricula, IReadOnlyList<EntregaDto> Entregas);

public sealed record EntregaDto(
    int IdPaquete, int? IdPedido, string Codigo, string Direccion, string CodigoPostal);
