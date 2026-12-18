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

    public async Task<AlmacenRuta?> BuscarAlmacenAsync(int idRuta, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT a.nombre, CONCAT_WS(', ', a.direccion, CONCAT_WS(' ', a.codigo_postal, a.ciudad)), a.latitud, a.longitud
            FROM ruta r JOIN almacen a ON a.id_almacen = r.id_almacen
            WHERE r.id_ruta = @ruta
            """;
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@ruta", idRuta);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        if (!await lector.ReadAsync(cancellationToken))
            return null;

        return new(lector.GetString(0), lector.GetString(1),
            lector.IsDBNull(2) ? null : (double)lector.GetDecimal(2),
            lector.IsDBNull(3) ? null : (double)lector.GetDecimal(3));
    }

    public async Task<RutaRepartoDto?> BuscarActualAsync(int idRepartidor, CancellationToken cancellationToken)
    {
        const string sql = $"""
            SELECT r.id_ruta, r.fecha, r.estado, v.matricula,
                   p.id_paquete, p.id_pedido, p.codigo_qr,
                   COALESCE(pc.direccion, p.direccion_destino, ''),
                   COALESCE(pc.codigo_postal, p.cp_destino), p.tipo_entrega, p.orden_ruta,
                   p.estado, p.numero_seguimiento, pc.id_usuario, pc.nombre_comercial
            FROM (
                SELECT r.id_ruta, r.fecha, r.estado, r.id_vehiculo
                FROM ruta r
                WHERE r.id_repartidor = @repartidor AND {RutaActual.Abierta}
                ORDER BY {RutaActual.Orden}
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
                    lector.IsDBNull(10) ? null : lector.GetInt32(10))
                {
                    Estado = estado,
                    Numero = lector.GetString(12),
                    CodigoPunto = lector.IsDBNull(13) ? null : CodigoPuntoRecogida.De(lector.GetInt32(13)),
                    NombrePunto = lector.IsDBNull(14) ? null : lector.GetString(14)
                };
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
        return RehacerSiAtrasada(ruta with { Devoluciones = devoluciones });
    }

    // Una ruta atrasada vuelve a salir del almacén: el orden del primer día ya no vale. Sin orden, PlanificadorRutas
    // calcula el mejor recorrido desde el almacén con lo que falta.
    private static RutaRepartoDto RehacerSiAtrasada(RutaRepartoDto ruta) => !ruta.Atrasada ? ruta : ruta with
    {
        Entregas = ruta.Entregas.Select(entrega => entrega with { Orden = null }).ToArray(),
        Devoluciones = ruta.Devoluciones.Select(devolucion => devolucion with { Orden = null }).ToArray()
    };

    // Cuántas rutas finalizadas se enseñan en el mapa del administrador (las más recientes)
    private const int MaximoFinalizadas = 50;

    public Task<IReadOnlyList<RutaAsignada>> ListarActualesAsync(CancellationToken cancellationToken) =>
        ListarAsync("SELECT * FROM abiertas WHERE n = 1", "u.nombre, u.apellidos, a.id_repartidor", cancellationToken);

    public Task<IReadOnlyList<RutaAsignada>> ListarOtrasAsync(CancellationToken cancellationToken) =>
        ListarAsync($"""
            SELECT * FROM abiertas WHERE n > 1
            UNION ALL
            (SELECT id_ruta, id_repartidor, fecha, estado, id_vehiculo, 0 FROM ruta
             WHERE estado = 'finalizada' ORDER BY fecha DESC, id_ruta DESC LIMIT {MaximoFinalizadas})
            """, "a.estado = 'finalizada', a.fecha DESC", cancellationToken);

    public Task<IReadOnlyList<RutaAsignada>> ListarDelDiaAsync(DateOnly fecha, CancellationToken cancellationToken) =>
        ListarAsync($"""
            SELECT r.id_ruta, r.id_repartidor, r.fecha, r.estado, r.id_vehiculo, COALESCE(x.n, 0) AS n
            FROM ruta r LEFT JOIN abiertas x ON x.id_ruta = r.id_ruta
            WHERE r.fecha = @fecha
               OR (@fecha = CURRENT_DATE AND r.fecha < CURRENT_DATE AND r.estado <> 'finalizada' AND {RutaActual.ConPaquetes})
            """, "a.estado = 'finalizada', u.nombre, u.apellidos, a.id_repartidor", cancellationToken, fecha);

    // elegidas y orden son textos fijos de esta clase, nunca del usuario
    private async Task<IReadOnlyList<RutaAsignada>> ListarAsync(
        string elegidas, string orden, CancellationToken cancellationToken, DateOnly? fecha = null)
    {
        // La misma regla que BuscarActualAsync, pero para todos los repartidores a la vez:
        // ROW_NUMBER numera las rutas abiertas de cada uno; la primera (n = 1) es la actual.
        var sql = $"""
            WITH abiertas AS (
                SELECT r.id_ruta, r.id_repartidor, r.fecha, r.estado, r.id_vehiculo,
                       ROW_NUMBER() OVER (PARTITION BY r.id_repartidor ORDER BY {RutaActual.Orden}) AS n
                FROM ruta r
                WHERE {RutaActual.Abierta}
            ),
            elegidas AS (
                {elegidas}
            )
            SELECT a.id_ruta, a.fecha, a.estado, v.matricula,
                   a.id_repartidor, CONCAT_WS(' ', u.nombre, u.apellidos),
                   (SELECT COUNT(*) FROM paquete e WHERE e.id_ruta = a.id_ruta AND e.estado IN ('entregado', 'en_punto_recogida')),
                   p.id_paquete, p.id_pedido, p.codigo_qr,
                   COALESCE(pc.direccion, p.direccion_destino),
                   COALESCE(pc.codigo_postal, p.cp_destino), p.tipo_entrega, p.orden_ruta, a.n
            FROM elegidas a
            JOIN vehiculo v ON v.id_vehiculo = a.id_vehiculo
            JOIN usuario u ON u.id_usuario = a.id_repartidor
            LEFT JOIN paquete p ON p.id_ruta = a.id_ruta AND p.estado IN ('en_preparacion', 'enviado', 'en_reparto')
            LEFT JOIN punto_colaborador pc ON pc.id_usuario = p.id_punto AND p.tipo_entrega = 'punto_recogida'
            ORDER BY {orden}, a.id_ruta, p.id_paquete
            """;

        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexion);
        if (fecha is not null)
            comando.Parameters.AddWithValue("@fecha", fecha);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);

        var rutas = new List<RutaAsignada>();
        List<EntregaDto>? entregas = null;
        while (await lector.ReadAsync(cancellationToken))
        {
            if (rutas.Count == 0 || rutas[^1].Ruta.Id != lector.GetInt32(0))
            {
                entregas = [];
                var ruta = new RutaRepartoDto(
                    lector.GetInt32(0), DateOnly.FromDateTime(lector.GetDateTime(1)),
                    lector.GetString(2), lector.GetString(3), entregas)
                {
                    EntregadosPrevios = Convert.ToInt32(lector.GetValue(6))
                };
                rutas.Add(new(lector.GetInt32(4), lector.GetString(5), ruta, ruta.EntregadosPrevios)
                {
                    EsActual = Convert.ToInt32(lector.GetValue(14)) == 1
                });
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

        var hechas = await LeerEntregasHechasAsync(conexion, rutas.Select(ruta => ruta.Ruta.Id).ToArray(), cancellationToken,
            paraAdministrador: true);
        return rutas.Select(asignada => asignada with
        {
            Ruta = RehacerSiAtrasada(ConEntregasHechas(asignada.Ruta, hechas)),
            SinUbicar = hechas[asignada.Ruta.Id].Where(entrega => entrega.Aproximada).ToArray()
        }).ToArray();
    }

    private static TipoEntrega Tipo(string tipoEntrega) =>
        tipoEntrega == "punto_recogida" ? TipoEntrega.PuntoRecogida : TipoEntrega.Cliente;

    // EntregadosPrevios se queda con las que no tienen ubicación: no se pueden marcar en el mapa, pero cuentan.
    private static RutaRepartoDto ConEntregasHechas(RutaRepartoDto ruta, ILookup<int, EntregaHechaDto> hechas)
    {
        var conUbicacion = hechas[ruta.Id].Where(entrega => !entrega.Aproximada).ToArray();
        return ruta with
        {
            EntregasHechas = conUbicacion,
            EntregadosPrevios = Math.Max(0, ruta.EntregadosPrevios - conUbicacion.Length)
        };
    }

    // Dónde y cuándo se entregó cada paquete de esas rutas, por id de ruta.
    // Para el administrador se añaden el pedido y el destinatario, y también las entregas sin posición (Aproximada).
    private static async Task<ILookup<int, EntregaHechaDto>> LeerEntregasHechasAsync(
        MySqlConnection conexion, IReadOnlyCollection<int> rutas, CancellationToken cancellationToken,
        bool paraAdministrador = false)
    {
        var lista = new List<(int Ruta, EntregaHechaDto Entrega)>();
        if (rutas.Count > 0)
        {
            // Son números que salen de la base, no texto del usuario: se pueden poner en la consulta
            var sql = $"""
                SELECT p.id_ruta, p.codigo_qr, COALESCE(pc.direccion, p.direccion_destino), p.tipo_entrega,
                       e.latitud, e.longitud, TIMESTAMPDIFF(SECOND, e.fecha, NOW()),
                       p.id_pedido, p.nombre_destinatario, COALESCE(pc.codigo_postal, p.cp_destino)
                FROM paquete p
                JOIN evento_seguimiento e ON e.id_paquete = p.id_paquete
                 AND e.estado = IF(p.tipo_entrega = 'punto_recogida', 'en_punto_recogida', 'entregado')
                LEFT JOIN punto_colaborador pc ON pc.id_usuario = p.id_punto AND p.tipo_entrega = 'punto_recogida'
                WHERE p.id_ruta IN ({string.Join(',', rutas)}) AND p.estado IN ('entregado', 'en_punto_recogida')
                  {(paraAdministrador ? "" : "AND e.latitud IS NOT NULL AND e.longitud IS NOT NULL")}
                ORDER BY e.fecha, e.id_evento
                """;
            await using var comando = new MySqlCommand(sql, conexion);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            while (await lector.ReadAsync(cancellationToken))
            {
                var ubicada = !lector.IsDBNull(4) && !lector.IsDBNull(5);
                var entrega = new EntregaHechaDto
                {
                    CodigoPedido = lector.GetString(1),
                    Destino = lector.GetString(2),
                    Tipo = Tipo(lector.GetString(3)),
                    Lat = ubicada ? (double)lector.GetDecimal(4) : 0,
                    Lon = ubicada ? (double)lector.GetDecimal(5) : 0,
                    Hora = DateTime.UtcNow.AddSeconds(-Convert.ToInt64(lector.GetValue(6))),
                    Aproximada = !ubicada
                };
                if (paraAdministrador)
                {
                    entrega.IdPedido = lector.IsDBNull(7) ? null : lector.GetInt32(7);
                    entrega.Destinatario = lector.GetString(8);
                    entrega.CodigoPostal = lector.GetString(9);
                }
                lista.Add((lector.GetInt32(0), entrega));
            }
        }
        return lista.ToLookup(fila => fila.Ruta, fila => fila.Entrega);
    }
}
