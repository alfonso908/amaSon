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
            SELECT p.id_pedido, p.fecha, c.nombre, p.estado, p.total, COALESCE(SUM(l.cantidad), 0)
            FROM pedido p
            JOIN cliente c ON c.id_cliente = p.id_cliente
            LEFT JOIN linea_pedido l ON l.id_pedido = p.id_pedido
            GROUP BY p.id_pedido, p.fecha, c.nombre, p.estado, p.total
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
                lector.GetDecimal(4), Convert.ToInt32(lector.GetValue(5))));
        }
        return lista;
    }

    public async Task<PedidoDetalleDto?> BuscarAsync(int idPedido, CancellationToken cancellationToken)
    {
        const string sqlPedido = """
            SELECT p.fecha, p.estado, p.canal, p.forma_pago, p.subtotal, p.coste_envio, p.impuestos, p.total,
                   c.nombre, c.email, c.telefono, c.direccion, c.codigo_postal, c.ciudad
            FROM pedido p
            JOIN cliente c ON c.id_cliente = p.id_cliente
            WHERE p.id_pedido = @id
            """;
        const string sqlLineas = """
            SELECT pr.sku, pr.nombre, ca.nombre, l.cantidad, l.precio_unitario
            FROM linea_pedido l
            JOIN producto pr ON pr.id_producto = l.id_producto
            LEFT JOIN categoria ca ON ca.id_categoria = pr.id_categoria
            WHERE l.id_pedido = @id
            ORDER BY pr.nombre
            """;
        const string sqlPaquetes = """
            SELECT codigo_qr, estado FROM paquete WHERE id_pedido = @id ORDER BY id_paquete
            """;

        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);

        DateTime fecha;
        string estado, canal, formaPago;
        decimal subtotal, envio, impuestos, total;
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
            subtotal = lector.GetDecimal(4);
            envio = lector.GetDecimal(5);
            impuestos = lector.GetDecimal(6);
            total = lector.GetDecimal(7);
            cliente = new ClientePedidoDto(lector.GetString(8), Texto(lector, 9), Texto(lector, 10),
                Texto(lector, 11), Texto(lector, 12), Texto(lector, 13));
        }

        var lineas = new List<LineaPedidoDto>();
        await using (var comando = new MySqlCommand(sqlLineas, conexion))
        {
            comando.Parameters.AddWithValue("@id", idPedido);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            while (await lector.ReadAsync(cancellationToken))
            {
                lineas.Add(new LineaPedidoDto(lector.GetString(0), lector.GetString(1), Texto(lector, 2),
                    lector.GetInt32(3), lector.GetDecimal(4)));
            }
        }

        var paquetes = new List<PaquetePedidoDto>();
        await using (var comando = new MySqlCommand(sqlPaquetes, conexion))
        {
            comando.Parameters.AddWithValue("@id", idPedido);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            while (await lector.ReadAsync(cancellationToken))
                paquetes.Add(new PaquetePedidoDto(lector.GetString(0), lector.GetString(1)));
        }

        return new PedidoDetalleDto(idPedido, fecha, estado, canal, formaPago, cliente, lineas,
            subtotal, envio, impuestos, total, paquetes);
    }

    private static string? Texto(MySqlDataReader lector, int columna) =>
        lector.IsDBNull(columna) ? null : lector.GetString(columna);
}
