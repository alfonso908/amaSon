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

    public Task<string?> ActualizarJornadaAsync(int idRepartidor, int idRuta, ActualizarJornadaRequest peticion,
        CancellationToken cancellationToken)
    {
        var ruta = Rutas(idRepartidor);
        return Task.FromResult(ruta?.Id == idRuta
            ? reparto.ActualizarJornada(idRepartidor, ruta, peticion)
            : "No tienes esa ruta asignada.");
    }

    public Task<(EntregaHechaDto? Entrega, string? Error)> ConfirmarEntregaAsync(
        int idRepartidor, ConfirmarEntregaRequest peticion, CoordenadaDto posicion, CancellationToken cancellationToken)
    {
        var ruta = Rutas(idRepartidor);
        return Task.FromResult(ruta is null
            ? (null, "No tienes una ruta asignada.")
            : reparto.Confirmar(idRepartidor, ruta, peticion, posicion));
    }

    public async Task<IReadOnlyList<RutaAsignada>> ListarActualesAsync(CancellationToken cancellationToken)
    {
        var lista = new List<RutaAsignada>();
        foreach (var repartidor in await repartidores.ListarRepartidoresAsync(cancellationToken))
        {
            if (Rutas(repartidor.Id) is not { } ruta)
                continue;

            var pendientes = reparto.LeerPendientes(repartidor.Id, ruta);
            if (pendientes.Estado != "finalizada")
                lista.Add(new(repartidor.Id, repartidor.Nombre, pendientes, pendientes.EntregasHechas.Count));
        }
        return lista;
    }

    // Rutas de demostración en Málaga. Las direcciones y los códigos postales son reales
    // (comprobados en OpenStreetMap): el geocodificador descarta los que no coinciden.
    private static RutaRepartoDto? Rutas(int idRepartidor)
    {
        var fecha = new DateOnly(2026, 12, 14);
        return idRepartidor switch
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
                    { NombrePunto = "Kiosco Alameda" }
            ]),
            101 => new(101, fecha, "en_curso", "6101LMB",
            [
                new(101, 101, "AMS-MAL-1-1", "Calle Marqués de Larios 4, Málaga", "29005"),
                new(102, 102, "AMS-MAL-1-2", "Calle Nueva 13, Málaga", "29005")
            ]),
            102 => new(102, fecha, "en_curso", "6102LMB",
            [
                new(103, 103, "AMS-MAL-2-1", "Calle Granada 62, Málaga", "29015"),
                new(104, 104, "AMS-MAL-2-2", "Plaza de la Merced 15, Málaga", "29012"),
                new(105, 105, "AMS-MAL-2-3", "Calle Alcazabilla 8, Málaga", "29015")
            ]),
            103 => new(103, fecha, "en_curso", "6103LMB",
            [
                new(106, 106, "AMS-MAL-3-1", "Calle Alemania 5, Málaga", "29001"),
                new(107, 107, "AMS-MAL-3-2", "Calle Córdoba 3, Málaga", "29001"),
                new(108, 108, "AMS-MAL-3-3", "Avenida de Manuel Agustín Heredia 16, Málaga", "29001"),
                new(109, 109, "AMS-MAL-3-4", "Calle Tomás Heredia 12, Málaga", "29001")
            ]),
            104 => new(104, fecha, "en_curso", "6104LMB",
            [
                new(110, 110, "AMS-MAL-4-1", "Paseo de Reding 8, Málaga", "29016"),
                new(111, 111, "AMS-MAL-4-2", "Paseo de Sancha 22, Málaga", "29016"),
                new(112, 112, "AMS-MAL-4-3", "Avenida de Príes 4, Málaga", "29016"),
                new(113, 113, "AMS-MAL-4-4", "Calle Fernando Camino 12, Málaga", "29016"),
                new(114, 114, "AMS-MAL-4-5", "Paseo Marítimo Ciudad de Melilla 11, Málaga", "29016")
            ]),
            105 => new(105, fecha, "en_curso", "6105LMB",
            [
                new(115, 115, "AMS-MAL-5-1", "Avenida de Sor Teresa Prat 15, Málaga", "29003"),
                new(116, 116, "AMS-MAL-5-2", "Calle Pacífico 26, Málaga", "29004"),
                new(117, 117, "AMS-MAL-5-3", "Calle Héroe de Sostoa 100, Málaga", "29002"),
                new(118, 118, "AMS-MAL-5-4", "Calle Ayala 62, Málaga", "29002"),
                new(119, 119, "AMS-MAL-5-5", "Calle la Unión 48, Málaga", "29006")
            ]),
            _ => null
        };
    }
}
