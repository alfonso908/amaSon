using AmaSon.Shared.Dtos;
using MySqlConnector;

namespace AmaSonApi.Repositories;

internal sealed class RutaRepartoRepositoryMySql(MySqlDataSource mysql) : IRutaRepartoRepository
{
    public async Task<RutaRepartoDto?> BuscarActualAsync(int idRepartidor, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT r.id_ruta, r.fecha, r.estado, v.matricula,
                   p.id_paquete, p.id_pedido, p.codigo_qr,
                   COALESCE(pc.direccion, p.direccion_destino),
                   COALESCE(pc.codigo_postal, p.cp_destino)
            FROM (
                SELECT id_ruta, fecha, estado, id_vehiculo
                FROM ruta
                WHERE id_repartidor = @repartidor
                  AND (estado = 'en_curso' OR (estado = 'planificada' AND fecha >= CURRENT_DATE))
                ORDER BY CASE WHEN estado = 'en_curso' THEN 0 ELSE 1 END,
                         CASE WHEN estado = 'en_curso' THEN fecha END DESC,
                         fecha, hora_inicio, id_ruta
                LIMIT 1
            ) r
            JOIN vehiculo v ON v.id_vehiculo = r.id_vehiculo
            LEFT JOIN paquete p ON p.id_ruta = r.id_ruta AND p.estado IN ('registrado', 'en_reparto')
            LEFT JOIN punto_colaborador pc ON pc.id_usuario = p.id_punto_recogida
            ORDER BY p.id_paquete
            """;

        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@repartidor", idRepartidor);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        if (!await lector.ReadAsync(cancellationToken))
            return null;

        var entregas = new List<EntregaDto>();
        var ruta = new RutaRepartoDto(
            lector.GetInt32(0), DateOnly.FromDateTime(lector.GetDateTime(1)),
            lector.GetString(2), lector.GetString(3), entregas);
        do
        {
            if (!lector.IsDBNull(4))
            {
                entregas.Add(new EntregaDto(
                    lector.GetInt32(4), lector.IsDBNull(5) ? null : lector.GetInt32(5),
                    lector.GetString(6), lector.GetString(7), lector.GetString(8)));
            }
        } while (await lector.ReadAsync(cancellationToken));

        return ruta;
    }
}
