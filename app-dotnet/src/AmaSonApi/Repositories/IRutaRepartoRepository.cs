using AmaSon.Shared.Dtos;

namespace AmaSonApi.Repositories;

public interface IRutaRepartoRepository
{
    Task<RutaRepartoDto?> BuscarActualAsync(int idRepartidor, CancellationToken cancellationToken);

    // El almacén del que sale la ruta (y al que vuelve), o null si no tiene
    Task<AlmacenRuta?> BuscarAlmacenAsync(int idRuta, CancellationToken cancellationToken);

    Task<IReadOnlyList<ResumenRutaDto>> HistorialAsync(int idRepartidor, CancellationToken cancellationToken);

    // Para el administrador: la ruta actual de cada repartidor que tenga una.
    Task<IReadOnlyList<RutaAsignada>> ListarActualesAsync(CancellationToken cancellationToken);

    // Para el administrador: las demás rutas, es decir, las que cada repartidor tiene después de la actual
    // y las últimas finalizadas.
    Task<IReadOnlyList<RutaAsignada>> ListarOtrasAsync(CancellationToken cancellationToken);

    // Para el administrador: todas las rutas de un día, estén planificadas, en curso o finalizadas.
    // Si el día es hoy, también las atrasadas: se tienen que hacer hoy.
    Task<IReadOnlyList<RutaAsignada>> ListarDelDiaAsync(DateOnly fecha, CancellationToken cancellationToken);
}

public sealed record AlmacenRuta(string Nombre, string Direccion, double? Latitud, double? Longitud, bool EsBase = false);

// Ruta de un repartidor. Entregadas: paquetes de la ruta que ya se han entregado.
public sealed record RutaAsignada(int IdRepartidor, string Repartidor, RutaRepartoDto Ruta, int Entregadas)
{
    // La que está haciendo ahora su repartidor, o la siguiente que le toca
    public bool EsActual { get; init; }

    // Entregas hechas de las que no se guardó la posición
    public IReadOnlyList<EntregaHechaDto> SinUbicar { get; init; } = [];
}
