using System.Net.Mail;
using AmaSon.Shared;
using AmaSon.Shared.Dtos;
using AmaSonApi.Models;
using AmaSonApi.Repositories;
using AmaSonApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace AmaSonApi.Controllers;

// Todo lo de aquí es solo para el administrador: el rol va dentro del token (JWT),
// así que un repartidor no puede entrar aunque conozca la dirección (recibe un 403).
[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.Administrador)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminController(
    IRutaRepartoRepository rutas, IRepartidorRepository repartidores, PlanificadorRutas planificador,
    IRepartoRepository reparto, VigilanciaRutas vigilancia, IMemoryCache cache) : ControllerBase
{
    private const int LongitudMinimaPassword = 8;

    // GET api/admin/rutas
    // La ruta actual de cada repartidor, con el recorrido ordenado para pintarlo en el mapa.
    [HttpGet("rutas")]
    public async Task<IReadOnlyList<RutaAdminDto>> Rutas(CancellationToken cancellationToken)
    {
        var resultado = new List<RutaAdminDto>();
        var sinUbicar = new Dictionary<int, IReadOnlyList<EntregaHechaDto>>();
        // Una detrás de otra (no a la vez) para no superar el límite de peticiones de OpenRouteService.
        // El planificador guarda cada recorrido calculado, así que la segunda vez es inmediato.
        foreach (var asignada in await rutas.ListarActualesAsync(cancellationToken))
        {
            var planificada = await planificador.PlanificarAsync(asignada.Ruta, cancellationToken, permitirParcial: true);
            vigilancia.Registrar(asignada.IdRepartidor, planificada);
            resultado.Add(new(asignada.IdRepartidor, asignada.Repartidor, planificada, asignada.Entregadas));
            sinUbicar[asignada.Ruta.Id] = asignada.SinUbicar;
        }
        await CompletarHechasAsync(resultado, sinUbicar, cancellationToken);
        return resultado;
    }

    // GET api/admin/rutas/otras
    // Las demás: las siguientes de cada repartidor y las últimas finalizadas. Van aparte para que calcular
    // las terminadas no retrase las que están en marcha.
    [HttpGet("rutas/otras")]
    public async Task<IReadOnlyList<RutaAdminDto>> OtrasRutas(CancellationToken cancellationToken)
    {
        var resultado = new List<RutaAdminDto>();
        var sinUbicar = new Dictionary<int, IReadOnlyList<EntregaHechaDto>>();
        foreach (var asignada in await rutas.ListarOtrasAsync(cancellationToken))
        {
            // De las finalizadas no hay nada que planificar. Solo se vigilan los desvíos de la actual
            var ruta = asignada.Ruta.Estado == "finalizada" ? asignada.Ruta
                : await planificador.PlanificarAsync(asignada.Ruta, cancellationToken, permitirParcial: true);
            resultado.Add(new(asignada.IdRepartidor, asignada.Repartidor, ruta, asignada.Entregadas));
            sinUbicar[ruta.Id] = asignada.SinUbicar;
        }
        await CompletarHechasAsync(resultado, sinUbicar, cancellationToken);
        return resultado;
    }

    // GET api/admin/rutas/dia?fecha=2026-12-15
    // Todas las rutas de ese día, estén como estén. Hoy, también las atrasadas.
    [HttpGet("rutas/dia")]
    public async Task<IReadOnlyList<RutaAdminDto>> RutasDelDia(
        [FromQuery, Microsoft.AspNetCore.Mvc.ModelBinding.BindRequired] DateOnly fecha, CancellationToken cancellationToken)
    {
        var resultado = new List<RutaAdminDto>();
        var sinUbicar = new Dictionary<int, IReadOnlyList<EntregaHechaDto>>();
        foreach (var asignada in await rutas.ListarDelDiaAsync(fecha, cancellationToken))
        {
            var ruta = asignada.Ruta;
            if (ruta.Estado != "finalizada")
                ruta = await planificador.PlanificarAsync(ruta, cancellationToken, permitirParcial: true);
            if (asignada.EsActual)
                vigilancia.Registrar(asignada.IdRepartidor, ruta);
            resultado.Add(new(asignada.IdRepartidor, asignada.Repartidor, ruta, asignada.Entregadas));
            sinUbicar[ruta.Id] = asignada.SinUbicar;
        }
        await CompletarHechasAsync(resultado, sinUbicar, cancellationToken);
        return resultado;
    }

    private async Task CompletarHechasAsync(List<RutaAdminDto> resultado,
        Dictionary<int, IReadOnlyList<EntregaHechaDto>> sinUbicar, CancellationToken cancellationToken)
    {
        // Las entregas hechas pueden ser muchas: lo que no dé tiempo a calcular ahora saldrá al recargar
        using var plazo = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        plazo.CancelAfter(TimeSpan.FromSeconds(10));
        for (var i = 0; i < resultado.Count && !plazo.IsCancellationRequested; i++)
            resultado[i] = resultado[i] with
            {
                Ruta = await planificador.CompletarHechasAsync(resultado[i].Ruta, sinUbicar[resultado[i].Ruta.Id],
                    resultado[i].Terminada, plazo.Token)
            };
    }

    // GET api/admin/posiciones
    // Dónde está ahora cada furgoneta con ruta asignada, y si se ha salido de su ruta. La app del administrador lo pide cada pocos
    // segundos para moverlas por el mapa. Las que no han mandado posición hace rato no salen.
    [HttpGet("posiciones")]
    public async Task<IReadOnlyList<PosicionFurgonetaDto>> Posiciones(CancellationToken cancellationToken)
    {
        var resultado = new List<PosicionFurgonetaDto>();
        var posiciones = await reparto.PosicionesAsync(cancellationToken);
        if (posiciones.Count == 0) return resultado;

        // Leer siempre la telemetría actual. Las asignaciones y sus paquetes se comparten entre paneles.
        var actuales = await cache.GetOrCreateAsync("admin:asignaciones-mapa", entrada =>
        {
            entrada.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(2);
            return rutas.ListarActualesAsync(cancellationToken);
        });
        foreach (var asignada in actuales!)
        {
            if (!posiciones.TryGetValue(asignada.Ruta.Id, out var posicion))
                continue;

            // Se comprueba aquí también, con la posición guardada: así sigue avisando aunque la API se haya reiniciado
            if (asignada.Ruta.Entregas.Count > 0)
            {
                if (vigilancia.FaltaTrazado(asignada.IdRepartidor, asignada.Ruta.Id))
                    vigilancia.Registrar(asignada.IdRepartidor,
                        await planificador.PlanificarAsync(asignada.Ruta, cancellationToken, permitirParcial: true));
                vigilancia.Comprobar(asignada.IdRepartidor, posicion.Latitud, posicion.Longitud, posicion.Hora);
            }

            // Con todas las entregas hechas vuelve al almacén por donde quiera: ya no hay ruta que seguir
            var (distancia, desviadoDesde) = asignada.Ruta.Entregas.Count > 0
                ? vigilancia.Buscar(asignada.IdRepartidor, asignada.Ruta.Id)
                : (null, null);
            resultado.Add(new(asignada.IdRepartidor, asignada.Repartidor, asignada.Ruta.Matricula,
                posicion.Latitud, posicion.Longitud, posicion.Rumbo, posicion.Hora)
            {
                IdRuta = asignada.Ruta.Id,
                Simulada = posicion.Simulada,
                DistanciaRuta = distancia is double metros ? Math.Round(metros) : null,
                DesviadoDesde = desviadoDesde
            });
        }
        return resultado;
    }

    // GET api/admin/repartidores
    // Todos los repartidores (también los dados de baja) con un resumen de su ruta actual.
    [HttpGet("repartidores")]
    public async Task<IReadOnlyList<RepartidorDto>> Repartidores(CancellationToken cancellationToken)
    {
        var lista = await repartidores.ListarRepartidoresAsync(cancellationToken);
        var actuales = (await rutas.ListarActualesAsync(cancellationToken)).ToDictionary(ruta => ruta.IdRepartidor);

        return lista.Select(repartidor => actuales.TryGetValue(repartidor.Id, out var asignada)
            ? ADto(repartidor) with
            {
                Matricula = asignada.Ruta.Matricula,
                EstadoRuta = asignada.Ruta.Estado,
                Pendientes = asignada.Ruta.Entregas.Count,
                Entregadas = asignada.Entregadas
            }
            : ADto(repartidor)).ToArray();
    }

    // POST api/admin/repartidores   con un JSON: { "nombre", "apellidos", "email", "password" }
    [HttpPost("repartidores")]
    public async Task<ActionResult<RepartidorDto>> Crear(
        NuevoRepartidorRequest peticion, CancellationToken cancellationToken)
    {
        var nombre = peticion.Nombre.Trim();
        var apellidos = peticion.Apellidos.Trim();
        var email = peticion.Email.Trim().ToLowerInvariant();

        if (nombre == "")
            return Problem(statusCode: 400, detail: "Escribe el nombre del repartidor.");
        if (nombre.Length > 100 || apellidos.Length > 150)
            return Problem(statusCode: 400, detail: "El nombre o los apellidos son demasiado largos.");
        if (!EmailValido(email))
            return Problem(statusCode: 400, detail: "Escribe un email válido.");
        if (!email.EndsWith("@amason.com", StringComparison.Ordinal))
            return Problem(statusCode: 400, detail: "Los repartidores entran con una cuenta de la empresa: nombre@amason.com.");
        if (peticion.Password.Length < LongitudMinimaPassword)
            return Problem(statusCode: 400, detail: $"La contraseña debe tener al menos {LongitudMinimaPassword} caracteres.");

        // Como en el login: nunca se guarda la contraseña, solo su hash BCrypt.
        var hash = BCrypt.Net.BCrypt.HashPassword(peticion.Password);
        var nuevo = await repartidores.CrearRepartidorAsync(nombre, apellidos, email, hash, cancellationToken);
        if (nuevo is null)
            return Problem(statusCode: 409, detail: "Ya existe una cuenta con ese email.");

        return Created($"api/admin/repartidores/{nuevo.Id}", ADto(nuevo));
    }

    // PUT api/admin/repartidores/7/activo   con un JSON: { "activo": false }
    // Dar de baja no borra al repartidor (sus rutas y entregas se conservan): solo deja de poder entrar.
    [HttpPut("repartidores/{id:int}/activo")]
    public async Task<IActionResult> CambiarActivo(
        int id, CambiarActivoRequest peticion, CancellationToken cancellationToken)
    {
        return await repartidores.CambiarActivoAsync(id, peticion.Activo, cancellationToken)
            ? NoContent()
            : Problem(statusCode: 404, detail: "No existe ese repartidor.");
    }

    private static RepartidorDto ADto(Repartidor repartidor) =>
        new(repartidor.Id, repartidor.Nombre, repartidor.Email, repartidor.Activo);

    private static bool EmailValido(string email) =>
        email.Length <= 150
        && MailAddress.TryCreate(email, out var direccion)
        && direccion.Address == email
        && direccion.Host.Contains('.');
}
