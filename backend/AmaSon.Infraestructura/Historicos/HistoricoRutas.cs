using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace AmaSon.Infraestructura.Historicos;

/// <summary>No se puede consultar un histórico. El detalle va dentro, para el registro.</summary>
public sealed class HistoricoNoDisponibleException(Exception causa)
    : Exception("El histórico no responde ahora mismo. Lo demás funciona con normalidad; inténtalo de nuevo en unos minutos.", causa);

public sealed record PuntoRuta(double Latitud, double Longitud);

public sealed record ParadaRuta(int Orden, string Tipo, string Numero, string Estado, string? Cp, PuntoRuta? Sitio);

/// <summary>Cómo quedó una ruta al terminar.</summary>
/// <param name="SinHacer">Paradas que volvieron sin hacer. La cuenta la base de datos.</param>
public sealed record RutaTerminada(
    int Id, DateOnly Fecha, string Repartidor, string Matricula, TimeOnly? HoraInicio, TimeOnly? HoraFin, double? DistanciaKm,
    ParadaRuta[] Paradas, PuntoRuta[] Recorrido, int SinHacer = 0);

/// <summary>
/// Guarda las rutas terminadas en PostgreSQL (database/rutas_postgres.sql) como objetos enteros, con sus paradas dentro. En MySQL
/// esa foto se pierde: lo que no se entrega pasa a otra ruta. Es opcional: sin Postgres:Servidor, la aplicación funciona igual.
/// </summary>
public sealed class HistoricoRutas : IAsyncDisposable
{
    private readonly NpgsqlDataSource? origen;
    private readonly ILogger<HistoricoRutas> log;

    public HistoricoRutas(IConfiguration config, ILogger<HistoricoRutas> log)
    {
        this.log = log;
        if (config["Postgres:Servidor"] is not { Length: > 0 } servidor) return;
        var b = new NpgsqlDataSourceBuilder(new NpgsqlConnectionStringBuilder
        {
            Host = servidor, Port = int.TryParse(config["Postgres:Puerto"], out var puerto) ? puerto : 5432,
            Database = config["Postgres:BaseDatos"] ?? "amason", Username = "amason", Password = config["Postgres:Password"], Timeout = 5, CommandTimeout = 10
        }.ConnectionString);
        b.MapComposite<PuntoRuta>("punto_ruta");
        b.MapComposite<ParadaRuta>("parada_ruta");
        origen = b.Build();
    }

    public bool Configurado => origen is not null;

    /// <summary>Nunca falla: la ruta ya está terminada. Si no se ha podido guardar, devuelve false y lo apunta en el registro.</summary>
    public async Task<bool> GuardarAsync(RutaTerminada r, CancellationToken ct = default)
    {
        if (origen is null) return false;
        try
        {
            await using var orden = origen.CreateCommand("""
                INSERT INTO ruta_terminada (id_ruta, fecha, repartidor, matricula, hora_inicio, hora_fin, distancia_km, paradas, recorrido)
                VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9)
                ON CONFLICT (id_ruta) DO UPDATE SET fecha = EXCLUDED.fecha, repartidor = EXCLUDED.repartidor, matricula = EXCLUDED.matricula,
                    hora_inicio = EXCLUDED.hora_inicio, hora_fin = EXCLUDED.hora_fin, distancia_km = EXCLUDED.distancia_km,
                    paradas = EXCLUDED.paradas, recorrido = EXCLUDED.recorrido
                """);
            foreach (var valor in new object?[] { r.Id, r.Fecha, r.Repartidor, r.Matricula, r.HoraInicio, r.HoraFin, r.DistanciaKm, r.Paradas, r.Recorrido })
                orden.Parameters.Add(new NpgsqlParameter { Value = valor ?? DBNull.Value });
            await orden.ExecuteNonQueryAsync(ct);
            return true;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning(e, "No se ha guardado en el histórico la ruta {Ruta}", r.Id);
            return false;
        }
    }

    /// <summary>Las 50 más recientes. Con un número de seguimiento, las rutas en las que estuvo ese paquete.</summary>
    public async Task<List<RutaTerminada>> BuscarAsync(string? numero, CancellationToken ct = default)
    {
        if (origen is null) return [];
        try { return await LeerAsync(origen, numero, ct); }
        catch (Exception e) when (e is NpgsqlException or TimeoutException) { throw new HistoricoNoDisponibleException(e); }
    }

    private static async Task<List<RutaTerminada>> LeerAsync(NpgsqlDataSource origen, string? numero, CancellationToken ct)
    {
        await using var orden = origen.CreateCommand("""
            SELECT id_ruta, fecha, repartidor, matricula, hora_inicio, hora_fin, distancia_km, paradas, recorrido, r.sin_hacer
            FROM ruta_terminada r
            WHERE $1 = '' OR EXISTS (SELECT 1 FROM unnest(r.paradas) p WHERE p.numero = $1)
            ORDER BY fecha DESC, id_ruta DESC LIMIT 50
            """);
        orden.Parameters.Add(new NpgsqlParameter { Value = numero ?? "" });
        await using var l = await orden.ExecuteReaderAsync(ct);
        var rutas = new List<RutaTerminada>();
        while (await l.ReadAsync(ct))
            rutas.Add(new RutaTerminada(l.GetInt32(0), l.GetFieldValue<DateOnly>(1), l.GetString(2), l.GetString(3),
                l.IsDBNull(4) ? null : l.GetFieldValue<TimeOnly>(4), l.IsDBNull(5) ? null : l.GetFieldValue<TimeOnly>(5), l.IsDBNull(6) ? null : l.GetDouble(6),
                l.GetFieldValue<ParadaRuta[]>(7), l.GetFieldValue<PuntoRuta[]>(8), l.GetInt32(9)));
        return rutas;
    }

    public ValueTask DisposeAsync() => origen?.DisposeAsync() ?? ValueTask.CompletedTask;
}
