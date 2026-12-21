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
        bool esFutura;
        await using (var comando = new MySqlCommand("""
            SELECT r.estado, r.fecha > CURRENT_DATE, v.matricula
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
            esFutura = Convert.ToBoolean(lector.GetValue(1));
            matricula = lector.GetString(2);
        }

        if (estado == "en_curso")
            return null; // Ya había salido (por ejemplo, se repitió la petición)
        if (estado != "planificada")
            return "Esta ruta ya está terminada.";
        if (esFutura)
            return "Esta ruta es de otro día: todavía no se puede empezar.";

        // Si la furgoneta sigue "en ruta" por una ruta suya ya hecha, ha vuelto al almacén a por esta.
        await CerrarHechasAsync(conexion, transaccion, idRepartidor, cancellationToken);
        await using (var comando = new MySqlCommand("""
            SELECT v.estado FROM ruta r JOIN vehiculo v ON v.id_vehiculo = r.id_vehiculo WHERE r.id_ruta = @ruta
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@ruta", idRuta);
            estadoVehiculo = (string)(await comando.ExecuteScalarAsync(cancellationToken))!;
        }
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

    public async Task<int> AsignarDevolucionesAsync(int idRepartidor, CancellationToken cancellationToken)
    {
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var transaccion = await conexion.BeginTransactionAsync(cancellationToken);
        var asignadas = await AsignarDevolucionesAsync(conexion, transaccion, idRepartidor, cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
        return asignadas;
    }

    private static async Task<int> AsignarDevolucionesAsync(MySqlConnection conexion, MySqlTransaction transaccion,
        int idRepartidor, CancellationToken cancellationToken)
    {
        int idRuta;
        decimal libreKg;
        // La capacidad del vehículo es un límite estricto: cuenta lo que aún lleva o va a recoger en la ruta
        await using (var comando = new MySqlCommand("""
            SELECT r.id_ruta,
                   v.capacidad_kg
                   - COALESCE((SELECT SUM(p.peso_kg) FROM paquete p
                               WHERE p.id_ruta = r.id_ruta AND p.estado IN ('en_preparacion', 'enviado', 'en_reparto')), 0)
                   - COALESCE((SELECT SUM(pd.peso_kg) FROM devolucion d JOIN paquete pd ON pd.id_paquete = d.id_paquete
                               WHERE d.id_ruta = r.id_ruta AND d.estado IN ('pendiente', 'recogida')), 0)
            FROM ruta r
            JOIN vehiculo v ON v.id_vehiculo = r.id_vehiculo
            WHERE r.id_repartidor = @repartidor AND r.estado = 'en_curso'
            ORDER BY r.fecha DESC, r.id_ruta DESC
            LIMIT 1
            FOR UPDATE
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@repartidor", idRepartidor);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            if (!await lector.ReadAsync(cancellationToken))
                return 0;
            idRuta = lector.GetInt32(0);
            libreKg = lector.GetDecimal(1);
        }

        var libres = new List<(int Id, decimal PesoKg)>();
        await using (var comando = new MySqlCommand("""
            SELECT d.id_devolucion, p.peso_kg
            FROM devolucion d
            JOIN paquete p ON p.id_paquete = d.id_paquete
            LEFT JOIN ruta rd ON rd.id_ruta = d.id_ruta
            LEFT JOIN ruta rp ON rp.id_ruta = p.id_ruta
            WHERE d.estado = 'pendiente'
              AND (d.id_ruta IS NULL OR rd.estado = 'finalizada')
              AND (rp.id_repartidor IS NULL OR rp.id_repartidor = @repartidor
                   OR NOT EXISTS (SELECT 1 FROM ruta o WHERE o.id_repartidor = rp.id_repartidor AND o.estado = 'en_curso'))
            ORDER BY d.id_devolucion
            FOR UPDATE
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@repartidor", idRepartidor);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            while (await lector.ReadAsync(cancellationToken))
                libres.Add((lector.GetInt32(0), lector.GetDecimal(1)));
        }

        // Sin orden: van al final de la ruta, después de las entregas. Lo que no cabe se queda para otra ruta.
        var asignadas = 0;
        foreach (var (idDevolucion, pesoKg) in libres)
        {
            if (pesoKg > libreKg)
                continue;
            libreKg -= pesoKg;
            asignadas++;
            await using var comando = new MySqlCommand(
                "UPDATE devolucion SET id_ruta = @ruta, orden_ruta = NULL WHERE id_devolucion = @id AND estado = 'pendiente'",
                conexion, transaccion);
            comando.Parameters.AddWithValue("@ruta", idRuta);
            comando.Parameters.AddWithValue("@id", idDevolucion);
            await comando.ExecuteNonQueryAsync(cancellationToken);
        }
        return asignadas;
    }

    // Cierra las rutas del repartidor en las que ya no queda nada, como "Terminar" en la web: la furgoneta queda
    // libre, con sus kilómetros, y las devoluciones recogidas llegan al almacén.
    private static async Task CerrarHechasAsync(MySqlConnection conexion, MySqlTransaction transaccion,
        int idRepartidor, CancellationToken cancellationToken)
    {
        var hechas = new List<int>();
        await using (var comando = new MySqlCommand($"""
            SELECT r.id_ruta FROM ruta r
            WHERE r.id_repartidor = @repartidor AND r.estado = 'en_curso' AND NOT {RutaActual.ConPendientes}
            FOR UPDATE
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@repartidor", idRepartidor);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            while (await lector.ReadAsync(cancellationToken))
                hechas.Add(lector.GetInt32(0));
        }

        foreach (var ruta in hechas)
            await CerrarRutaAsync(conexion, transaccion, idRepartidor, ruta, cancellationToken);
    }

    public async Task<string?> FinalizarRutaAsync(int idRepartidor, int idRuta, bool enDestino, CancellationToken cancellationToken)
    {
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var transaccion = await conexion.BeginTransactionAsync(cancellationToken);
        await using (var comando = new MySqlCommand($"""
            SELECT r.estado, {RutaActual.ConPendientes} FROM ruta r
            WHERE r.id_ruta = @ruta AND r.id_repartidor = @repartidor
            FOR UPDATE
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@ruta", idRuta);
            comando.Parameters.AddWithValue("@repartidor", idRepartidor);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            if (!await lector.ReadAsync(cancellationToken))
                return "Esa ruta no está asignada a tu cuenta.";
            var estado = lector.GetString(0);
            if (estado == "finalizada") return null;
            if (estado != "en_curso") return "La ruta aún no está en curso.";
            if (lector.GetBoolean(1)) return "Todavía quedan entregas o recogidas pendientes.";
            if (!enDestino) return "Acércate al destino de vuelta para finalizar la ruta.";
        }

        await CerrarRutaAsync(conexion, transaccion, idRepartidor, idRuta, cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
        return null;
    }

    private static async Task CerrarRutaAsync(MySqlConnection conexion, MySqlTransaction transaccion,
        int idRepartidor, int ruta, CancellationToken cancellationToken)
    {
        var devueltos = new List<int>();
        await using (var comando = new MySqlCommand("""
            SELECT p.id_paquete FROM devolucion d JOIN paquete p ON p.id_paquete = d.id_paquete
            WHERE d.id_ruta = @ruta AND d.estado = 'recogida' AND p.estado IN ('entregado', 'en_punto_recogida')
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@ruta", ruta);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            while (await lector.ReadAsync(cancellationToken))
                devueltos.Add(lector.GetInt32(0));
        }
        await using (var comando = new MySqlCommand("""
            UPDATE ruta SET estado = 'finalizada', hora_fin = CURRENT_TIME WHERE id_ruta = @ruta;

            UPDATE vehiculo v JOIN ruta r ON r.id_vehiculo = v.id_vehiculo
            SET v.kilometros = v.kilometros + ROUND(COALESCE(r.distancia_km, 0)),
                v.estado = IF(v.estado = 'en_ruta', 'disponible', v.estado)
            WHERE r.id_ruta = @ruta;

            UPDATE devolucion SET estado = 'recibida' WHERE id_ruta = @ruta AND estado = 'recogida';
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@ruta", ruta);
            await comando.ExecuteNonQueryAsync(cancellationToken);
        }
        foreach (var paquete in devueltos)
            await RegistrarEventoAsync(conexion, transaccion, paquete, "devuelto", idRepartidor, "sistema", null, cancellationToken);
    }

    public async Task<(EscaneoDto? Escaneo, string? Error)> EscanearAsync(
        int idRepartidor, string codigo, CancellationToken cancellationToken)
    {
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var transaccion = await conexion.BeginTransactionAsync(cancellationToken);

        int idPaquete;
        string numero, estado, estadoRuta;
        bool enMiRuta;
        await using (var comando = new MySqlCommand("""
            SELECT p.id_paquete, p.numero_seguimiento, p.estado, COALESCE(r.estado, ''),
                   COALESCE(r.id_repartidor = @repartidor AND r.fecha <= CURRENT_DATE, FALSE)
            FROM paquete p
            LEFT JOIN ruta r ON r.id_ruta = p.id_ruta
            WHERE p.codigo_qr = @codigo OR p.numero_seguimiento = @codigo
            LIMIT 1
            FOR UPDATE
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@codigo", codigo.Trim());
            comando.Parameters.AddWithValue("@repartidor", idRepartidor);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            if (!await lector.ReadAsync(cancellationToken))
                return (null, "Ese código no es de ningún paquete.");

            idPaquete = lector.GetInt32(0);
            numero = lector.GetString(1);
            estado = lector.GetString(2);
            estadoRuta = lector.GetString(3);
            enMiRuta = Convert.ToBoolean(lector.GetValue(4));
        }

        // El QR de un paquete ya entregado es el de su devolución: escanearlo es recogerla
        if (estado == "entregado")
            return await RecogerDevolucionAsync(conexion, transaccion, idRepartidor, idPaquete, numero, cancellationToken);

        if (!enMiRuta)
            return (null, $"El paquete {numero} no está en tu ruta de hoy.");
        if (estado == "cancelado")
            return (null, $"El paquete {numero} está cancelado. No lo entregues: devuélvelo al almacén.");
        if (estadoRuta == "finalizada")
            return (null, $"La ruta del paquete {numero} ya está terminada.");

        var enMarcha = estadoRuta == "en_curso";
        string[] pasos;
        switch (estado)
        {
            case "en_preparacion":
                pasos = enMarcha ? ["enviado", "en_reparto"] : ["enviado"];
                break;
            case "enviado" when enMarcha:
                pasos = ["en_reparto"];
                break;
            case "enviado":
                return (null, $"El paquete {numero} ya está cargado. Pasará a reparto al empezar la ruta.");
            case "en_reparto":
                return (new(idPaquete, numero, AccionEscaneo.Entregar), null);
            default:
                return (null, $"El paquete {numero} ya no se puede mover desde la ruta.");
        }
        foreach (var paso in pasos)
            await RegistrarEventoAsync(conexion, transaccion, idPaquete, paso, idRepartidor, "escaneo_qr", null, cancellationToken);

        await transaccion.CommitAsync(cancellationToken);
        return (new(idPaquete, numero, enMarcha ? AccionEscaneo.EnReparto : AccionEscaneo.Cargado), null);
    }

    // Llega al almacén al cerrar la ruta (ver CerrarHechasAsync)
    private static async Task<(EscaneoDto? Escaneo, string? Error)> RecogerDevolucionAsync(MySqlConnection conexion,
        MySqlTransaction transaccion, int idRepartidor, int idPaquete, string numero, CancellationToken cancellationToken)
    {
        int idDevolucion;
        await using (var comando = new MySqlCommand("""
            SELECT d.id_devolucion, d.estado, r.estado
            FROM devolucion d
            JOIN ruta r ON r.id_ruta = d.id_ruta
            WHERE d.id_paquete = @paquete AND r.id_repartidor = @repartidor AND r.fecha <= CURRENT_DATE
              AND d.estado IN ('pendiente', 'recogida')
            ORDER BY d.estado = 'pendiente' DESC, d.id_devolucion DESC
            LIMIT 1
            FOR UPDATE
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@paquete", idPaquete);
            comando.Parameters.AddWithValue("@repartidor", idRepartidor);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            if (!await lector.ReadAsync(cancellationToken))
                return (null, $"El paquete {numero} ya está entregado y no tiene una devolución en tu ruta.");
            if (lector.GetString(1) == "recogida")
                return (null, $"La devolución del paquete {numero} ya está recogida.");
            if (lector.GetString(2) != "en_curso")
                return (null, "Empieza la ruta antes de recoger devoluciones.");
            idDevolucion = lector.GetInt32(0);
        }

        await using (var comando = new MySqlCommand(
            "UPDATE devolucion SET estado = 'recogida' WHERE id_devolucion = @id", conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@id", idDevolucion);
            await comando.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaccion.CommitAsync(cancellationToken);
        return (new(idPaquete, numero, AccionEscaneo.Recogida), null);
    }

    public async Task<(EntregaHechaDto? Entrega, string? Error, bool Nueva)> ConfirmarEntregaAsync(
        int idRepartidor, int idRuta, ConfirmarEntregaRequest peticion, CoordenadaDto posicion,
        CancellationToken cancellationToken)
    {
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var transaccion = await conexion.BeginTransactionAsync(cancellationToken);

        int idPaquete;
        int? idPunto;
        bool cargaPendiente;
        string estado, estadoRuta;
        EntregaHechaDto entrega;
        await using (var comando = new MySqlCommand("""
            SELECT p.id_paquete, p.codigo_qr, p.estado, p.tipo_entrega, p.id_punto, r.estado,
                   COALESCE(pc.direccion, p.direccion_destino),
                   EXISTS (SELECT 1 FROM paquete carga
                           WHERE carga.id_ruta = r.id_ruta AND carga.estado = 'en_preparacion'
                             AND (r.id_almacen IS NOT NULL OR EXISTS (SELECT 1 FROM almacen a WHERE a.activo)
                                  OR carga.orden_recogida IS NOT NULL
                                  OR (carga.direccion_origen IS NOT NULL AND (carga.contenido IS NULL OR carga.fecha_recogida IS NOT NULL))))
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
                return (null, "El paquete no está en tu ruta.", false);
            cargaPendiente = lector.GetBoolean(7);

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
            return (entrega, null, false); // Ya estaba confirmado (la respuesta anterior no llegó al móvil)
        if (estado == "cancelado")
            return (null, "Este paquete está cancelado. No lo entregues: devuélvelo al almacén.", false);
        if (estado is not ("en_preparacion" or "enviado" or "en_reparto"))
            return (null, "El paquete no está pendiente en tu ruta.", false);
        if (estadoRuta != "en_curso")
            return (null, "Comienza la ruta en Inicio antes de entregar.", false);
        if (cargaPendiente)
            return (null, "Escanea primero los paquetes pendientes de cargar en los almacenes de la ruta.", false);

        var esCliente = entrega.Tipo == TipoEntrega.Cliente;
        if (esCliente)
        {
            // La app ya lo comprueba, pero la API no se fía: vuelve a validar el DNI y la firma
            if (ValidadorDni.Error(peticion.Dni) is { } errorDni)
                return (null, errorDni, false);
            if (!FirmaCompacta.EsValida(peticion.Firma))
                return (null, "Falta la firma de quien recoge el paquete.", false);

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
            return (null, "Ese QR no es el del punto de recogida.", false);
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
        return (entrega, null, true);
    }

    public async Task<(string? Error, bool Nueva)> DesviarAPuntoAsync(
        int idRepartidor, int idRuta, ClienteAusenteRequest peticion, CancellationToken cancellationToken)
    {
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var transaccion = await conexion.BeginTransactionAsync(cancellationToken);

        int idPaquete;
        await using (var comando = new MySqlCommand("""
            SELECT p.id_paquete, p.estado, p.tipo_entrega, p.id_punto, r.estado
            FROM paquete p
            JOIN ruta r ON r.id_ruta = p.id_ruta
            WHERE p.codigo_qr = @codigo AND p.id_ruta = @ruta AND r.id_repartidor = @repartidor
            FOR UPDATE
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@codigo", peticion.CodigoPedido.Trim());
            comando.Parameters.AddWithValue("@ruta", idRuta);
            comando.Parameters.AddWithValue("@repartidor", idRepartidor);
            await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
            if (!await lector.ReadAsync(cancellationToken))
                return ("El paquete no está en tu ruta.", false);

            idPaquete = lector.GetInt32(0);
            if (lector.GetString(1) is not ("en_preparacion" or "enviado" or "en_reparto"))
                return ("El paquete ya no está pendiente de entregar.", false);
            if (lector.GetString(2) == "punto_recogida")
                return !lector.IsDBNull(3) && lector.GetInt32(3) == peticion.IdPunto
                    ? (null, false) // Ya se había cambiado (la respuesta anterior no llegó al móvil)
                    : ("Este paquete ya va a un punto de recogida.", false);
            if (lector.GetString(4) != "en_curso")
                return ("Comienza la ruta en Inicio antes de entregar.", false);
        }

        string punto;
        await using (var comando = new MySqlCommand("""
            SELECT CONCAT(nombre_comercial, ' (', direccion, ')')
            FROM punto_colaborador
            WHERE id_usuario = @punto AND estado = 'aprobada' AND activo = TRUE
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@punto", peticion.IdPunto);
            if (await comando.ExecuteScalarAsync(cancellationToken) is not string encontrado)
                return ("Ese punto de recogida ya no está disponible. Vuelve a intentarlo.", false);
            punto = encontrado;
        }

        // direccion_destino no se toca: sigue siendo la del cliente. Con tipo_entrega = 'punto_recogida' manda la del punto.
        await using (var comando = new MySqlCommand("""
            UPDATE paquete SET tipo_entrega = 'punto_recogida', id_punto = @punto WHERE id_paquete = @paquete;

            INSERT INTO incidencia_paquete (id_paquete, tipo, descripcion, latitud, longitud, id_usuario)
            VALUES (@paquete, 'ausente', LEFT(CONCAT('Se lleva al punto de recogida ', @nombre), 255), @latitud, @longitud, @repartidor);

            INSERT INTO alerta (id_usuario, tipo, mensaje, id_paquete)
            SELECT c.id_usuario, 'cambio_estado_paquete',
                   LEFT(CONCAT('No había nadie para recibir tu paquete ', p.numero_seguimiento,
                               '. Lo llevamos al punto de recogida ', @nombre), 255), p.id_paquete
            FROM paquete p
            LEFT JOIN pedido pe ON pe.id_pedido = p.id_pedido
            JOIN cliente c ON c.id_cliente = COALESCE(pe.id_cliente, p.id_cliente)
            WHERE p.id_paquete = @paquete AND c.id_usuario IS NOT NULL;
            """, conexion, transaccion))
        {
            comando.Parameters.AddWithValue("@paquete", idPaquete);
            comando.Parameters.AddWithValue("@punto", peticion.IdPunto);
            comando.Parameters.AddWithValue("@nombre", punto);
            comando.Parameters.AddWithValue("@latitud", Math.Round((decimal)peticion.Lat, 6));
            comando.Parameters.AddWithValue("@longitud", Math.Round((decimal)peticion.Lon, 6));
            comando.Parameters.AddWithValue("@repartidor", idRepartidor);
            await comando.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaccion.CommitAsync(cancellationToken);
        return (null, true);
    }

    public async Task GuardarPosicionAsync(int idRepartidor, double latitud, double longitud, bool simulada,
        CancellationToken cancellationToken)
    {
        const string sql = $"""
            INSERT INTO posicion_vehiculo (id_vehiculo, id_ruta, latitud, longitud, simulada)
            SELECT r.id_vehiculo, r.id_ruta, @latitud, @longitud, @simulada
            FROM ruta r
            WHERE r.id_repartidor = @repartidor AND r.estado = 'en_curso'
            ORDER BY {RutaActual.Orden}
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
            SELECT id_ruta, latitud, longitud, antiguedad, simulada
            FROM (
                SELECT id_ruta, latitud, longitud, simulada, TIMESTAMPDIFF(SECOND, fecha_hora, NOW()) AS antiguedad,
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
                    DateTimeOffset.UtcNow.AddSeconds(-Convert.ToInt64(lector.GetValue(3))), lector.GetBoolean(4)));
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
