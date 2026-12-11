using AmaSon.Shared.Dtos;
using AmaSonApi.Services;

namespace AmaSonApi.Repositories;

internal sealed class RutaRepartoRepositoryDemo(RepartoFake reparto) : IRutaRepartoRepository
{
    public Task<RutaRepartoDto?> BuscarActualAsync(int idRepartidor, CancellationToken cancellationToken)
    {
        // Rutas de demostración en Málaga. Las direcciones y los códigos postales son reales
        // (comprobados en OpenStreetMap): el geocodificador descarta los que no coinciden.
        var fecha = new DateOnly(2026, 12, 14);
        RutaRepartoDto? ruta = idRepartidor switch
        {
            6 => new(1, fecha, "en_curso", "1234LMN",
            [
                new(2, 2, "AMS-PKG-000002", "Calle Carretería 50", "29008"),
                new(3, null, "AMS-PKG-000003", "Calle Héroe de Sostoa 50, 2ºB", "29002")
            ]),
            7 => new(2, fecha, "planificada", "5678KJH", []),
            98 => new(4, fecha, "planificada", "2468BCD",
            [
                new(6, null, "AMS-DEMO-000006", "Calle Mauricio Moro Pareto 2", "29002"),
                new(7, null, "AMS-DEMO-000007", "Alameda Principal 20", "29005", TipoEntrega.PuntoRecogida)
            ]),
            _ => null
        };
        return Task.FromResult(ruta is null ? null : reparto.LeerPendientes(idRepartidor, ruta));
    }
}
