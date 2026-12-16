using AmaSon.Shared.Dtos;

namespace AmaSonApi.Repositories;

// Lo que hace el repartidor durante la jornada. Todo se guarda en MySQL.
public interface IRepartoRepository
{
    // La ruta sale del almacén. Devuelve el motivo si no puede empezar, o null si va bien.
    Task<string?> ComenzarRutaAsync(int idRepartidor, int idRuta, CancellationToken cancellationToken);

    // La petición ya viene validada, salvo lo que depende del paquete (tipo de entrega, estado y punto).
    Task<(EntregaHechaDto? Entrega, string? Error)> ConfirmarEntregaAsync(
        int idRepartidor, int idRuta, ConfirmarEntregaRequest peticion, CoordenadaDto posicion,
        CancellationToken cancellationToken);

    // Solo guarda la posición si el repartidor tiene una ruta en curso.
    Task GuardarPosicionAsync(int idRepartidor, double latitud, double longitud, bool simulada,
        CancellationToken cancellationToken);

    // Última posición de cada ruta, por id de ruta. Las antiguas no salen.
    Task<IReadOnlyDictionary<int, PosicionRuta>> PosicionesAsync(CancellationToken cancellationToken);
}

public sealed record PosicionRuta(double Latitud, double Longitud, double? Rumbo, DateTimeOffset Hora);
