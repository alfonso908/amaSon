using AmaSon.Shared.Dtos;

namespace AmaSonApi.Repositories;

public interface IRutaRepartoRepository
{
    Task<RutaRepartoDto?> BuscarActualAsync(int idRepartidor, CancellationToken cancellationToken);

    Task<IReadOnlyList<ResumenRutaDto>> HistorialAsync(int idRepartidor, CancellationToken cancellationToken);

    // Para el administrador: la ruta actual de cada repartidor que tenga una.
    Task<IReadOnlyList<RutaAsignada>> ListarActualesAsync(CancellationToken cancellationToken);

    // Para el administrador: las demás rutas, es decir, las que cada repartidor tiene después de la actual
    // y las últimas finalizadas.
    Task<IReadOnlyList<RutaAsignada>> ListarOtrasAsync(CancellationToken cancellationToken);
}

// Ruta de un repartidor. Entregadas: paquetes de la ruta que ya se han entregado.
public sealed record RutaAsignada(int IdRepartidor, string Repartidor, RutaRepartoDto Ruta, int Entregadas)
{
    // Entregas hechas de las que no se guardó la posición
    public IReadOnlyList<EntregaHechaDto> SinUbicar { get; init; } = [];
}
