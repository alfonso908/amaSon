using System.Security.Claims;
using System.Text.Json;
using AmaSon.Shared;
using AmaSon.Shared.Dtos;
using AmaSonApi.Repositories;
using AmaSonApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSonApi.Controllers;

[ApiController]
[Route("api/rutas")]
[Authorize(Roles = Roles.Repartidor)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RutasController(
    IRutaRepartoRepository rutas, IRepartoRepository reparto, PlanificadorRutas planificador,
    OpenRouteServiceCliente ors) : ControllerBase
{
    [HttpGet("mia")]
    public async Task<ActionResult<RutaDto>> Mia(
        double? lat, double? lon, int? idPaquete, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var idRepartidor))
            return Unauthorized();

        if (lat.HasValue != lon.HasValue
            || (lat is double latitud && lon is double longitud && !OpenRouteServiceCliente.CoordenadasValidas(latitud, longitud)))
            return Problem(statusCode: 400, detail: "Indica una latitud y una longitud válidas.");

        await reparto.AsignarDevolucionesAsync(idRepartidor, cancellationToken);
        var asignada = await rutas.BuscarActualAsync(idRepartidor, cancellationToken);
        if (asignada is null)
            return Problem(statusCode: 404, detail: "No tienes una ruta asignada.");

        var visitas = asignada.Visitas;
        // Todo hecho en la ruta que está en la calle: toca volver al almacén
        if (visitas.Count == 0 && asignada.Estado == "en_curso")
            return await VueltaAsync(asignada, lat is double latV && lon is double lonV ? new(latV, lonV) : null, cancellationToken);

        if (idPaquete.HasValue && !visitas.Any(entrega => entrega.IdPaquete == idPaquete))
            return Problem(statusCode: 404, detail: "El paquete no está pendiente en tu ruta.");

        var estado = new RutaDto
        {
            Matricula = asignada.Matricula,
            EntregasHechas = asignada.EntregasHechas
        };
        if (visitas.Count == 0)
            return estado with { Aviso = "Sin paradas pendientes." };

        var origen = lat is double latGps && lon is double lonGps
            ? new CoordenadaDto(latGps, lonGps)
            : asignada.Salida ?? (asignada.NombreBase is null ? planificador.LeerSalida() : null);
        var planificada = ors.TieneClave && origen != null
            ? await planificador.PlanificarAsync(asignada, cancellationToken) : asignada;
        var entregas = planificada.Visitas.ToList();
        var indice = idPaquete is int id ? entregas.FindIndex(entrega => entrega.IdPaquete == id) : 0;
        var entrega = entregas[indice];
        var parada = planificada.Plan?.Paradas.FirstOrDefault(punto => punto.IdPaquete == entrega.IdPaquete);
        var numeros = RutaRepartoDto.NumerarParadas(entregas);
        RutaDto Para(EntregaDto tarea) => estado with
        {
            Plan = planificada.Plan,
            IdPaquete = tarea.IdPaquete,
            TotalParadas = numeros.Values.Max(),
            NumeroParada = numeros[tarea.IdPaquete],
            PaquetesParada = numeros.Count(p => p.Key > 0 && p.Value == numeros[tarea.IdPaquete]),
            RecogidasParada = numeros.Count(p => p.Key < 0 && p.Value == numeros[tarea.IdPaquete]),
            Destino = tarea.Numero ?? tarea.Codigo,
            CodigoPedido = tarea.Codigo,
            Numero = tarea.Numero,
            NombrePunto = tarea.NombrePunto,
            CodigoPunto = tarea.CodigoPunto,
            TipoEntrega = tarea.Tipo,
            PermiteConfirmar = tarea.IdPaquete > 0 && !tarea.EsCarga && asignada.PermiteConfirmar,
            EsCarga = tarea.EsCarga,
            PermiteCargar = tarea.EsCarga && asignada.PermiteConfirmar,
            PuntoDestino = tarea.Ubicacion,
            DestinoExacto = tarea.Ubicacion is not null,
            DireccionDestino = (tarea.IdPaquete < 0 ? "Recogida · " : "") + $"{tarea.Direccion}, {tarea.CodigoPostal}"
        };
        estado = Para(entrega);
        if (!ors.TieneClave)
            return estado with { Aviso = "Navegación interna no disponible. Usa Navegar para abrir el destino." };
        if (origen is null)
            return estado with { Aviso = "Falta el origen. Puedes abrir el destino en otra aplicación." };

        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        plazo.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            var destino = parada is null
                ? entrega.Ubicacion is { } puntoCarga ? new DestinoGeocodificado(puntoCarga, true)
                    : await ors.BuscarEntregaAsync(entrega, plazo.Token)
                : new DestinoGeocodificado(parada.Ubicacion, parada.DestinoExacto);
            // Si el plan completo falla, el mapa inicial puede guiar a la primera entrega localizable.
            if (destino is null && idPaquete is null)
            {
                for (var siguiente = 1; siguiente < entregas.Count; siguiente++)
                {
                    var alternativa = entregas[siguiente];
                    destino = await ors.BuscarEntregaAsync(alternativa, plazo.Token);
                    if (destino is null)
                        continue;

                    entrega = alternativa;
                    break;
                }
            }

            estado = Para(entrega);
            if (destino is null)
                return estado with { Aviso = "Revisa la dirección de esta entrega para poder navegar." };

            estado = estado with { PuntoDestino = destino.Ubicacion, DestinoExacto = destino.Exacto };
            var trayecto = await ors.CalcularRutaAsync(origen, destino.Ubicacion, plazo.Token);
            return estado with
            {
                Puntos = trayecto.Puntos,
                Pasos = trayecto.Pasos,
                DistanciaMetros = trayecto.DistanciaMetros,
                DuracionSegundos = trayecto.DuracionSegundos
            };
        }
        catch (InvalidOperationException error)
        {
            return estado with { Aviso = error.Message };
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidDataException
            || error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return estado with { Aviso = "No se pudo calcular el trayecto. Vuelve a intentarlo." };
        }
    }

    // Trayecto desde donde está el repartidor (o, sin GPS, desde su última entrega) hasta el almacén de la ruta
    private async Task<RutaDto> VueltaAsync(RutaRepartoDto ruta, CoordenadaDto? gps, CancellationToken cancellationToken)
    {
        var (almacen, destino) = await planificador.UbicacionSalidaAsync(rutas, ruta.Id, cancellationToken);
        var esBase = almacen is { EsBase: true };
        var nombre = almacen?.Nombre ?? "Almacén";
        var vuelta = new RutaDto
        {
            Matricula = ruta.Matricula,
            EntregasHechas = ruta.EntregasHechas,
            Vuelta = true,
            VueltaABase = esBase,
            IdRuta = ruta.Id,
            Destino = nombre,
            DireccionDestino = almacen is null ? nombre : $"{nombre} · {almacen.Direccion}",
            PuntoDestino = destino,
            DestinoExacto = destino is not null
        };
        if (destino is null)
            return vuelta with { Aviso = esBase ? "Falta la ubicación de la base." : "Falta la ubicación del almacén." };
        if (!ors.TieneClave)
            return vuelta with { Aviso = "Navegación interna no disponible. Usa Navegar para abrir el destino." };

        var origen = gps ?? (ruta.EntregasHechas.MaxBy(entrega => entrega.Hora) is { } ultima
            ? new CoordenadaDto(ultima.Lat, ultima.Lon) : null);
        if (origen is null)
            return vuelta with { Aviso = "Esperando tu ubicación para calcular la vuelta." };

        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        plazo.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            var trayecto = await ors.CalcularRutaAsync(origen, destino, plazo.Token);
            return vuelta with
            {
                Puntos = trayecto.Puntos,
                Pasos = trayecto.Pasos,
                DistanciaMetros = trayecto.DistanciaMetros,
                DuracionSegundos = trayecto.DuracionSegundos
            };
        }
        catch (InvalidOperationException error)
        {
            return vuelta with { Aviso = error.Message };
        }
        catch (Exception error) when (error is HttpRequestException or JsonException or InvalidDataException
            || error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return vuelta with { Aviso = "No se pudo calcular la vuelta. Vuelve a intentarlo." };
        }
    }
}
