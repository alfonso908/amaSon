using AmaSon.Shared.Dtos;

namespace AmaSonApi.Repositories;

public interface IPuntoRecogidaRepository
{
    // Datos del punto y sus paquetes (en camino y ya en el punto). null si no hay un punto con ese usuario.
    Task<PuntoRecogidaDto?> BuscarAsync(int idUsuario, CancellationToken cancellationToken);
}
