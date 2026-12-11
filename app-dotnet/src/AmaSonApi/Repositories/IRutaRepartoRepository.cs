using AmaSon.Shared.Dtos;

namespace AmaSonApi.Repositories;

public interface IRutaRepartoRepository
{
    Task<RutaRepartoDto?> BuscarActualAsync(int idRepartidor, CancellationToken cancellationToken);
}
