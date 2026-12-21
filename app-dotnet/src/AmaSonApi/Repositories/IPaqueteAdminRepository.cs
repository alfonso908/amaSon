using AmaSon.Shared.Dtos;

namespace AmaSonApi.Repositories;

// Los paquetes tal y como los ve el administrador (solo lectura).
public interface IPaqueteAdminRepository
{
    // Los de una ruta, por orden de parada. null si la ruta no existe.
    Task<IReadOnlyList<PaqueteAdminDto>?> ListarDeRutaAsync(int idRuta, CancellationToken cancellationToken);

    // Uno, con su historial. null si no existe.
    Task<PaqueteAdminDto?> BuscarAsync(int idPaquete, CancellationToken cancellationToken);

    // Por lo leído o dictado: el QR, el número de seguimiento (con o sin los ceros) o el id. null si no es de ninguno.
    Task<PaqueteAdminDto?> BuscarPorCodigoAsync(string codigo, CancellationToken cancellationToken);
}
