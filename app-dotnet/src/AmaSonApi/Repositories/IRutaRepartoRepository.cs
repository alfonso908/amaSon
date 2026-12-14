using AmaSon.Shared.Dtos;

namespace AmaSonApi.Repositories;

public interface IRutaRepartoRepository
{
    Task<RutaRepartoDto?> BuscarActualAsync(int idRepartidor, CancellationToken cancellationToken);
    Task<string?> ActualizarJornadaAsync(int idRepartidor, int idRuta, ActualizarJornadaRequest peticion,
        CancellationToken cancellationToken);
    Task<(EntregaHechaDto? Entrega, string? Error)> ConfirmarEntregaAsync(
        int idRepartidor, ConfirmarEntregaRequest peticion, CoordenadaDto posicion, CancellationToken cancellationToken);

    // Para el administrador: la ruta actual de cada repartidor que tenga una.
    Task<IReadOnlyList<RutaAsignada>> ListarActualesAsync(CancellationToken cancellationToken);
}

// Ruta de un repartidor. Entregadas: paquetes de la ruta que ya se han entregado.
public sealed record RutaAsignada(int IdRepartidor, string Repartidor, RutaRepartoDto Ruta, int Entregadas);
