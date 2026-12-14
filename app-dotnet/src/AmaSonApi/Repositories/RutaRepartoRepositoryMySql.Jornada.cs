using System.Globalization;
using AmaSon.Shared;
using AmaSon.Shared.Dtos;
using AmaSonApi.Services;
using MySqlConnector;

namespace AmaSonApi.Repositories;

internal sealed partial class RutaRepartoRepositoryMySql
{
    private static async Task<int?> BuscarIdAsync(MySqlConnection conexion, MySqlTransaction? transaccion,
        int idRepartidor, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT id_ruta FROM ruta
            WHERE id_repartidor = @repartidor
              AND (estado = 'en_curso'
                   OR (estado = 'planificada' AND fecha >= CURRENT_DATE)
                   OR (estado = 'finalizada' AND fecha = CURRENT_DATE))
            ORDER BY CASE WHEN estado = 'en_curso' THEN 0
                          WHEN estado = 'planificada' AND fecha = CURRENT_DATE THEN 1
                          WHEN estado = 'finalizada' THEN 2 ELSE 3 END,
                     CASE WHEN estado IN ('en_curso', 'finalizada') THEN fecha END DESC,
                     CASE WHEN estado = 'finalizada' THEN hora_fin END DESC, fecha, hora_inicio, id_ruta
            LIMIT 1
            """;
        await using var comando = new MySqlCommand(transaccion is null ? sql : sql + " FOR UPDATE", conexion, transaccion);
        comando.Parameters.AddWithValue("@repartidor", idRepartidor);
        return await comando.ExecuteScalarAsync(cancellationToken) is int id ? id : null;
    }

    private static async Task<RutaRepartoDto?> LeerRutaAsync(MySqlConnection conexion,
        MySqlTransaction? transaccion, int idRuta, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT r.fecha, r.estado, v.matricula,
                   p.id_paquete, p.id_pedido, p.codigo_qr, COALESCE(pc.direccion, p.direccion_destino),
                   COALESCE(pc.codigo_postal, p.cp_destino), p.id_punto_recogida, pc.nombre_comercial,
                   p.estado, i.estado, e.ubicacion, p.fecha_entrega
            FROM ruta r
            JOIN vehiculo v ON v.id_vehiculo = r.id_vehiculo
            LEFT JOIN paquete p ON p.id_ruta = r.id_ruta
            LEFT JOIN punto_colaborador pc ON pc.id_usuario = p.id_punto_recogida
            LEFT JOIN evento_seguimiento i ON i.id_evento = (
                SELECT MAX(ultimo.id_evento) FROM evento_seguimiento ultimo
                WHERE ultimo.id_paquete = p.id_paquete AND ultimo.estado LIKE CONCAT('jr:', r.id_ruta, ':%')
            )
            LEFT JOIN evento_seguimiento e ON e.id_evento = (
                SELECT MAX(ultimo.id_evento) FROM evento_seguimiento ultimo
                WHERE ultimo.id_paquete = p.id_paquete AND ultimo.estado = 'entregado'
            )
            WHERE r.id_ruta = @ruta
            ORDER BY p.id_paquete
            """;
        await using var comando = new MySqlCommand(sql, conexion, transaccion);
        comando.Parameters.AddWithValue("@ruta", idRuta);
        await using var lector = await comando.ExecuteReaderAsync(cancellationToken);
        if (!await lector.ReadAsync(cancellationToken))
            return null;

        var fecha = DateOnly.FromDateTime(lector.GetDateTime(0));
        var estado = lector.GetString(1);
        var matricula = lector.GetString(2);
        var pendientes = new List<EntregaDto>();
        var reintentos = new List<EntregaDto>();
        var entregados = new List<EntregaDto>();
        var marcas = new List<EntregaHechaDto>();
        var incidencias = new List<IncidenciaRutaDto>();
        do
        {
            if (lector.IsDBNull(3))
                continue;

            var paquete = new EntregaDto(lector.GetInt32(3), lector.IsDBNull(4) ? null : lector.GetInt32(4),
                lector.GetString(5), lector.GetString(6), lector.GetString(7),
                lector.IsDBNull(8) ? TipoEntrega.Cliente : TipoEntrega.PuntoRecogida)
            {
                NombrePunto = lector.IsDBNull(9) ? null : lector.GetString(9)
            };
            var estadoPaquete = lector.GetString(10);
            if (estadoPaquete == "entregado")
            {
                entregados.Add(paquete);
                if (!lector.IsDBNull(12) && !lector.IsDBNull(13)
                    && LeerPosicion(lector.GetString(12)) is { } posicion)
                    marcas.Add(CrearEntrega(paquete, posicion,
                        DateTime.SpecifyKind(lector.GetDateTime(13), DateTimeKind.Utc)));
                continue;
            }

            var incidencia = lector.IsDBNull(11) ? null : LeerIncidencia(paquete, lector.GetString(11));
            if (estadoPaquete == "devuelto")
            {
                incidencias.Add(new(paquete, incidencia?.Motivo ?? MotivoIncidencia.Otro, EstadoIncidencia.Devuelto));
                continue;
            }

            if (incidencia is not null)
                incidencias.Add(incidencia);
            if (incidencia is null)
                pendientes.Add(paquete);
            else if (incidencia.Estado == EstadoIncidencia.Reintento)
                reintentos.Add(paquete);
        } while (await lector.ReadAsync(cancellationToken));

        pendientes.AddRange(reintentos);
        return new(idRuta, fecha, estado, matricula, pendientes)
        {
            PermiteConfirmar = estado == "en_curso",
            PaquetesEntregados = entregados,
            EntregasHechas = marcas,
            Incidencias = incidencias
        };
    }

