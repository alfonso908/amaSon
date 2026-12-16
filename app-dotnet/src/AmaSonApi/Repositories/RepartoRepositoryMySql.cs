using AmaSon.Shared;
using AmaSon.Shared.Dtos;
using MySqlConnector;

namespace AmaSonApi.Repositories;

// El estado de un paquete no se puede cambiar a mano: se registra un evento en evento_seguimiento y
// los triggers de la base comprueban que el cambio es posible y actualizan el paquete.
internal sealed class RepartoRepositoryMySql(MySqlDataSource mysql) : IRepartoRepository
{
    // Una posición más antigua que esto ya no se enseña: el repartidor ha cerrado la app o no tiene cobertura.
    private const int MinutosPosicion = 10;

    public async Task<string?> ComenzarRutaAsync(int idRepartidor, int idRuta, CancellationToken cancellationToken)
    {
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var transaccion = await conexion.BeginTransactionAsync(cancellationToken);

        string estado, estadoVehiculo, matricula;
        bool esDeHoy;
        await using (var comando = new MySqlCommand("""
            SELECT r.estado, r.fecha = CURRENT_DATE, v.estado, v.matricula
            FROM ruta r
            JOIN vehiculo v ON v.id_vehiculo = r.id_vehiculo
            WHERE r.id_ruta = @ruta AND r.id_repartidor = @repartidor
            FOR UPDATE
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@ruta", idRuta);
            comando.Parameters.AddWithValue("@repartidor", idRepartidor);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            if (!await lector.ReadAsync(cancellationToken))
                return "Esa ruta no es tuya.";

            estado = lector.GetString(0);
            esDeHoy = Convert.ToBoolean(lector.GetValue(1));
            estadoVehiculo = lector.GetString(2);
            matricula = lector.GetString(3);
        }

        if (estado == "en_curso")
            return null; // Ya había salido (por ejemplo, se repitió la petición)
        if (estado != "planificada")
            return "Esta ruta ya está terminada.";
        if (!esDeHoy)
            return "Solo se pueden empezar las rutas de hoy.";
        if (estadoVehiculo != "disponible")
            return $"La furgoneta {matricula} no está disponible. Avisa a logística.";

        await using (var comando = new MySqlCommand("""
            UPDATE ruta r
            JOIN vehiculo v ON v.id_vehiculo = r.id_vehiculo
            SET r.estado = 'en_curso', r.hora_inicio = CURRENT_TIME, v.estado = 'en_ruta'
            WHERE r.id_ruta = @ruta
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@ruta", idRuta);
            await comando.ExecuteNonQueryAsync(cancellationToken);
        }

        // Los paquetes ya cargados pasan a reparto. Uno a uno: el trigger modifica la tabla paquete.
        var cargados = new List<int>();
        await using (var comando = new MySqlCommand(
            "SELECT id_paquete FROM paquete WHERE id_ruta = @ruta AND estado = 'enviado'", conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@ruta", idRuta);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            while (await lector.ReadAsync(cancellationToken))
                cargados.Add(lector.GetInt32(0));
        }
        foreach (var idPaquete in cargados)
            await RegistrarEventoAsync(conexion, transaccion, idPaquete, "en_reparto", idRepartidor, "sistema", null, cancellationToken);

        await transaccion.CommitAsync(cancellationToken);
        return null;
    }

    public async Task<(EntregaHechaDto? Entrega, string? Error)> ConfirmarEntregaAsync(
        int idRepartidor, int idRuta, ConfirmarEntregaRequest peticion, CoordenadaDto posicion,
        CancellationToken cancellationToken)
    {
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var transaccion = await conexion.BeginTransactionAsync(cancellationToken);

        int idPaquete;
        int? idPunto;
        string estado, estadoRuta;
        EntregaHechaDto entrega;
        await using (var comando = new MySqlCommand("""
            SELECT p.id_paquete, p.codigo_qr, p.estado, p.tipo_entrega, p.id_punto, r.estado,
                   COALESCE(pc.direccion, p.direccion_destino)
            FROM paquete p
            JOIN ruta r ON r.id_ruta = p.id_ruta
            LEFT JOIN punto_colaborador pc ON pc.id_usuario = p.id_punto AND p.tipo_entrega = 'punto_recogida'
            WHERE p.codigo_qr = @codigo AND p.id_ruta = @ruta AND r.id_repartidor = @repartidor
            FOR UPDATE
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@codigo", peticion.CodigoPedido.Trim());
            comando.Parameters.AddWithValue("@ruta", idRuta);
            comando.Parameters.AddWithValue("@repartidor", idRepartidor);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            if (!await lector.ReadAsync(cancellationToken))
                return (null, "El paquete no está en tu ruta.");

            idPaquete = lector.GetInt32(0);
            estado = lector.GetString(2);
            idPunto = lector.IsDBNull(4) ? null : lector.GetInt32(4);
            estadoRuta = lector.GetString(5);
            entrega = new EntregaHechaDto
            {
                CodigoPedido = lector.GetString(1),
                Tipo = lector.GetString(3) == "punto_recogida" ? TipoEntrega.PuntoRecogida : TipoEntrega.Cliente,
                Destino = lector.GetString(6),
                Lat = posicion.Latitud,
                Lon = posicion.Longitud,
                Hora = DateTime.UtcNow
            };
        }

        if (estado is "entregado" or "en_punto_recogida")
            return (entrega, null); // Ya estaba confirmado (la respuesta anterior no llegó al móvil)
        if (estado == "cancelado")
            return (null, "Este paquete está cancelado. No lo entregues: devuélvelo al almacén.");
        if (estado is not ("en_preparacion" or "enviado" or "en_reparto"))
            return (null, "El paquete no está pendiente en tu ruta.");
        if (estadoRuta != "en_curso")
            return (null, "Comienza la ruta en Inicio antes de entregar.");

        var esCliente = entrega.Tipo == TipoEntrega.Cliente;
        if (esCliente)
        {
            // La app ya lo comprueba, pero la API no se fía: vuelve a validar el DNI/NIE y la firma
            if (ValidadorDni.Error(peticion.Dni) is { } errorDni)
                return (null, errorDni);
            if (!FirmaCompacta.EsValida(peticion.Firma))
                return (null, "Falta la firma de quien recoge el paquete.");

            await using var comando = new MySqlCommand(
                "UPDATE paquete SET dni_receptor = @dni, firma_url = @firma WHERE id_paquete = @id", conexion, transaccion);
            comando.Parameters.AddWithValue("@dni", ValidadorDni.Normalizar(peticion.Dni!));
            comando.Parameters.AddWithValue("@firma", peticion.Firma);
            comando.Parameters.AddWithValue("@id", idPaquete);
            await comando.ExecuteNonQueryAsync(cancellationToken);
        }
        else if (idPunto is not int punto || !string.Equals(peticion.CodigoPunto?.Trim(),
            PuntoRecogidaRepositoryMySql.CodigoQr(punto), StringComparison.OrdinalIgnoreCase))
        {
            return (null, "Ese QR no es el del punto de recogida.");
        }

        // La base no deja saltarse pasos: si faltaba escanearlo al cargar, se registra ahora
        string[] pasos = [.. estado switch
        {
            "en_preparacion" => ["enviado", "en_reparto"],
            "enviado" => ["en_reparto"],
            _ => Array.Empty<string>()
        }, esCliente ? "entregado" : "en_punto_recogida"];
        foreach (var paso in pasos)
            await RegistrarEventoAsync(conexion, transaccion, idPaquete, paso, idRepartidor, "escaneo_qr", posicion, cancellationToken);

        await transaccion.CommitAsync(cancellationToken);
        return (entrega, null);
    }

    public async Task GuardarPosicionAsync(int idRepartidor, double latitud, double longitud, bool simulada,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO posicion_vehiculo (id_vehiculo, id_ruta, latitud, longitud, simulada)
            SELECT id_vehiculo, id_ruta, @latitud, @longitud, @simulada
            FROM ruta
            WHERE id_repartidor = @repartidor AND estado = 'en_curso'
            ORDER BY fecha DESC, hora_inicio, id_ruta
            LIMIT 1
            """;
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexion);
        comando.Parameters.AddWithValue("@repartidor", idRepartidor);
        comando.Parameters.AddWithValue("@latitud", Math.Round((decimal)latitud, 6));
        comando.Parameters.AddWithValue("@longitud", Math.Round((decimal)longitud, 6));
        comando.Parameters.AddWithValue("@simulada", simulada);
        await comando.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<int, PosicionRuta>> PosicionesAsync(CancellationToken cancellationToken)
    {
        // Las dos últimas de cada ruta: con la anterior se calcula hacia dónde va la furgoneta.
        // La antigüedad la calcula la base, así no importa en qué zona horaria esté la API.
        var sql = $"""
            SELECT id_ruta, latitud, longitud, antiguedad
            FROM (
                SELECT id_ruta, latitud, longitud, TIMESTAMPDIFF(SECOND, fecha_hora, NOW()) AS antiguedad,
                       ROW_NUMBER() OVER (PARTITION BY id_ruta ORDER BY fecha_hora DESC, id_posicion DESC) AS n
                FROM posicion_vehiculo
                WHERE id_ruta IS NOT NULL AND fecha_hora > NOW() - INTERVAL {MinutosPosicion} MINUTE
            ) ultimas
            WHERE n <= 2
            ORDER BY id_ruta, n
            """;
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var comando = new MySqlCommand(sql, conexion);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);

        var posiciones = new Dictionary<int, PosicionRuta>();
        while (await lector.ReadAsync(cancellationToken))
        {
            var idRuta = lector.GetInt32(0);
            var latitud = (double)lector.GetDecimal(1);
            var longitud = (double)lector.GetDecimal(2);
            if (posiciones.TryGetValue(idRuta, out var ultima))
                posiciones[idRuta] = ultima with { Rumbo = Rumbo(latitud, longitud, ultima.Latitud, ultima.Longitud) };
            else
                posiciones.Add(idRuta, new(latitud, longitud, null,
                    DateTimeOffset.UtcNow.AddSeconds(-Convert.ToInt64(lector.GetValue(3)))));
        }
        return posiciones;
    }

    // Grados desde el norte al ir de un punto al siguiente (null si no se ha movido)
    private static double? Rumbo(double latitud, double longitud, double latitudFin, double longitudFin)
    {
        var norte = latitudFin - latitud;
        var este = (longitudFin - longitud) * Math.Cos(latitud * Math.PI / 180);
        return norte == 0 && este == 0 ? null : (Math.Atan2(este, norte) * 180 / Math.PI + 360) % 360;
    }

    private static async Task RegistrarEventoAsync(MySqlConnection conexion, MySqlTransaction transaccion,
        int idPaquete, string estado, int idUsuario, string origen, CoordenadaDto? posicion, CancellationToken cancellationToken)
    {
        await using var comando = new MySqlCommand("""
            INSERT INTO evento_seguimiento (id_paquete, estado, latitud, longitud, id_usuario, origen)
            VALUES (@paquete, @estado, @latitud, @longitud, @usuario, @origen)
            """, conexion, transaccion);
        comando.Parameters.AddWithValue("@paquete", idPaquete);
        comando.Parameters.AddWithValue("@estado", estado);
        comando.Parameters.AddWithValue("@latitud", posicion is null ? null : Math.Round((decimal)posicion.Latitud, 6));
        comando.Parameters.AddWithValue("@longitud", posicion is null ? null : Math.Round((decimal)posicion.Longitud, 6));
        comando.Parameters.AddWithValue("@usuario", idUsuario);
        comando.Parameters.AddWithValue("@origen", origen);
        await comando.ExecuteNonQueryAsync(cancellationToken);
    }
}
