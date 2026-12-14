using AmaSon.Shared.Dtos;

namespace AmaSonApi.Repositories;

public interface IPuntoRecogidaRepository
{
    // Datos del punto y sus paquetes (en camino y ya en el punto). null si no hay un punto con ese usuario.
    Task<PuntoRecogidaDto?> BuscarAsync(int idUsuario, CancellationToken cancellationToken);

    // ---- Para el administrador ----

    // Todos los puntos, con cuántos paquetes van hacia cada uno y cuántos esperan allí.
    Task<IReadOnlyList<PuntoAdminDto>> ListarAsync(CancellationToken cancellationToken);

    // Crea la cuenta del punto (para entrar en la app) y sus datos. Los textos ya vienen limpios.
    // Devuelve null si ya existe una cuenta con ese email o un punto con ese CIF.
    Task<PuntoAdminDto?> CrearAsync(NuevoPuntoRequest punto, string passwordHash, CancellationToken cancellationToken);
}
