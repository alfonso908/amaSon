using AmaSon.Shared.Dtos;
using AmaSonApi.Services;

namespace AmaSonApi.Repositories;

internal sealed class RutaRepartoRepositoryDemo(RepartoFake reparto, IRepartidorRepository repartidores)
    : IRutaRepartoRepository
{
    public Task<RutaRepartoDto?> BuscarActualAsync(int idRepartidor, CancellationToken cancellationToken)
    {
        var ruta = Rutas(idRepartidor);
        return Task.FromResult(ruta is null ? null : reparto.LeerPendientes(idRepartidor, ruta));
    }

    public Task<IReadOnlyList<ResumenRutaDto>> HistorialAsync(int idRepartidor, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<ResumenRutaDto>>([]);

    public async Task<IReadOnlyList<RutaAsignada>> ListarActualesAsync(CancellationToken cancellationToken)
    {
        var lista = new List<RutaAsignada>();
        foreach (var repartidor in await repartidores.ListarRepartidoresAsync(cancellationToken))
        {
            if (Rutas(repartidor.Id) is not { } ruta)
                continue;

            var pendientes = reparto.LeerPendientes(repartidor.Id, ruta);
            lista.Add(new(repartidor.Id, repartidor.Nombre, pendientes, pendientes.EntregasHechas.Count));
        }
        return lista;
    }

    // Rutas de demostración en Málaga. Las direcciones y los códigos postales son reales
    // (comprobados en OpenStreetMap): el geocodificador descarta los que no coinciden.
    private static RutaRepartoDto? Rutas(int idRepartidor)
    {
        var fecha = DateOnly.FromDateTime(DateTime.Today);
        return idRepartidor switch
        {
            6 => new(1, fecha, "en_curso", "1234LMN",
            [
                new(2, 2, "AMS-PKG-000002", "Calle Carretería 50", "29008"),
                new(3, null, "AMS-PKG-000003", "Calle Héroe de Sostoa 50, 2ºB", "29002")
            ]),
            7 => new(2, fecha, "planificada", "5678KJH", []),
            8 => new(5, fecha, "planificada", "1357JVL",
            [
                new(8, 7, "AMS-DEMO-000008", "Calle Granada 12, 2º A", "29015"),
                new(9, 8, "AMS-DEMO-000009", "Calle Carretería 50", "29008")
            ]),
            98 => new(4, fecha, "planificada", "2468BCD",
            [
                new(6, null, "AMS-DEMO-000006", "Calle Mauricio Moro Pareto 2", "29002"),
                new(7, null, "AMS-DEMO-000007", "Alameda Principal 20", "29005", TipoEntrega.PuntoRecogida)
            ]),
            _ => null
        };
    }
}
