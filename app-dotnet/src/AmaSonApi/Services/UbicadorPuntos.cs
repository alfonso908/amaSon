using System.Text.Json;
using AmaSon.Shared.Dtos;
using AmaSonApi.Repositories;

namespace AmaSonApi.Services;

// Dónde está cada punto de recogida aprobado y activo.
public sealed class UbicadorPuntos(
    IPuntoRecogidaRepository puntos, OpenRouteServiceCliente ors, ILogger<UbicadorPuntos> logger)
{
    // Los que no tienen la posición guardada (por ejemplo, los creados desde la app) se buscan por su
    // dirección; si no se encuentran, no salen.
    public async Task<IReadOnlyList<PuntoAdminDto>> ActivosAsync(CancellationToken cancellationToken)
    {
        var resultado = new List<PuntoAdminDto>();
        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        plazo.CancelAfter(TimeSpan.FromSeconds(10));
        foreach (var punto in (await puntos.ListarAsync(cancellationToken)).Where(punto => punto is { Activo: true, Aprobado: true }))
        {
            if (punto is { Latitud: not null, Longitud: not null })
                resultado.Add(punto);
            else if (await BuscarAsync(new EntregaDto(0, null, "", punto.Direccion, punto.CodigoPostal,
                TipoEntrega.PuntoRecogida), plazo.Token, cancellationToken) is { } lugar)
                resultado.Add(punto with { Latitud = lugar.Latitud, Longitud = lugar.Longitud });
        }
        return resultado;
    }

    // El más cercano a la casa del cliente, en línea recta. Si su dirección no se encuentra, a donde está el repartidor.
    public async Task<PuntoCercanoDto?> MasCercanoAsync(
        EntregaDto entrega, CoordenadaDto repartidor, CancellationToken cancellationToken)
    {
        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        plazo.CancelAfter(TimeSpan.FromSeconds(8));
        var casa = await BuscarAsync(entrega, plazo.Token, cancellationToken) ?? repartidor;
        return (await ActivosAsync(cancellationToken))
            .Select(punto => new PuntoCercanoDto(punto.Id, punto.Nombre, punto.Direccion, punto.CodigoPostal, punto.Horario,
                Metros(casa, new(punto.Latitud!.Value, punto.Longitud!.Value))))
            .MinBy(punto => punto.Metros);
    }

    private async Task<CoordenadaDto?> BuscarAsync(EntregaDto entrega, CancellationToken plazo, CancellationToken cancellationToken)
    {
        if (!ors.TieneClave || plazo.IsCancellationRequested)
            return null;

        try
        {
            return (await ors.BuscarEntregaAsync(entrega, plazo))?.Ubicacion;
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested && error is HttpRequestException
            or JsonException or InvalidDataException or InvalidOperationException or OperationCanceledException)
        {
            logger.LogWarning("No se pudo ubicar una dirección ({TipoError}).", error.GetType().Name);
            return null;
        }
    }

    private static double Metros(CoordenadaDto a, CoordenadaDto b)
    {
        static double Rad(double grados) => grados * Math.PI / 180;
        var h = Math.Pow(Math.Sin(Rad(b.Latitud - a.Latitud) / 2), 2)
            + Math.Cos(Rad(a.Latitud)) * Math.Cos(Rad(b.Latitud)) * Math.Pow(Math.Sin(Rad(b.Longitud - a.Longitud) / 2), 2);
        return 2 * 6_371_000 * Math.Asin(Math.Sqrt(h));
    }
}
