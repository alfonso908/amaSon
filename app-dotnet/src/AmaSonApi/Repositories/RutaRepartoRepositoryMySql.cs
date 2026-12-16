using AmaSon.Shared.Dtos;
using MySqlConnector;

namespace AmaSonApi.Repositories;

internal sealed class RutaRepartoRepositoryMySql(MySqlDataSource mysql) : IRutaRepartoRepository
{
    public async Task<IReadOnlyList<ResumenRutaDto>> HistorialAsync(int idRepartidor, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT r.id_ruta, r.fecha, v.matricula,
                   COUNT(CASE WHEN p.estado IN ('entregado', 'en_punto_recogida') THEN 1 END),
                   COUNT(CASE WHEN p.estado = 'cancelado' THEN 1 END)
            FROM ruta r
            JOIN vehiculo v ON v.id_vehiculo = r.id_vehiculo
            LEFT JOIN paquete p ON p.id_ruta = r.id_ruta
            WHERE r.id_repartidor = @repartidor AND r.estado = 'finalizada'
            GROUP BY r.id_ruta, r.fecha, v.matricula
            ORDER BY r.fecha DESC, r.id_ruta DESC
            LIMIT 50
            """;

        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@repartidor", idRepartidor);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        var historial = new List<ResumenRutaDto>();
        while (await lector.ReadAsync(cancellationToken))
            historial.Add(new(lector.GetInt32(0), DateOnly.FromDateTime(lector.GetDateTime(1)),
                lector.GetString(2), lector.GetInt32(3), lector.GetInt32(4)));
        return historial;
    }

    public async Task<RutaRepartoDto?> BuscarActualAsync(int idRepartidor, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT r.id_ruta, r.fecha, r.estado, v.matricula,
                   p.id_paquete, p.id_pedido, p.codigo_qr,
                   COALESCE(pc.direccion, p.direccion_destino, ''),
                   COALESCE(pc.codigo_postal, p.cp_destino), p.tipo_entrega, p.orden_ruta,
                   p.estado
            FROM (
                SELECT id_ruta, fecha, estado, id_vehiculo, hora_inicio
                FROM ruta
                WHERE id_repartidor = @repartidor
                  AND (estado = 'en_curso' OR (estado = 'planificada' AND fecha >= CURRENT_DATE))
                ORDER BY CASE WHEN estado = 'en_curso' THEN 0 ELSE 1 END,
                         CASE WHEN estado = 'en_curso' THEN fecha END DESC,
                         fecha, hora_inicio, id_ruta
                LIMIT 1
            ) r
            JOIN vehiculo v ON v.id_vehiculo = r.id_vehiculo
            LEFT JOIN paquete p ON p.id_ruta = r.id_ruta
            LEFT JOIN punto_colaborador pc ON pc.id_usuario = p.id_punto AND p.tipo_entrega = 'punto_recogida'
            ORDER BY p.id_paquete
            """;

        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@repartidor", idRepartidor);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        if (!await lector.ReadAsync(cancellationToken))
            return null;

        var entregas = new List<EntregaDto>();
        var noPendientes = new List<EntregaDto>();
        var ruta = new RutaRepartoDto(
            lector.GetInt32(0), DateOnly.FromDateTime(lector.GetDateTime(1)),
            lector.GetString(2), lector.GetString(3), entregas)
        {
            PermiteConfirmar = lector.GetString(2) == "en_curso"
        };
        do
        {
            if (!lector.IsDBNull(4))
            {
                var estado = lector.GetString(11);
                var paquete = new EntregaDto(
                    lector.GetInt32(4), lector.IsDBNull(5) ? null : lector.GetInt32(5),
                    lector.GetString(6), lector.GetString(7), lector.IsDBNull(8) ? "" : lector.GetString(8),
                    Tipo(lector.GetString(9)),
                    lector.IsDBNull(10) ? null : lector.GetInt32(10)) { Estado = estado };
                if (estado is "en_preparacion" or "enviado" or "en_reparto")
                    entregas.Add(paquete);
                else
                    noPendientes.Add(paquete);
            }
        } while (await lector.ReadAsync(cancellationToken));

        await lector.CloseAsync();
        ruta = ruta with
        {
            PaquetesNoPendientes = noPendientes,
            EntregadosPrevios = noPendientes.Count(p => p.Estado is "entregado" or "en_punto_recogida"),
            Cancelados = noPendientes.Count(p => p.Estado == "cancelado")
        };
        ruta = ConEntregasHechas(ruta, await LeerEntregasHechasAsync(conexion, [ruta.Id], cancellationToken));

        const string sqlRecogidas = """
            SELECT d.id_devolucion, d.estado,
                   COALESCE(pc.direccion, p.direccion_destino, ''),
                   COALESCE(pc.codigo_postal, p.cp_destino, ''), d.id_punto, d.orden_ruta
            FROM devolucion d
            JOIN ruta r ON r.id_ruta = d.id_ruta
            JOIN paquete p ON p.id_paquete = d.id_paquete
            LEFT JOIN punto_colaborador pc ON pc.id_usuario = d.id_punto
            WHERE d.id_ruta = @ruta AND r.id_repartidor = @repartidor
              AND d.estado IN ('pendiente', 'recogida', 'recibida', 'reembolsada')
            ORDER BY d.id_devolucion
            """;
        await using var consulta = new MySqlCommand(sqlRecogidas, conexion);
        consulta.Parameters.AddWithValue("@ruta", ruta.Id);
        consulta.Parameters.AddWithValue("@repartidor", idRepartidor);
        await using var datos = await consulta.ExecuteReaderAsync(cancellationToken);
        var devoluciones = new List<DevolucionDto>();
        while (await datos.ReadAsync(cancellationToken))
            devoluciones.Add(new(datos.GetInt32(0), datos.GetString(1) != "pendiente",
                datos.GetString(2), datos.GetString(3),
                datos.IsDBNull(4) ? TipoEntrega.Cliente : TipoEntrega.PuntoRecogida,
                datos.IsDBNull(5) ? null : datos.GetInt32(5)));
        return ruta with { Devoluciones = devoluciones };
    }

