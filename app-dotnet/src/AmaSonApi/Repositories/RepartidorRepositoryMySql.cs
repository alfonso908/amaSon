using AmaSonApi.Models;
using MySqlConnector;

namespace AmaSonApi.Repositories;

internal sealed class RepartidorRepositoryMySql(MySqlDataSource mysql) : IRepartidorRepository
{
    public async Task<Repartidor?> BuscarPorEmailAsync(string email, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT u.id_usuario, CONCAT_WS(' ', u.nombre, u.apellidos), u.email, u.password_hash, r.nombre
            FROM usuario u
            JOIN rol r ON r.id_rol = u.id_rol
            WHERE u.email = @email AND u.activo = TRUE AND r.nombre IN ('Administrador', 'Repartidor')
            """;
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@email", email.Trim());
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        if (!await lector.ReadAsync(cancellationToken))
            return null;

        return new Repartidor
        {
            Id = lector.GetInt32(0),
            Nombre = lector.GetString(1),
            Email = lector.GetString(2),
            PasswordHash = lector.GetString(3),
            Rol = lector.GetString(4)
        };
    }
}
