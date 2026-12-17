using AmaSonApi.Models;
using MySqlConnector;

namespace AmaSonApi.Repositories;

internal sealed class RepartidorRepositoryMySql(MySqlDataSource mysql) : IRepartidorRepository
{
    public async Task<Repartidor?> BuscarPorEmailAsync(string email, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT u.id_usuario, CONCAT_WS(' ', u.nombre, u.apellidos), u.email, u.password_hash,
                   CASE -- En la base no hay rol "Administrador": Ceo y Logistica entran como tal.
                        WHEN r.nombre IN ('Ceo', 'Logistica') THEN 'Administrador'
                        ELSE r.nombre END,
                   pc.id_usuario IS NULL OR (pc.estado = 'aprobada' AND pc.activo = TRUE)
            FROM usuario u
            JOIN rol r ON r.id_rol = u.id_rol
            LEFT JOIN punto_colaborador pc ON pc.id_usuario = u.id_usuario
            WHERE u.email = @email AND u.activo = TRUE
              AND r.nombre IN ('Ceo', 'Logistica', 'Repartidor', 'PuntoRecogida')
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
            Rol = lector.GetString(4),
            PuntoAprobado = Convert.ToInt32(lector.GetValue(5)) == 1
        };
    }

    public async Task<IReadOnlyList<Repartidor>> ListarRepartidoresAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT u.id_usuario, CONCAT_WS(' ', u.nombre, u.apellidos), u.email, u.activo
            FROM usuario u
            JOIN rol r ON r.id_rol = u.id_rol
            WHERE r.nombre = 'Repartidor'
            ORDER BY u.nombre, u.apellidos
            """;
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexion);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);

        var lista = new List<Repartidor>();
        while (await lector.ReadAsync(cancellationToken))
        {
            lista.Add(new Repartidor
            {
                Id = lector.GetInt32(0),
                Nombre = lector.GetString(1),
                Email = lector.IsDBNull(2) ? "" : lector.GetString(2),
                Activo = lector.GetBoolean(3),
                Rol = AmaSon.Shared.Roles.Repartidor
            });
        }
        return lista;
    }

    public async Task<Repartidor?> CrearRepartidorAsync(
        string nombre, string apellidos, string email, string passwordHash, CancellationToken cancellationToken)
    {
        // 1. La cuenta. El id del rol se busca por su nombre, así no depende de cómo se numeró en la base de datos.
        const string sqlUsuario = """
            INSERT INTO usuario (email, tipo_email, password_hash, nombre, apellidos, id_rol, activo)
            SELECT @email, 'corporativo', @hash, @nombre, @apellidos, id_rol, TRUE
            FROM rol
            WHERE nombre = 'Repartidor';
            SELECT LAST_INSERT_ID();
            """;
        // 2. Su ficha de empleado: sin ella no se le pueden asignar rutas.
        const string sqlEmpleado = """
            INSERT INTO empleado (id_usuario, id_departamento, puesto, fecha_contratacion, disponibilidad)
            SELECT @id, id_departamento, 'Repartidor', CURRENT_DATE, 'disponible'
            FROM departamento
            WHERE nombre = 'Reparto'
            """;
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        // Las dos cosas o ninguna: si falla la ficha, no queda una cuenta suelta
        await using var transaccion = await conexion.BeginTransactionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sqlUsuario, conexion, transaccion);
        comando.Parameters.AddWithValue("@email", email);
        comando.Parameters.AddWithValue("@hash", passwordHash);
        comando.Parameters.AddWithValue("@nombre", nombre);
        comando.Parameters.AddWithValue("@apellidos", apellidos == "" ? null : apellidos);
        try
        {
            var id = Convert.ToInt32(await comando.ExecuteScalarAsync(cancellationToken));
            if (id == 0)
                throw new InvalidOperationException("No existe el rol 'Repartidor' en la base de datos.");

            await using var ficha = new MySqlCommand(sqlEmpleado, conexion, transaccion);
            ficha.Parameters.AddWithValue("@id", id);
            if (await ficha.ExecuteNonQueryAsync(cancellationToken) == 0)
                throw new InvalidOperationException("No existe el departamento 'Reparto' en la base de datos.");
            await transaccion.CommitAsync(cancellationToken);

            return new Repartidor
            {
                Id = id,
                Nombre = string.Join(' ', new[] { nombre, apellidos }.Where(texto => texto != "")),
                Email = email,
                PasswordHash = passwordHash,
                Rol = AmaSon.Shared.Roles.Repartidor
            };
        }
        catch (MySqlException error) when (error.ErrorCode == MySqlErrorCode.DuplicateKeyEntry
            || error.Message == "error.usuario.etiqueta_usada") // El trigger lo comprueba antes que la clave única
        {
            return null; // Ya hay una cuenta con ese email
        }
    }

    public async Task<bool> CambiarActivoAsync(int idRepartidor, bool activo, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE usuario u
            JOIN rol r ON r.id_rol = u.id_rol
            SET u.activo = @activo
            WHERE u.id_usuario = @id AND r.nombre = 'Repartidor'
            """;
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@activo", activo);
        comando.Parameters.AddWithValue("@id", idRepartidor);
        // MySqlConnector cuenta las filas encontradas, aunque ya tuvieran ese valor.
        return await comando.ExecuteNonQueryAsync(cancellationToken) > 0;
    }
}
