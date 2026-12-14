using AmaSon.Shared.Dtos;
using MySqlConnector;

namespace AmaSonApi.Repositories;

internal sealed class RutaRepartoRepositoryMySql(MySqlDataSource mysql, IConfiguration config) : IRutaRepartoRepository
{
    // Compatibilidad con el esquema de clase y el esquema provisional.
    private readonly string _columnaPunto = config.GetConnectionString("AmaSonLectura") is null
        ? "id_punto_recogida" : "id_punto";

    public async Task<RutaRepartoDto?> BuscarActualAsync(int idRepartidor, CancellationToken cancellationToken)
    {
        var sql = $"""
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
            LEFT JOIN paquete p ON p.id_ruta = r.id_ruta AND p.estado IN ('registrado', 'enviado', 'en_reparto')
            LEFT JOIN punto_colaborador pc ON pc.id_usuario = p.{_columnaPunto}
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

    public async Task<IReadOnlyList<RutaAsignada>> ListarActualesAsync(CancellationToken cancellationToken)
    {
        // La misma regla que BuscarActualAsync, pero para todos los repartidores a la vez:
        // ROW_NUMBER numera las rutas de cada uno y nos quedamos con la primera (n = 1).
        var sql = $"""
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
                   (SELECT COUNT(*) FROM paquete e WHERE e.id_ruta = a.id_ruta AND e.estado IN ('entregado', 'en_punto_recogida', 'en_punto')),
                   p.id_paquete, p.id_pedido, p.codigo_qr,
                   COALESCE(pc.direccion, p.direccion_destino),
                   COALESCE(pc.codigo_postal, p.cp_destino)
            FROM actuales a
            JOIN vehiculo v ON v.id_vehiculo = a.id_vehiculo
            JOIN usuario u ON u.id_usuario = a.id_repartidor
            LEFT JOIN paquete p ON p.id_ruta = a.id_ruta AND p.estado IN ('registrado', 'enviado', 'en_reparto')
            LEFT JOIN punto_colaborador pc ON pc.id_usuario = p.{_columnaPunto}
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
                    lector.GetString(9), lector.GetString(10), lector.GetString(11)));
            }
        }
        return rutas;
    }
}
