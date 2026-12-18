using AmaSon.Shared.Dtos;
using MySqlConnector;

namespace AmaSonApi.Repositories;

// Tablas: pedido, cliente, linea_pedido, producto, categoria y paquete (esquema v6).
internal sealed class PedidoRepositoryMySql(MySqlDataSource mysql) : IPedidoRepository
{
    private const int MaximoPedidos = 200;

    public async Task<IReadOnlyList<PedidoResumenDto>> ListarAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT p.id_pedido, p.fecha, c.nombre, p.estado, COALESCE(SUM(l.cantidad), 0)
            FROM pedido p
            JOIN cliente c ON c.id_cliente = p.id_cliente
            LEFT JOIN linea_pedido l ON l.id_pedido = p.id_pedido
            GROUP BY p.id_pedido, p.fecha, c.nombre, p.estado
            ORDER BY p.fecha DESC, p.id_pedido DESC
            LIMIT @maximo
            """;
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@maximo", MaximoPedidos);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);

        var lista = new List<PedidoResumenDto>();
        while (await lector.ReadAsync(cancellationToken))
        {
            lista.Add(new PedidoResumenDto(
                lector.GetInt32(0), lector.GetDateTime(1), lector.GetString(2), lector.GetString(3),
                Convert.ToInt32(lector.GetValue(4))));
        }
        return lista;
    }

    public async Task<PedidoDetalleDto?> BuscarAsync(int idPedido, CancellationToken cancellationToken)
    {
        const string sqlPedido = """
            SELECT p.fecha, p.estado, p.canal, p.forma_pago,
                   c.nombre, c.email, c.telefono, c.direccion, c.codigo_postal, c.ciudad
            FROM pedido p
            JOIN cliente c ON c.id_cliente = p.id_cliente
            WHERE p.id_pedido = @id
            """;
        const string sqlLineas = """
            SELECT pr.sku, pr.nombre, ca.nombre, l.cantidad
            FROM linea_pedido l
            JOIN producto pr ON pr.id_producto = l.id_producto
            LEFT JOIN categoria ca ON ca.id_categoria = pr.id_categoria
            WHERE l.id_pedido = @id
            ORDER BY pr.nombre
            """;
        const string sqlPaquetes = """
            SELECT p.codigo_qr, p.estado,
                   COALESCE(r.fecha < CURRENT_DATE AND p.estado IN ('en_preparacion', 'enviado', 'en_reparto'), FALSE),
                   p.numero_seguimiento
            FROM paquete p
            LEFT JOIN ruta r ON r.id_ruta = p.id_ruta
            WHERE p.id_pedido = @id ORDER BY p.id_paquete
            """;

        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);

        DateTime fecha;
        string estado, canal, formaPago;
        ClientePedidoDto cliente;
        await using (var comando = new MySqlCommand(sqlPedido, conexion))
        {
            comando.Parameters.AddWithValue("@id", idPedido);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            if (!await lector.ReadAsync(cancellationToken))
                return null;

            fecha = lector.GetDateTime(0);
            estado = lector.GetString(1);
            canal = lector.GetString(2);
            formaPago = lector.GetString(3);
            cliente = new ClientePedidoDto(lector.GetString(4), Texto(lector, 5), Texto(lector, 6),
                Texto(lector, 7), Texto(lector, 8), Texto(lector, 9));
        }

        var lineas = new List<LineaPedidoDto>();
        await using (var comando = new MySqlCommand(sqlLineas, conexion))
        {
            comando.Parameters.AddWithValue("@id", idPedido);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            while (await lector.ReadAsync(cancellationToken))
            {
                lineas.Add(new LineaPedidoDto(lector.GetString(0), lector.GetString(1), Texto(lector, 2),
                    lector.GetInt32(3)));
            }
        }

        var paquetes = new List<PaquetePedidoDto>();
        await using (var comando = new MySqlCommand(sqlPaquetes, conexion))
        {
            comando.Parameters.AddWithValue("@id", idPedido);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            while (await lector.ReadAsync(cancellationToken))
                paquetes.Add(new PaquetePedidoDto(lector.GetString(0), lector.GetString(1))
                {
                    Numero = lector.GetString(3),
                    Atrasado = Convert.ToInt32(lector.GetValue(2)) == 1
                });
        }

        return new PedidoDetalleDto(idPedido, fecha, estado, canal, formaPago, cliente, lineas, paquetes);
    }

    public async Task<PaqueteEscaneadoDto?> BuscarPaqueteAsync(string codigo, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT numero_seguimiento, estado, id_pedido
            FROM paquete
            WHERE codigo_qr = @codigo OR numero_seguimiento = @codigo
            LIMIT 1
            """;
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@codigo", codigo.Trim());
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        return await lector.ReadAsync(cancellationToken)
            ? new(lector.GetString(0), lector.GetString(1), lector.IsDBNull(2) ? null : lector.GetInt32(2))
            : null;
    }

    private static string? Texto(MySqlDataReader lector, int columna) =>
        lector.IsDBNull(columna) ? null : lector.GetString(columna);
}
