using System.Globalization;
using System.Text.Json;
using AmaSon.Shared.Dtos;
using AmaSonApi.Repositories;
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

        var salida = ruta.Salida ?? (ruta.NombreBase is null ? LeerSalida() : null);
        if (!ors.TieneClave || salida is null)
            return ruta with { AvisoPlan = "Configura la clave de OpenRouteService y la ubicación del punto de salida." };

        // Se guarda solo el recorrido, que depende de las paradas. El resto (estado, entregas hechas...)
        // sale siempre de la ruta recién leída de la base de datos.
        var claveCache = ("plan", JsonSerializer.Serialize(new { ruta.Id, visitas, salida }));
        if (cache.TryGetValue<Recorrido>(claveCache, out var guardado) && guardado is not null)
            return ConRecorrido(ruta, guardado);

        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        plazo.CancelAfter(TimeSpan.FromSeconds(20));
        var destinos = new Dictionary<int, ParadaDto>();
        try
        {
            foreach (var entrega in visitas)
            {
                var destino = entrega.Ubicacion is { } ubicacion
                    ? new DestinoGeocodificado(ubicacion, true) : await ors.BuscarEntregaAsync(entrega, plazo.Token);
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
                if (cache.TryGetValue<Recorrido>(claveCache, out var parcial) && parcial is not null)
                    return ConRecorrido(ruta, parcial);
            }

            var localizadas = visitas.Where(e => destinos.ContainsKey(e.IdPaquete)).ToArray();
            var orden = localizadas.Any(e => e.Orden.HasValue)
                ? localizadas.Select(e => e.IdPaquete).ToArray()
                : await ors.OptimizarAsync(salida, destinos.Values.ToArray(), plazo.Token);
            var paradas = orden.Select(id => destinos[id]).ToArray();
            var puntos = paradas.Select(parada => parada.Ubicacion).Prepend(salida);
            var regreso = ruta.NombreBase is not null && ruta.CargasPendientes.Count == 0;
            if (regreso)
                puntos = puntos.Append(salida);
            var trazado = await ors.TrazarAsync(puntos, plazo.Token);
            var resultado = new Recorrido(orden,
                new(salida, paradas, trazado.Puntos, trazado.Metros, trazado.Segundos,
                    paradas.Length == 1 && !regreso ? trazado.Segundos : trazado.Primera,
                    paradas.Length == 1 && !regreso ? trazado.Metros : trazado.MetrosPrimera), aviso);
            // El incompleto caduca pronto, como las direcciones no encontradas, para volver a intentarlo
            cache.Set(claveCache, resultado, aviso is null ? TimeSpan.FromHours(12) : TimeSpan.FromMinutes(5));
            return ConRecorrido(ruta, resultado);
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

    // Para el mapa del administrador: pone en su dirección las entregas sin posición guardada y, si la ruta
    // ha terminado, calcula el recorrido que pasa por las entregas en el orden en que se hicieron.
    // Si OpenRouteService falla o se acaba el plazo, devuelve lo que tenga: el mapa las une con líneas rectas.
    public async Task<RutaRepartoDto> CompletarHechasAsync(RutaRepartoDto ruta,
        IReadOnlyList<EntregaHechaDto> sinUbicar, bool terminada, CancellationToken plazo)
    {
        if (!ors.TieneClave)
            return ruta;

        try
        {
            foreach (var entrega in sinUbicar)
            {
                var destino = await ors.BuscarEntregaAsync(new EntregaDto(0, null, entrega.CodigoPedido, entrega.Destino,
                    entrega.CodigoPostal ?? "", entrega.Tipo), plazo);
                if (destino is null)
                    continue;

                entrega.Lat = destino.Ubicacion.Latitud;
                entrega.Lon = destino.Ubicacion.Longitud;
                ruta = ruta with { EntregasHechas = ruta.EntregasHechas.Append(entrega).OrderBy(hecha => hecha.Hora).ToArray() };
            }

            if (!terminada || ruta.EntregasHechas.Count is 0 or > 45
                || (ruta.Salida ?? (ruta.NombreBase is null ? LeerSalida() : null)) is not { } salida)
                return ruta;

            var puntos = ruta.EntregasHechas.Select(entrega => new CoordenadaDto(entrega.Lat, entrega.Lon)).Distinct().ToList();
            // Una entrega a más de 100 km no salió de este almacén
            if (Math.Abs(puntos[0].Latitud - salida.Latitud) < 1 && Math.Abs(puntos[0].Longitud - salida.Longitud) < 1)
                puntos.Insert(0, salida);
            if (puntos.Count < 2)
                return ruta;

            var clave = ("terminada", string.Join(";", puntos));
            if (!cache.TryGetValue<PlanRutaDto>(clave, out var plan) || plan is null)
            {
                var trazado = await ors.TrazarAsync(puntos, plazo);
                plan = new(salida, [], trazado.Puntos, trazado.Metros, trazado.Segundos, 0, 0);
                cache.Set(clave, plan, TimeSpan.FromHours(12));
            }
            return ruta with { Plan = plan };
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidDataException
            or InvalidOperationException or FormatException or OperationCanceledException)
        {
            logger.LogWarning("No se pudo completar la ruta {RutaId} ({TipoError}).", ruta.Id, error.GetType().Name);
            return ruta;
        }
    }

    private static RutaRepartoDto ConRecorrido(RutaRepartoDto ruta, Recorrido recorrido)
    {
        var entregas = ruta.Entregas.ToDictionary(entrega => entrega.IdPaquete);
        return ruta with
        {
            // Las que no se han podido localizar van al final: siguen pendientes
            Entregas = recorrido.Orden.Where(entregas.ContainsKey).Select(id => entregas[id])
                .Concat(ruta.Entregas.Where(e => !recorrido.Orden.Contains(e.IdPaquete))).ToArray(),
            AvisoPlan = recorrido.Aviso,
            Plan = recorrido.Plan
        };
    }

    private sealed record Recorrido(IReadOnlyList<int> Orden, PlanRutaDto Plan, string? Aviso);

    public CoordenadaDto? LeerSalida()
    {
        if (double.TryParse(config["Rutas:Almacen:Latitud"], CultureInfo.InvariantCulture, out var latitud)
            && double.TryParse(config["Rutas:Almacen:Longitud"], CultureInfo.InvariantCulture, out var longitud)
            && OpenRouteServiceCliente.CoordenadasValidas(latitud, longitud))
            return new(latitud, longitud);

        return null;
    }

    public async Task<(AlmacenRuta? Almacen, CoordenadaDto? Posicion)> UbicacionSalidaAsync(
        IRutaRepartoRepository rutas, int idRuta, CancellationToken ct)
    {
        var almacen = await rutas.BuscarAlmacenAsync(idRuta, ct);
        var posicion = almacen is { Latitud: double lat, Longitud: double lon }
            && OpenRouteServiceCliente.CoordenadasValidas(lat, lon) ? new CoordenadaDto(lat, lon)
            : almacen is { EsBase: true } ? null : LeerSalida();
        return (almacen, posicion);
    }
}