    public async Task<IReadOnlyList<RutaAsignada>> ListarActualesAsync(CancellationToken cancellationToken)
    {
        // La misma regla que BuscarActualAsync, pero para todos los repartidores a la vez:
        // ROW_NUMBER numera las rutas de cada uno y nos quedamos con la primera (n = 1).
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
                   (SELECT COUNT(*) FROM paquete e WHERE e.id_ruta = a.id_ruta AND e.estado IN ('entregado', 'en_punto_recogida')),
                   p.id_paquete, p.id_pedido, p.codigo_qr,
                   COALESCE(pc.direccion, p.direccion_destino),
                   COALESCE(pc.codigo_postal, p.cp_destino), p.tipo_entrega, p.orden_ruta
            FROM actuales a
            JOIN vehiculo v ON v.id_vehiculo = a.id_vehiculo
            JOIN usuario u ON u.id_usuario = a.id_repartidor
            LEFT JOIN paquete p ON p.id_ruta = a.id_ruta AND p.estado IN ('en_preparacion', 'enviado', 'en_reparto')
            LEFT JOIN punto_colaborador pc ON pc.id_usuario = p.id_punto AND p.tipo_entrega = 'punto_recogida'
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
                    lector.GetString(2), lector.GetString(3), entregas)
                {
                    EntregadosPrevios = Convert.ToInt32(lector.GetValue(6))
                };
                rutas.Add(new(idRepartidor, lector.GetString(5), ruta, ruta.EntregadosPrevios));
            }

            if (!lector.IsDBNull(7))
            {
                entregas!.Add(new EntregaDto(
                    lector.GetInt32(7), lector.IsDBNull(8) ? null : lector.GetInt32(8),
                    lector.GetString(9), lector.GetString(10), lector.GetString(11), Tipo(lector.GetString(12)),
                    lector.IsDBNull(13) ? null : lector.GetInt32(13)));
            }
        }
        await lector.CloseAsync();

        var hechas = await LeerEntregasHechasAsync(conexion, rutas.Select(ruta => ruta.Ruta.Id).ToArray(), cancellationToken);
        return rutas.Select(asignada => asignada with { Ruta = ConEntregasHechas(asignada.Ruta, hechas) }).ToArray();
    }

    private static TipoEntrega Tipo(string tipoEntrega) =>
        tipoEntrega == "punto_recogida" ? TipoEntrega.PuntoRecogida : TipoEntrega.Cliente;

    // EntregadosPrevios se queda con las que no tienen ubicación: no se pueden marcar en el mapa, pero cuentan.
    private static RutaRepartoDto ConEntregasHechas(RutaRepartoDto ruta, ILookup<int, EntregaHechaDto> hechas)
    {
        var conUbicacion = hechas[ruta.Id].ToArray();
        return ruta with
        {
            EntregasHechas = conUbicacion,
            EntregadosPrevios = Math.Max(0, ruta.EntregadosPrevios - conUbicacion.Length)
        };
    }

    // Dónde y cuándo se entregó cada paquete de esas rutas, por id de ruta
    private static async Task<ILookup<int, EntregaHechaDto>> LeerEntregasHechasAsync(
        MySqlConnection conexion, IReadOnlyCollection<int> rutas, CancellationToken cancellationToken)
    {
        var lista = new List<(int Ruta, EntregaHechaDto Entrega)>();
        if (rutas.Count > 0)
        {
            // Son números que salen de la base, no texto del usuario: se pueden poner en la consulta
            var sql = $"""
                SELECT p.id_ruta, p.codigo_qr, COALESCE(pc.direccion, p.direccion_destino), p.tipo_entrega,
                       e.latitud, e.longitud, TIMESTAMPDIFF(SECOND, e.fecha, NOW())
                FROM paquete p
                JOIN evento_seguimiento e ON e.id_paquete = p.id_paquete
                 AND e.estado = IF(p.tipo_entrega = 'punto_recogida', 'en_punto_recogida', 'entregado')
                LEFT JOIN punto_colaborador pc ON pc.id_usuario = p.id_punto AND p.tipo_entrega = 'punto_recogida'
                WHERE p.id_ruta IN ({string.Join(',', rutas)}) AND p.estado IN ('entregado', 'en_punto_recogida')
                  AND e.latitud IS NOT NULL AND e.longitud IS NOT NULL
                ORDER BY e.fecha, e.id_evento
                """;
            await using var comando = new MySqlCommand(sql, conexion);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            while (await lector.ReadAsync(cancellationToken))
                lista.Add((lector.GetInt32(0), new EntregaHechaDto
                {
                    CodigoPedido = lector.GetString(1),
                    Destino = lector.GetString(2),
                    Tipo = Tipo(lector.GetString(3)),
                    Lat = (double)lector.GetDecimal(4),
                    Lon = (double)lector.GetDecimal(5),
                    Hora = DateTime.UtcNow.AddSeconds(-Convert.ToInt64(lector.GetValue(6)))
                }));
        }
        return lista.ToLookup(fila => fila.Ruta, fila => fila.Entrega);
    }
}
