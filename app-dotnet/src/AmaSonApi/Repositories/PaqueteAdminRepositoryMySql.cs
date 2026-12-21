using AmaSon.Shared.Dtos;
using MySqlConnector;

namespace AmaSonApi.Repositories;

// Tablas: paquete, empresa, ruta, usuario (el repartidor), vehiculo, punto_colaborador y evento_seguimiento.
internal sealed class PaqueteAdminRepositoryMySql(MySqlDataSource mysql) : IPaqueteAdminRepository
{
    private const string Consulta = """
        SELECT p.id_paquete, p.numero_seguimiento, p.codigo_qr, p.estado, p.nombre_destinatario,
               p.direccion_destino, p.cp_destino, p.id_pedido, p.id_ruta, r.fecha, p.orden_ruta,
               CONCAT_WS(' ', u.nombre, u.apellidos), v.matricula, pc.nombre_comercial, p.telefono_destino,
               p.email_destinatario, p.peso_kg, p.codigo_recogida, COALESCE(p.nombre_origen, e.nombre),
               CONCAT_WS(', ', p.direccion_origen, p.cp_origen), p.fecha_estimada, p.fecha_entrega,
               p.entregado_en, p.dni_receptor, pc.id_usuario
        FROM paquete p
        JOIN empresa e ON e.id_empresa = p.id_empresa
        LEFT JOIN ruta r ON r.id_ruta = p.id_ruta
        LEFT JOIN usuario u ON u.id_usuario = r.id_repartidor
        LEFT JOIN vehiculo v ON v.id_vehiculo = r.id_vehiculo
        LEFT JOIN punto_colaborador pc ON pc.id_usuario = p.id_punto
        """;

    public async Task<IReadOnlyList<PaqueteAdminDto>?> ListarDeRutaAsync(int idRuta, CancellationToken cancellationToken)
    {
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using (var existe = new MySqlCommand("SELECT 1 FROM ruta WHERE id_ruta = @ruta", conexion))
        {
            existe.Parameters.AddWithValue("@ruta", idRuta);
            if (await existe.ExecuteScalarAsync(cancellationToken) is null)
                return null;
        }

        await using var comando = new MySqlCommand(
            $"{Consulta} WHERE p.id_ruta = @ruta ORDER BY p.orden_ruta IS NULL, p.orden_ruta, p.id_paquete", conexion);
        comando.Parameters.AddWithValue("@ruta", idRuta);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        var lista = new List<PaqueteAdminDto>();
        while (await lector.ReadAsync(cancellationToken))
            lista.Add(Leer(lector));
        return lista;
    }

    public Task<PaqueteAdminDto?> BuscarAsync(int idPaquete, CancellationToken cancellationToken) =>
        BuscarUnoAsync("p.id_paquete = @id", comando => comando.Parameters.AddWithValue("@id", idPaquete), cancellationToken);

    public Task<PaqueteAdminDto?> BuscarPorCodigoAsync(string codigo, CancellationToken cancellationToken) =>
        // Si lo leído vale para dos paquetes, gana el QR, luego el número y por último el id
        BuscarUnoAsync("""
            p.codigo_qr = @codigo OR p.numero_seguimiento IN (@codigo, @numero) OR p.id_paquete = @id
            ORDER BY p.codigo_qr = @codigo DESC, p.numero_seguimiento IN (@codigo, @numero) DESC
            """,
            comando =>
            {
                comando.Parameters.AddWithValue("@codigo", codigo.Trim());
                comando.Parameters.AddWithValue("@numero", (object?)CodigoPaquete.NumeroCompleto(codigo) ?? DBNull.Value);
                comando.Parameters.AddWithValue("@id", (object?)CodigoPaquete.Id(codigo) ?? DBNull.Value);
            }, cancellationToken);

    private async Task<PaqueteAdminDto?> BuscarUnoAsync(string condicion, Action<MySqlCommand> parametros, CancellationToken cancellationToken)
    {
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        PaqueteAdminDto paquete;
        await using (var comando = new MySqlCommand($"{Consulta} WHERE {condicion} LIMIT 1", conexion))
        {
            parametros(comando);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            if (!await lector.ReadAsync(cancellationToken))
                return null;
            paquete = Leer(lector);
        }

        const string sqlEventos = """
            SELECT fecha, estado, ciudad FROM evento_seguimiento
            WHERE id_paquete = @id
            ORDER BY fecha, id_evento
            """;
        await using var eventos = new MySqlCommand(sqlEventos, conexion);
        eventos.Parameters.AddWithValue("@id", paquete.IdPaquete);
        await using var filas = await eventos.ExecuteReaderAsync(cancellationToken);
        var lista = new List<EventoPaqueteDto>();
        while (await filas.ReadAsync(cancellationToken))
            lista.Add(new(filas.GetDateTime(0), filas.GetString(1), Texto(filas, 2)));
        return paquete with { Eventos = lista };
    }

    private static PaqueteAdminDto Leer(MySqlDataReader lector) =>
        new(lector.GetInt32(0), lector.GetString(1), lector.GetString(2), lector.GetString(3),
            lector.GetString(4), lector.GetString(5), lector.GetString(6))
        {
            IdPedido = Entero(lector, 7),
            IdRuta = Entero(lector, 8),
            FechaRuta = lector.IsDBNull(9) ? null : DateOnly.FromDateTime(lector.GetDateTime(9)),
            Orden = Entero(lector, 10),
            Repartidor = Vacio(Texto(lector, 11)),
            Matricula = Texto(lector, 12),
            Punto = Texto(lector, 13),
            Telefono = Texto(lector, 14),
            Email = Texto(lector, 15),
            PesoKg = lector.GetDecimal(16),
            CodigoRecogida = Texto(lector, 17),
            Remitente = Texto(lector, 18),
            Origen = Vacio(Texto(lector, 19)),
            FechaEstimada = lector.IsDBNull(20) ? null : lector.GetDateTime(20),
            FechaEntrega = lector.IsDBNull(21) ? null : lector.GetDateTime(21),
            EntregadoEn = Texto(lector, 22),
            DniReceptor = Texto(lector, 23),
            CodigoPunto = lector.IsDBNull(24) ? null : CodigoPuntoRecogida.De(lector.GetInt32(24))
        };

    private static int? Entero(MySqlDataReader lector, int columna) =>
        lector.IsDBNull(columna) ? null : Convert.ToInt32(lector.GetValue(columna));

    private static string? Texto(MySqlDataReader lector, int columna) =>
        lector.IsDBNull(columna) ? null : lector.GetString(columna);

    private static string? Vacio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto;
}
