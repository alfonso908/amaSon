using System.Globalization;
using System.Text.Json;
using AmaSon.Shared.Dtos;
using Microsoft.Extensions.Caching.Memory;

namespace AmaSonApi.Services;

public sealed class PlanificadorRutas(
    OpenRouteServiceCliente ors, IConfiguration config, IMemoryCache cache, ILogger<PlanificadorRutas> logger)
{
    // Si alguna dirección no se encuentra, no hay plan: el repartidor tiene que saber que le falta una parada.
    // Con permitirParcial (el mapa del administrador) se calcula el recorrido con las que sí se encuentran;
    // AvisoPlan dice cuáles faltan.
    public async Task<RutaRepartoDto> PlanificarAsync(
        RutaRepartoDto ruta, CancellationToken cancellationToken, bool permitirParcial = false)
    {
        var visitas = ruta.Visitas;
        if (visitas.Count == 0)
            return ruta;

        var salida = LeerSalida();
        if (!ors.TieneClave || salida is null)
            return ruta with { AvisoPlan = "Configura la clave de OpenRouteService y la ubicación del almacén." };

        var claveCache = ("plan", JsonSerializer.Serialize(new { ruta, salida }));
        if (cache.TryGetValue<RutaRepartoDto>(claveCache, out var guardada) && guardada is not null)
            return guardada;

        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        plazo.CancelAfter(TimeSpan.FromSeconds(20));
        var destinos = new Dictionary<int, ParadaDto>();
        try
        {
            foreach (var entrega in visitas)
            {
                var destino = await ors.BuscarEntregaAsync(entrega, plazo.Token);
                if (destino is null)
                    continue;

                destinos.Add(entrega.IdPaquete, new(entrega.IdPaquete, destino.Ubicacion, destino.Exacto));
            }

            string? aviso = null;
            if (destinos.Count != visitas.Count)
            {
                if (!permitirParcial || destinos.Count == 0)
                    return ruta with
                    {
                        Localizadas = destinos.Values.ToArray(),
                        AvisoPlan = $"Se localizaron {destinos.Count} de {visitas.Count} tareas. Revisa las direcciones sin ubicación."
                    };

                var sinUbicar = visitas.Where(e => !destinos.ContainsKey(e.IdPaquete)).Select(e => e.Codigo);
                aviso = $"Recorrido incompleto. Dirección sin localizar: {string.Join(", ", sinUbicar)}";
                claveCache = ("plan-parcial", claveCache.Item2);
                if (cache.TryGetValue<RutaRepartoDto>(claveCache, out var parcial) && parcial is not null)
                    return parcial;
            }

            var localizadas = visitas.Where(e => destinos.ContainsKey(e.IdPaquete)).ToArray();
            var orden = localizadas.Any(e => e.Orden.HasValue)
                ? localizadas.Select(e => e.IdPaquete).ToArray()
                : await ors.OptimizarAsync(salida, destinos.Values.ToArray(), plazo.Token);
            var paradas = orden.Select(id => destinos[id]).ToArray();
            var trazado = await ors.TrazarAsync(paradas.Select(parada => parada.Ubicacion).Prepend(salida), plazo.Token);
            var entregas = ruta.Entregas.ToDictionary(entrega => entrega.IdPaquete);
            var resultado = ruta with
            {
                // Las que no se han podido localizar van al final: siguen pendientes
                Entregas = orden.Where(entregas.ContainsKey).Select(id => entregas[id])
                    .Concat(ruta.Entregas.Where(e => !destinos.ContainsKey(e.IdPaquete))).ToArray(),
                AvisoPlan = aviso,
                Plan = new(salida, paradas, trazado.Puntos, trazado.Metros, trazado.Segundos,
                    paradas.Length == 1 ? trazado.Segundos : trazado.Primera,
                    paradas.Length == 1 ? trazado.Metros : trazado.MetrosPrimera)
            };
            // El incompleto caduca pronto, como las direcciones no encontradas, para volver a intentarlo
            cache.Set(claveCache, resultado, aviso is null ? TimeSpan.FromHours(12) : TimeSpan.FromMinutes(5));
            return resultado;
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidDataException
            or InvalidOperationException or FormatException
            || error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("No se pudo calcular la ruta {RutaId} con OpenRouteService ({TipoError}).",
                ruta.Id, error.GetType().Name);
            return ruta with { Localizadas = destinos.Values.ToArray(), AvisoPlan = "No se pudo ordenar el recorrido completo. Puedes abrir una entrega desde Pedidos." };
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
