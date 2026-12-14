using AmaSon.Shared.Dtos;
using MySqlConnector;

namespace AmaSonApi.Repositories;

internal sealed partial class RutaRepartoRepositoryMySql(MySqlDataSource mysql) : IRutaRepartoRepository
{
    public async Task<RutaRepartoDto?> BuscarActualAsync(int idRepartidor, CancellationToken cancellationToken)
    {
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        var id = await BuscarIdAsync(conexion, null, idRepartidor, cancellationToken);
        return id is int idRuta ? await LeerRutaAsync(conexion, null, idRuta, cancellationToken) : null;
    }

    public async Task<IReadOnlyList<RutaAsignada>> ListarActualesAsync(CancellationToken cancellationToken)
    {
        // El mapa de administración muestra una ruta activa o planificada por repartidor.
        const string sql = """
            WITH actuales AS (
                SELECT id_ruta, id_repartidor, fecha, estado, id_vehiculo,
                       ROW_NUMBER() OVER (
                           PARTITION BY id_repartidor
                           ORDER BY CASE WHEN estado = 'en_curso' THEN 0 ELSE 1 END,
                                    CASE WHEN estado = 'en_curso' THEN fecha END DESC,
                                    fecha, hora_inicio, id_ruta) AS n
                FROM ruta
                WHERE estado = 'en_curso' OR (estado = 'planificada' AND fecha >= CURRENT_DATE)
            )
            SELECT a.id_ruta, a.fecha, a.estado, v.matricula,
                   a.id_repartidor, CONCAT_WS(' ', u.nombre, u.apellidos),
                   (SELECT COUNT(*) FROM paquete e WHERE e.id_ruta = a.id_ruta AND e.estado = 'entregado'),
                   p.id_paquete, p.id_pedido, p.codigo_qr,
                   COALESCE(pc.direccion, p.direccion_destino),
                   COALESCE(pc.codigo_postal, p.cp_destino), pc.nombre_comercial
            FROM actuales a
            JOIN vehiculo v ON v.id_vehiculo = a.id_vehiculo
            JOIN usuario u ON u.id_usuario = a.id_repartidor
            LEFT JOIN paquete p ON p.id_ruta = a.id_ruta AND p.estado IN ('registrado', 'en_reparto')
                AND NOT EXISTS (
                    SELECT 1 FROM evento_seguimiento e WHERE e.id_evento = (
                        SELECT MAX(ultimo.id_evento) FROM evento_seguimiento ultimo
                        WHERE ultimo.id_paquete = p.id_paquete
                          AND ultimo.estado LIKE CONCAT('jr:', a.id_ruta, ':%')
                    ) AND e.estado LIKE CONCAT('jr:', a.id_ruta, ':1:%')
                )
            LEFT JOIN punto_colaborador pc ON pc.id_usuario = p.id_punto_recogida
            WHERE a.n = 1
            ORDER BY u.nombre, u.apellidos, a.id_repartidor, p.id_paquete
            """;

        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexion);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);

        var rutas = new List<RutaAsignada>();
        List<EntregaDto>? entregas = null;
        while (await lector.ReadAsync(cancellationToken))
        {
            var idRepartidor = lector.GetInt32(4);
            if (rutas.Count == 0 || rutas[^1].IdRepartidor != idRepartidor)
            {
                entregas = [];
                var ruta = new RutaRepartoDto(
                    lector.GetInt32(0), DateOnly.FromDateTime(lector.GetDateTime(1)),
                    lector.GetString(2), lector.GetString(3), entregas);
                rutas.Add(new(idRepartidor, lector.GetString(5), ruta, Convert.ToInt32(lector.GetValue(6))));
            }

            if (!lector.IsDBNull(7))
            {
                entregas!.Add(new EntregaDto(
                    lector.GetInt32(7), lector.IsDBNull(8) ? null : lector.GetInt32(8),
                    lector.GetString(9), lector.GetString(10), lector.GetString(11),
                    lector.IsDBNull(12) ? TipoEntrega.Cliente : TipoEntrega.PuntoRecogida)
                {
                    NombrePunto = lector.IsDBNull(12) ? null : lector.GetString(12)
                });
            }
        }
        return rutas;
    }
}
