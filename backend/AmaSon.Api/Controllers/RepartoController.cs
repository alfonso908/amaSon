using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Aplicacion.Solicitudes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

/// <summary>La aplicación del repartidor. Cada acción comprueba que el paquete o la ruta son suyos y de hoy.</summary>
[ApiController]
[Route("api/reparto")]
public sealed class RepartoController(ServicioReparto reparto) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet("hoy")]
    [Permiso("reparto", NivelPermiso.Leer)]
    public Task<RepartoHoy> Hoy(CancellationToken ct) => reparto.HoyAsync(Yo, ct);

    [HttpPost("rutas/{id:int}/empezar")]
    [Accion("empezar_ruta", "ruta")]
    [Permiso("reparto", NivelPermiso.Editar)]
    public Task<ResultadoInicio> Empezar(int id, CancellationToken ct) => reparto.EmpezarAsync(id, Yo, ct);

    [HttpPost("rutas/{id:int}/terminar")]
    [Accion("terminar_ruta", "ruta")]
    [Permiso("reparto", NivelPermiso.Editar)]
    public Task<ResultadoFin> Terminar(int id, CancellationToken ct) => reparto.TerminarAsync(id, Yo, ct);

    [HttpPost("escanear")]
    [Accion("escanear_paquete", "evento_seguimiento")]
    [Permiso("reparto", NivelPermiso.Editar)]
    public Task<ResultadoEscaneo> Escanear(PeticionEscaneo p, CancellationToken ct) => reparto.EscanearAsync(p, Yo, ct);

    [HttpPost("paquetes/{id:int}/entregar")]
    [Accion("entregar_paquete", "paquete")]
    [Permiso("reparto", NivelPermiso.Editar)]
    [RequestSizeLimit(1024 * 1024)]
    public async Task<IActionResult> Entregar(int id, PeticionEntrega p, CancellationToken ct)
    {
        await reparto.EntregarAsync(id, p, Yo, ct);
        return NoContent();
    }

    [HttpPost("paquetes/{id:int}/incidencia")]
    [Accion("incidencia_paquete", "incidencia_paquete")]
    [Permiso("reparto", NivelPermiso.Editar)]
    public async Task<IActionResult> Incidencia(int id, PeticionIncidencia p, CancellationToken ct)
    {
        return Ok(new { avisado = await reparto.IncidenciaAsync(id, p, Yo, ct) });
    }

    [HttpGet("incidencias/{id:int}/foto")]
    [Permiso("paquetes", NivelPermiso.Leer)]
    [Accion("ver_justificante", "incidencia_paquete")]
    public async Task<IActionResult> Foto(int id, CancellationToken ct)
    {
        var (foto, tipo) = await reparto.FotoAsync(id, ct);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(foto, tipo);
    }

    [HttpPost("devoluciones/{id:int}/recoger")]
    [Accion("recoger_devolucion", "devolucion")]
    [Permiso("reparto", NivelPermiso.Editar)]
    public async Task<IActionResult> Recoger(int id, CancellationToken ct)
    {
        await reparto.RecogerAsync(id, Yo, ct);
        return NoContent();
    }

    [HttpPost("avisos/{id:int}/leido")]
    [Accion("leer_aviso", "alerta")]
    [Permiso("reparto", NivelPermiso.Leer)]
    public async Task<IActionResult> AvisoLeido(int id, CancellationToken ct)
    {
        await reparto.LeerAvisoAsync(id, Yo, ct);
        return NoContent();
    }
}

/// <summary>Peticiones a administración de cualquier usuario con sesión.</summary>
[ApiController]
[Route("api/solicitudes")]
[Authorize]
public sealed class SolicitudesController(ServicioSolicitudes solicitudes) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet("mias")]
    public Task<List<SolicitudVista>> Mias(CancellationToken ct) => solicitudes.MiasAsync(Yo, ct);

    [HttpPost]
    [Accion("enviar_solicitud", "solicitud")]
    public async Task<IActionResult> Crear(PeticionSolicitud p, CancellationToken ct) =>
        StatusCode(201, new { id = await solicitudes.CrearAsync(Yo, p, ct) });
}
