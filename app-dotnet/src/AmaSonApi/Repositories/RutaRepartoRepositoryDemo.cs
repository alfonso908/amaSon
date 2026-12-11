using AmaSon.Shared.Dtos;
using AmaSonApi.Services;

namespace AmaSonApi.Repositories;

internal sealed class RutaRepartoRepositoryDemo(RepartoFake reparto) : IRutaRepartoRepository
{
    public Task<RutaRepartoDto?> BuscarActualAsync(int idRepartidor, CancellationToken cancellationToken)
    {
        var fecha = new DateOnly(2026, 12, 14);
        RutaRepartoDto? ruta = idRepartidor switch
        {
            6 => new(1, fecha, "en_curso", "1234LMN",
            [
                new(2, 2, "AMS-PKG-000002", "Polígono Las Mercedes, nave 4", "28022"),
                new(3, null, "AMS-PKG-000003", "Avenida de América 40", "28028")
            ]),
            7 => new(2, fecha, "planificada", "5678KJH", []),
            98 => new(4, fecha, "planificada", "2468BCD",
            [
                new(6, null, "AMS-DEMO-000006", "Calle de Alcalá 50", "28014"),
                new(7, null, "AMS-DEMO-000007", "Calle de Atocha 70", "28012", TipoEntrega.PuntoRecogida)
            ]),
            _ => null
        };
        return Task.FromResult(ruta is null ? null : reparto.LeerPendientes(idRepartidor, ruta));
    }
}
