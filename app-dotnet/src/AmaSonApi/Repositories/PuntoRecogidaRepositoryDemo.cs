using AmaSon.Shared.Dtos;

namespace AmaSonApi.Repositories;

// Punto de recogida de las rutas de demostración en Málaga.
// Sus paquetes salen de las rutas de prueba: los que tienen que entregarse en un punto van "en camino";
// cuando el repartidor confirma la entrega (QR del paquete + QR del punto), pasan a "en el punto".
internal sealed class PuntoRecogidaRepositoryDemo(IRutaRepartoRepository rutas) : IPuntoRecogidaRepository
{
    public const int IdPunto = 97;              // El usuario punto@amason.es
    public const string CodigoQr = "AMS-PR-0001"; // El código que espera la confirmación de demostración

    public async Task<PuntoRecogidaDto?> BuscarAsync(int idUsuario, CancellationToken cancellationToken)
    {
        if (idUsuario != IdPunto)
            return null;

        var paquetes = new List<PaquetePuntoDto>();
        foreach (var asignada in await rutas.ListarActualesAsync(cancellationToken))
        {
            paquetes.AddRange(asignada.Ruta.Entregas
                .Where(entrega => entrega.Tipo == TipoEntrega.PuntoRecogida)
                .Select(entrega => new PaquetePuntoDto(entrega.Codigo, EstadoPaquetePunto.EnCamino)
                {
                    Repartidor = asignada.Repartidor,
                    Matricula = asignada.Ruta.Matricula
                }));
            paquetes.AddRange(asignada.Ruta.EntregasHechas
                .Where(entrega => entrega.Tipo == TipoEntrega.PuntoRecogida)
                .Select(entrega => new PaquetePuntoDto(entrega.CodigoPedido, EstadoPaquetePunto.EnElPunto)
                {
                    Repartidor = asignada.Repartidor,
                    Llegada = entrega.Hora
                }));
        }

        // Uno que ya estaba en el punto desde ayer, para que la lista de prueba tenga de los dos tipos
        paquetes.Add(new PaquetePuntoDto("AMS-DEMO-000009", EstadoPaquetePunto.EnElPunto)
        {
            Llegada = new DateTime(2026, 12, 13, 17, 40, 0, DateTimeKind.Utc)
        });

        return new PuntoRecogidaDto(IdPunto, "Kiosco Alameda", "Alameda Principal 20", "29005",
            "L-S 09:00-21:00", "952000097", CodigoQr, paquetes);
    }
}
