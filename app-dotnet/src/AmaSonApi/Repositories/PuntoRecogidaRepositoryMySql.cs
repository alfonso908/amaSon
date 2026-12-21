using AmaSon.Shared.Dtos;
using AmaSonApi.Models;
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
        // 2. Sus paquetes: los que van hacia él, los que ya ha dejado el repartidor y los terminados hace poco.
        const string sqlPaquetes = """
            SELECT p.codigo_qr, p.estado, CONCAT_WS(' ', u.nombre, u.apellidos), v.matricula, p.id_paquete, p.numero_seguimiento
            FROM paquete p
            LEFT JOIN ruta r ON r.id_ruta = p.id_ruta
            LEFT JOIN usuario u ON u.id_usuario = r.id_repartidor
            LEFT JOIN vehiculo v ON v.id_vehiculo = r.id_vehiculo
            WHERE p.id_punto = @id AND p.tipo_entrega = 'punto_recogida'
              AND (p.estado IN ('en_preparacion', 'enviado', 'en_reparto', 'en_punto_recogida')
                   OR EXISTS (SELECT 1 FROM evento_seguimiento e
                              WHERE e.id_paquete = p.id_paquete AND e.estado = p.estado
                                AND e.fecha >= NOW() - INTERVAL 30 DAY))
            ORDER BY p.estado = 'en_punto_recogida', p.id_paquete
            """;
        // 3. El historial de esos paquetes. Los segundos que hace evitan depender de la zona horaria de MySQL.
        const string sqlCambios = """
            SELECT e.id_paquete, e.estado, TIMESTAMPDIFF(SECOND, e.fecha, NOW())
            FROM evento_seguimiento e
            JOIN paquete p ON p.id_paquete = e.id_paquete
            WHERE p.id_punto = @id AND p.tipo_entrega = 'punto_recogida'
            ORDER BY e.fecha, e.id_evento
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

        var cambios = new List<(int Paquete, CambioEstadoDto Cambio)>();
        await using (var comando = new MySqlCommand(sqlCambios, conexion))
        {
            comando.Parameters.AddWithValue("@id", idUsuario);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            while (await lector.ReadAsync(cancellationToken))
                cambios.Add((lector.GetInt32(0), new CambioEstadoDto(lector.GetString(1),
                    DateTime.UtcNow.AddSeconds(-Convert.ToInt64(lector.GetValue(2))))));
        }
        var historial = cambios.ToLookup(fila => fila.Paquete, fila => fila.Cambio);

        var paquetes = new List<PaquetePuntoDto>();
        var terminados = new List<PaquetePuntoDto>();
        await using (var comando = new MySqlCommand(sqlPaquetes, conexion))
        {
            comando.Parameters.AddWithValue("@id", idUsuario);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            while (await lector.ReadAsync(cancellationToken))
            {
                var estado = lector.GetString(1);
                var enPunto = estado == "en_punto_recogida";
                var terminado = estado is "entregado" or "devuelto" or "cancelado";
                var susCambios = historial[lector.GetInt32(4)].ToArray();
                (terminado ? terminados : paquetes).Add(new PaquetePuntoDto(lector.GetString(0),
                    enPunto ? EstadoPaquetePunto.EnElPunto : EstadoPaquetePunto.EnCamino)
                {
                    Numero = lector.GetString(5),
                    Repartidor = enPunto || terminado || lector.IsDBNull(2) ? null : lector.GetString(2),
                    Matricula = enPunto || terminado || lector.IsDBNull(3) ? null : lector.GetString(3),
                    Llegada = susCambios.LastOrDefault(cambio => cambio.Estado == "en_punto_recogida")?.Fecha,
                    EstadoActual = estado,
                    Cambios = susCambios
                });
            }
        }

        return new PuntoRecogidaDto(idUsuario, nombre, direccion, codigoPostal, horario, telefono,
            CodigoQr(idUsuario), paquetes)
        {
            Terminados = terminados.OrderByDescending(paquete => paquete.Cambios.LastOrDefault()?.Fecha).ToList()
        };
    }

    public async Task<AvisoPunto?> BuscarAvisoAsync(string codigoPaquete, CancellationToken cancellationToken)
    {
        // El cliente es el del pedido o, si no hay pedido, el que envía el paquete
        const string sqlAviso = """
            SELECT COALESCE(c.email, p.email_destinatario), COALESCE(c.nombre, p.nombre_destinatario),
                   p.numero_seguimiento, p.codigo_recogida, p.nombre_destinatario,
                   pc.nombre_comercial, pc.direccion, pc.codigo_postal, pc.ciudad, pc.horario, pc.telefono,
                   pe.id_pedido, pe.fecha, pe.subtotal, pe.coste_envio, pe.impuestos, pe.total,
                   (SELECT COUNT(*) FROM paquete otro WHERE otro.id_pedido = p.id_pedido),
                   EXISTS (SELECT 1 FROM incidencia_paquete i WHERE i.id_paquete = p.id_paquete AND i.tipo = 'ausente')
            FROM paquete p
            JOIN punto_colaborador pc ON pc.id_usuario = p.id_punto
            LEFT JOIN pedido pe ON pe.id_pedido = p.id_pedido
            LEFT JOIN cliente c ON c.id_cliente = COALESCE(pe.id_cliente, p.id_cliente)
            WHERE p.codigo_qr = @codigo AND p.tipo_entrega = 'punto_recogida'
            """;
        const string sqlProductos = """
            SELECT l.cantidad, pr.nombre
            FROM linea_pedido l
            JOIN producto pr ON pr.id_producto = l.id_producto
            WHERE l.id_pedido = @pedido
            ORDER BY pr.nombre
            """;

        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        AvisoPunto aviso;
        await using (var comando = new MySqlCommand(sqlAviso, conexion))
        {
            comando.Parameters.AddWithValue("@codigo", codigoPaquete);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            if (!await lector.ReadAsync(cancellationToken) || lector.IsDBNull(0))
                return null;

            string? Texto(int columna) => lector.IsDBNull(columna) ? null : lector.GetString(columna);
            decimal? Importe(int columna) => lector.IsDBNull(columna) ? null : lector.GetDecimal(columna);
            aviso = new AvisoPunto(lector.GetString(0), lector.GetString(1), lector.GetString(2), lector.GetString(3),
                lector.GetString(4), lector.GetString(5), lector.GetString(6), lector.GetString(7), lector.GetString(8),
                Texto(9), Texto(10), lector.IsDBNull(11) ? null : lector.GetInt32(11),
                lector.IsDBNull(12) ? null : lector.GetDateTime(12),
                Importe(13), Importe(14), Importe(15), Importe(16), Convert.ToInt32(lector.GetValue(17)))
            {
                ClienteAusente = Convert.ToInt32(lector.GetValue(18)) == 1
            };
        }
        if (aviso.Pedido is not int pedido)
            return aviso;

        var productos = new List<(int, string)>();
        await using (var comando = new MySqlCommand(sqlProductos, conexion))
        {
            comando.Parameters.AddWithValue("@pedido", pedido);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            while (await lector.ReadAsync(cancellationToken))
                productos.Add((lector.GetInt32(0), lector.GetString(1)));
        }
        return aviso with { Productos = productos };
    }

    public async Task<string?> BuzonEmpresaAsync(CancellationToken cancellationToken)
    {
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand("SELECT email FROM cuenta_correo WHERE activa = TRUE LIMIT 1", conexion);
        return await comando.ExecuteScalarAsync(cancellationToken) as string;
    }

    public async Task<IReadOnlyList<PuntoAdminDto>> ListarAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT pc.id_usuario, pc.nombre_comercial, u.email, pc.direccion, pc.codigo_postal, pc.ciudad,
                   pc.horario, pc.telefono, pc.activo AND u.activo,
                   COUNT(CASE WHEN p.estado IN ('en_preparacion', 'enviado', 'en_reparto') THEN 1 END),
                   COUNT(CASE WHEN p.estado = 'en_punto_recogida' THEN 1 END),
                   pc.latitud, pc.longitud, pc.estado = 'aprobada'
            FROM punto_colaborador pc
            JOIN usuario u ON u.id_usuario = pc.id_usuario
            LEFT JOIN paquete p ON p.id_punto = pc.id_usuario AND p.tipo_entrega = 'punto_recogida'
            GROUP BY pc.id_usuario, pc.nombre_comercial, u.email, pc.direccion, pc.codigo_postal, pc.ciudad,
                     pc.horario, pc.telefono, pc.activo, u.activo, pc.latitud, pc.longitud, pc.estado
            ORDER BY pc.nombre_comercial
            """;
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexion);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);

        var lista = new List<PuntoAdminDto>();
        while (await lector.ReadAsync(cancellationToken))
        {
            var id = lector.GetInt32(0);
            lista.Add(new PuntoAdminDto(id, lector.GetString(1), lector.IsDBNull(2) ? "" : lector.GetString(2),
                lector.GetString(3), lector.GetString(4), lector.GetString(5),
                lector.IsDBNull(6) ? null : lector.GetString(6), lector.IsDBNull(7) ? null : lector.GetString(7),
                CodigoQr(id), Convert.ToBoolean(lector.GetValue(8)),
                Convert.ToInt32(lector.GetValue(9)), Convert.ToInt32(lector.GetValue(10)))
            {
                Latitud = lector.IsDBNull(11) ? null : (double)lector.GetDecimal(11),
                Longitud = lector.IsDBNull(12) ? null : (double)lector.GetDecimal(12),
                Aprobado = Convert.ToBoolean(lector.GetValue(13))
            });
        }
        return lista;
    }

    public async Task<PuntoAdminDto?> CrearAsync(NuevoPuntoRequest punto, string passwordHash, CancellationToken cancellationToken)
    {
        // 1. La cuenta para entrar en la app (el id del rol se busca por su nombre)
        const string sqlUsuario = """
            INSERT INTO usuario (email, tipo_email, password_hash, nombre, telefono, id_rol, activo, validado)
            SELECT @email, 'personal', @hash, @nombre, @telefono, id_rol, TRUE, TRUE
            FROM rol
            WHERE nombre = 'PuntoRecogida';
            SELECT LAST_INSERT_ID();
            """;
        // 2. Los datos del punto. Lo da de alta el administrador, así que queda ya aprobado.
        const string sqlPunto = """
            INSERT INTO punto_colaborador
                (id_usuario, nombre_comercial, cif, direccion, ciudad, codigo_postal, telefono, horario,
                 activo, estado, fecha_aprobacion)
            VALUES (@id, @nombre, @cif, @direccion, @ciudad, @cp, @telefono, @horario, TRUE, 'aprobada', NOW())
            """;

        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        // Las dos cosas o ninguna: si falla el punto, no queda una cuenta suelta
        await using var transaccion = await conexion.BeginTransactionAsync(cancellationToken);
        try
        {
            int id;
            await using (var comando = new MySqlCommand(sqlUsuario, conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@email", punto.Email);
                comando.Parameters.AddWithValue("@hash", passwordHash);
                comando.Parameters.AddWithValue("@nombre", punto.Nombre);
                comando.Parameters.AddWithValue("@telefono", punto.Telefono == "" ? null : punto.Telefono);
                id = Convert.ToInt32(await comando.ExecuteScalarAsync(cancellationToken));
                if (id == 0)
                    throw new InvalidOperationException("No existe el rol de punto de recogida en la base de datos.");
            }

            await using (var comando = new MySqlCommand(sqlPunto, conexion, transaccion))
            {
                comando.Parameters.AddWithValue("@id", id);
                comando.Parameters.AddWithValue("@nombre", punto.Nombre);
                comando.Parameters.AddWithValue("@cif", punto.Cif);
                comando.Parameters.AddWithValue("@direccion", punto.Direccion);
                comando.Parameters.AddWithValue("@ciudad", punto.Ciudad);
                comando.Parameters.AddWithValue("@cp", punto.CodigoPostal);
                comando.Parameters.AddWithValue("@telefono", punto.Telefono == "" ? null : punto.Telefono);
                comando.Parameters.AddWithValue("@horario", punto.Horario == "" ? null : punto.Horario);
                await comando.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaccion.CommitAsync(cancellationToken);
            return new PuntoAdminDto(id, punto.Nombre, punto.Email, punto.Direccion, punto.CodigoPostal, punto.Ciudad,
                punto.Horario == "" ? null : punto.Horario, punto.Telefono == "" ? null : punto.Telefono,
                CodigoQr(id), Activo: true, EnCamino: 0, EnElPunto: 0);
        }
        catch (MySqlException error) when (error.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            await transaccion.RollbackAsync(CancellationToken.None);
            return null; // Ya hay una cuenta con ese email o un punto con ese CIF
        }
    }

    // El QR del punto lleva un código fijo a partir de su id: AMS-PR-0016
    public static string CodigoQr(int idUsuario) => CodigoPuntoRecogida.De(idUsuario);
}
