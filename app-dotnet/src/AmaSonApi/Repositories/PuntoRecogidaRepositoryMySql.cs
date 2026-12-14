using AmaSon.Shared.Dtos;
using MySqlConnector;

namespace AmaSonApi.Repositories;

internal sealed class PuntoRecogidaRepositoryMySql(MySqlDataSource mysql) : IPuntoRecogidaRepository
{
    public async Task<PuntoRecogidaDto?> BuscarAsync(int idUsuario, CancellationToken cancellationToken)
    {
        // 1. Datos del punto (la tabla punto_colaborador usa el id del usuario como clave)
        const string sqlPunto = """
            SELECT nombre_comercial, direccion, codigo_postal, horario, telefono
            FROM punto_colaborador
            WHERE id_usuario = @id
            """;
        // 2. Sus paquetes: los que van en una ruta hacia él y los que ya ha dejado el repartidor.
        const string sqlPaquetes = """
            SELECT p.codigo_qr, p.estado, CONCAT_WS(' ', u.nombre, u.apellidos), v.matricula
            FROM paquete p
            LEFT JOIN ruta r ON r.id_ruta = p.id_ruta
            LEFT JOIN usuario u ON u.id_usuario = r.id_repartidor
            LEFT JOIN vehiculo v ON v.id_vehiculo = r.id_vehiculo
            WHERE p.id_punto_recogida = @id AND p.estado IN ('registrado', 'en_reparto', 'en_punto')
            ORDER BY p.estado = 'en_punto', p.id_paquete
            """;

        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        string nombre, direccion, codigoPostal;
        string? horario, telefono;
        await using (var comando = new MySqlCommand(sqlPunto, conexion))
        {
            comando.Parameters.AddWithValue("@id", idUsuario);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            if (!await lector.ReadAsync(cancellationToken))
                return null;

            nombre = lector.GetString(0);
            direccion = lector.GetString(1);
            codigoPostal = lector.GetString(2);
            horario = lector.IsDBNull(3) ? null : lector.GetString(3);
            telefono = lector.IsDBNull(4) ? null : lector.GetString(4);
        }

        var paquetes = new List<PaquetePuntoDto>();
        await using (var comando = new MySqlCommand(sqlPaquetes, conexion))
        {
            comando.Parameters.AddWithValue("@id", idUsuario);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            while (await lector.ReadAsync(cancellationToken))
            {
                var enPunto = lector.GetString(1) == "en_punto";
                paquetes.Add(new PaquetePuntoDto(lector.GetString(0),
                    enPunto ? EstadoPaquetePunto.EnElPunto : EstadoPaquetePunto.EnCamino)
                {
                    Repartidor = enPunto || lector.IsDBNull(2) ? null : lector.GetString(2),
                    Matricula = enPunto || lector.IsDBNull(3) ? null : lector.GetString(3)
                });
            }
        }

        return new PuntoRecogidaDto(idUsuario, nombre, direccion, codigoPostal, horario, telefono,
            CodigoQr(idUsuario), paquetes);
    }

    // El QR del punto lleva un código fijo a partir de su id: AMS-PR-0016
    public static string CodigoQr(int idUsuario) => $"AMS-PR-{idUsuario:D4}";
}
