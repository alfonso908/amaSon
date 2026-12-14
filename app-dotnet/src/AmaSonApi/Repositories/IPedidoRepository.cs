using AmaSon.Shared.Dtos;

namespace AmaSonApi.Repositories;

public interface IPedidoRepository
{
    // Los pedidos más recientes primero.
    Task<IReadOnlyList<PedidoResumenDto>> ListarAsync(CancellationToken cancellationToken);

    // null si no existe.
    Task<PedidoDetalleDto?> BuscarAsync(int idPedido, CancellationToken cancellationToken);
}