    public async Task<string?> ActualizarJornadaAsync(int idRepartidor, int idRuta, ActualizarJornadaRequest peticion,
        CancellationToken cancellationToken)
    {
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var transaccion = await conexion.BeginTransactionAsync(cancellationToken);
        if (await BuscarIdAsync(conexion, transaccion, idRepartidor, cancellationToken) != idRuta
            || await LeerRutaAsync(conexion, transaccion, idRuta, cancellationToken) is not { } ruta)
            return "Esa ruta ya no es tu ruta actual. Actualiza el inicio.";

        if (Jornada.Validar(ruta, peticion) is { } error)
            return error;

        if (peticion.Accion is AccionJornada.Empezar or AccionJornada.Cerrar)
        {
            var sql = peticion.Accion == AccionJornada.Empezar
                ? "UPDATE ruta SET estado = 'en_curso', hora_inicio = CURRENT_TIME WHERE id_ruta = @ruta AND estado = 'planificada'"
                : "UPDATE ruta SET estado = 'finalizada', hora_fin = CURRENT_TIME WHERE id_ruta = @ruta AND estado = 'en_curso'";
            await using var comando = new MySqlCommand(sql, conexion, transaccion);
            comando.Parameters.AddWithValue("@ruta", idRuta);
            await comando.ExecuteNonQueryAsync(cancellationToken);
        }
        else
        {
            var idPaquete = peticion.IdPaquete!.Value;
            var previa = ruta.Incidencias.FirstOrDefault(i => i.Paquete.IdPaquete == idPaquete);
            var nuevoEstado = Jornada.EstadoDe(peticion.Accion);
            var motivo = peticion.Accion == AccionJornada.ConfirmarEnBase ? previa!.Motivo : peticion.Motivo!.Value;
            if (previa?.Estado != nuevoEstado || previa.Motivo != motivo)
            {
                if (nuevoEstado == EstadoIncidencia.Devuelto)
                {
                    await using var comando = new MySqlCommand(
                        "UPDATE paquete SET estado = 'devuelto' WHERE id_paquete = @paquete AND id_ruta = @ruta AND estado IN ('registrado', 'en_reparto')",
                        conexion, transaccion);
                    comando.Parameters.AddWithValue("@paquete", idPaquete);
                    comando.Parameters.AddWithValue("@ruta", idRuta);
                    if (await comando.ExecuteNonQueryAsync(cancellationToken) != 1)
                        return "El paquete ya no está disponible para devolver.";
                }
                // El evento incluye la ruta para conservar el historial al reasignar un paquete.
                await RegistrarEventoAsync(conexion, transaccion, idPaquete, idRepartidor,
                    $"jr:{idRuta}:{(int)nuevoEstado}:{(int)motivo}", null, cancellationToken);
            }
        }

        await transaccion.CommitAsync(cancellationToken);
        return null;
    }

