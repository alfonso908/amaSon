using AmaSonApi.Models;

namespace AmaSonApi.Repositories;

// "Contrato": qué se puede pedir sobre repartidores, sin decir de dónde salen los datos.
public interface IRepartidorRepository
{
    // Solo cuentas activas de Administrador o Repartidor (las que pueden entrar en la app).
    Task<Repartidor?> BuscarPorEmailAsync(string email, CancellationToken cancellationToken);

    // ---- Para el administrador ----

    // Todos los repartidores, también los dados de baja.
    Task<IReadOnlyList<Repartidor>> ListarRepartidoresAsync(CancellationToken cancellationToken);

    // Devuelve null si ya existe una cuenta con ese email.
    Task<Repartidor?> CrearRepartidorAsync(
        string nombre, string apellidos, string email, string passwordHash, CancellationToken cancellationToken);

    // Devuelve false si no existe ningún repartidor con ese id.
    Task<bool> CambiarActivoAsync(int idRepartidor, bool activo, CancellationToken cancellationToken);
}
