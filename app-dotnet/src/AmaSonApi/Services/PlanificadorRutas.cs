using System.Globalization;
using System.Text.Json;
using AmaSon.Shared.Dtos;
using Microsoft.Extensions.Caching.Memory;

namespace AmaSonApi.Services;

public sealed class PlanificadorRutas(
    OpenRouteServiceCliente ors, IConfiguration config, IMemoryCache cache, ILogger<PlanificadorRutas> logger)
{
    public async Task<RutaRepartoDto> PlanificarAsync(RutaRepartoDto ruta, CancellationToken cancellationToken)
    {
        if (ruta.Entregas.Count == 0)
            return ruta;

        var salida = LeerSalida();
        if (!ors.TieneClave || salida is null)
            return ruta with { AvisoPlan = "Configura la clave de OpenRouteService y la ubicación del almacén." };

        var claveCache = ("plan", JsonSerializer.Serialize(new { ruta, salida }));
        if (cache.TryGetValue<RutaRepartoDto>(claveCache, out var guardada) && guardada is not null)
            return guardada;

        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        plazo.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            var destinos = new Dictionary<int, ParadaDto>();
            foreach (var entrega in ruta.Entregas)
            {
                var destino = await ors.BuscarEntregaAsync(entrega, plazo.Token);
                if (destino is null)
                    return ruta with { AvisoPlan = $"Revisa la dirección del paquete {entrega.Codigo} para poder ordenar todas las paradas." };

                destinos.Add(entrega.IdPaquete, new(entrega.IdPaquete, destino.Ubicacion, destino.Exacto));
            }

            var reintentos = ruta.Incidencias.Where(i => i.Estado == EstadoIncidencia.Reintento)
                .Select(i => i.Paquete.IdPaquete).ToHashSet();
            var orden = (await ors.OptimizarAsync(salida, destinos.Values.ToArray(), plazo.Token))
                .OrderBy(reintentos.Contains).ToArray();
            var paradas = orden.Select(id => destinos[id]).ToArray();
            var trazado = await ors.TrazarAsync(paradas.Select(parada => parada.Ubicacion).Prepend(salida), plazo.Token);
            var entregas = ruta.Entregas.ToDictionary(entrega => entrega.IdPaquete);
            var resultado = ruta with
            {
                Entregas = orden.Select(id => entregas[id]).ToArray(),
                Plan = new(salida, paradas, trazado)
            };
            cache.Set(claveCache, resultado, TimeSpan.FromHours(12));
            return resultado;
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidDataException
            or InvalidOperationException or FormatException
            || error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("No se pudo calcular la ruta {RutaId} con OpenRouteService ({TipoError}).",
                ruta.Id, error.GetType().Name);
            return ruta with { AvisoPlan = "No se pudo ordenar el recorrido completo. Puedes abrir una entrega desde Pedidos." };
        }
    }

    public CoordenadaDto? LeerSalida()
    {
        if (double.TryParse(config["Rutas:Almacen:Latitud"], CultureInfo.InvariantCulture, out var latitud)
            && double.TryParse(config["Rutas:Almacen:Longitud"], CultureInfo.InvariantCulture, out var longitud)
            && OpenRouteServiceCliente.CoordenadasValidas(latitud, longitud))
            return new(latitud, longitud);

        return null;
    }
}