    public async Task<(EntregaHechaDto? Entrega, string? Error)> ConfirmarEntregaAsync(
        int idRepartidor, ConfirmarEntregaRequest peticion, CoordenadaDto posicion, CancellationToken cancellationToken)
    {
        await using var conexion = await mysql.OpenConnectionAsync(cancellationToken);
        await using var transaccion = await conexion.BeginTransactionAsync(cancellationToken);
        if (await BuscarIdAsync(conexion, transaccion, idRepartidor, cancellationToken) is not int idRuta
            || await LeerRutaAsync(conexion, transaccion, idRuta, cancellationToken) is not { } ruta)
            return (null, "No tienes una ruta asignada.");

        var codigo = peticion.CodigoPedido.Trim();
        var confirmada = ruta.EntregasHechas.FirstOrDefault(p => p.CodigoPedido.Equals(codigo, StringComparison.OrdinalIgnoreCase));
        if (confirmada is not null)
            return (confirmada, null);
        if (!ruta.PermiteConfirmar)
            return (null, "La ruta debe estar en curso.");
        var paquete = ruta.Entregas.FirstOrDefault(p => p.Codigo.Equals(codigo, StringComparison.OrdinalIgnoreCase));
        if (paquete is null)
            return (null, "El paquete no está pendiente en tu ruta.");

        string? dni = null;
        if (paquete.Tipo == TipoEntrega.Cliente)
        {
            if (ValidadorDni.Error(peticion.Dni) is { } error)
                return (null, error);
            dni = ValidadorDni.Normalizar(peticion.Dni!);
        }
        else
        {
            await using var punto = new MySqlCommand(
                "SELECT id_punto_recogida FROM paquete WHERE id_paquete = @paquete AND id_ruta = @ruta FOR UPDATE",
                conexion, transaccion);
            punto.Parameters.AddWithValue("@paquete", paquete.IdPaquete);
            punto.Parameters.AddWithValue("@ruta", idRuta);
            if (await punto.ExecuteScalarAsync(cancellationToken) is not int idPunto
                || !string.Equals(peticion.CodigoPunto?.Trim(), PuntoRecogidaRepositoryMySql.CodigoQr(idPunto),
                    StringComparison.OrdinalIgnoreCase))
                return (null, "Ese QR no es el del punto de recogida.");
        }

        var hora = DateTime.UtcNow;
        await using var comando = new MySqlCommand("""
            UPDATE paquete SET estado = 'entregado', fecha_entrega = @hora, dni_receptor = @dni
            WHERE id_paquete = @paquete AND id_ruta = @ruta AND estado IN ('registrado', 'en_reparto')
            """, conexion, transaccion);
        comando.Parameters.AddWithValue("@hora", hora);
        comando.Parameters.AddWithValue("@dni", dni);
        comando.Parameters.AddWithValue("@paquete", paquete.IdPaquete);
        comando.Parameters.AddWithValue("@ruta", idRuta);
        if (await comando.ExecuteNonQueryAsync(cancellationToken) != 1)
            return (null, "El paquete ya no está pendiente en tu ruta.");

        await RegistrarEventoAsync(conexion, transaccion, paquete.IdPaquete, idRepartidor, "entregado",
            FormattableString.Invariant($"GPS:{posicion.Latitud:R},{posicion.Longitud:R}"), cancellationToken);
        await transaccion.CommitAsync(cancellationToken);
        return (CrearEntrega(paquete, posicion, hora), null);
    }

    private static async Task RegistrarEventoAsync(MySqlConnection conexion, MySqlTransaction transaccion,
        int idPaquete, int idRepartidor, string estado, string? ubicacion, CancellationToken cancellationToken)
    {
        await using var comando = new MySqlCommand("""
            INSERT INTO evento_seguimiento (id_paquete, id_usuario, estado, ubicacion)
            VALUES (@paquete, @repartidor, @estado, @ubicacion)
            """, conexion, transaccion);
        comando.Parameters.AddWithValue("@paquete", idPaquete);
        comando.Parameters.AddWithValue("@repartidor", idRepartidor);
        comando.Parameters.AddWithValue("@estado", estado);
        comando.Parameters.AddWithValue("@ubicacion", ubicacion);
        await comando.ExecuteNonQueryAsync(cancellationToken);
    }

    private static IncidenciaRutaDto? LeerIncidencia(EntregaDto paquete, string evento)
    {
        var datos = evento.Split(':');
        return datos.Length == 4 && Enum.TryParse<EstadoIncidencia>(datos[2], out var estado) && Enum.IsDefined(estado)
            && Enum.TryParse<MotivoIncidencia>(datos[3], out var motivo) && Enum.IsDefined(motivo)
            ? new(paquete, motivo, estado) : null;
    }

    private static CoordenadaDto? LeerPosicion(string ubicacion)
    {
        if (!ubicacion.StartsWith("GPS:", StringComparison.Ordinal))
            return null;
        var datos = ubicacion[4..].Split(',');
        return datos.Length == 2 && double.TryParse(datos[0], CultureInfo.InvariantCulture, out var lat)
            && double.TryParse(datos[1], CultureInfo.InvariantCulture, out var lon)
            && OpenRouteServiceCliente.CoordenadasValidas(lat, lon) ? new(lat, lon) : null;
    }

    private static EntregaHechaDto CrearEntrega(EntregaDto paquete, CoordenadaDto posicion, DateTime hora) => new()
    {
        CodigoPedido = paquete.Codigo, Destino = paquete.Direccion, Tipo = paquete.Tipo,
        Lat = posicion.Latitud, Lon = posicion.Longitud, Hora = hora
    };
}
