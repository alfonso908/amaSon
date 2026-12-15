using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Aplicacion.Reclamaciones;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

[ApiController]
[Route("api/reclamaciones")]
public sealed class ReclamacionesController(ServicioReclamaciones reclamaciones) : ControllerBase
{
    [HttpGet]
    [Permiso("reclamaciones", NivelPermiso.Leer)]
    public Task<List<ReclamacionVista>> Listar([FromQuery] string? buscar, CancellationToken ct) => reclamaciones.ListarAsync(buscar, ct);

    [HttpPost]
    [Permiso("reclamaciones", NivelPermiso.Editar)]
    [Accion("registrar_reclamacion", "reclamacion")]
    public async Task<IActionResult> Registrar(PeticionReclamacion peticion, CancellationToken ct)
    {
        var creada = await reclamaciones.RegistrarAsync(peticion, User.IdUsuario()!.Value, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)creada.Id;
        return StatusCode(201, creada);
    }

    /// <summary>Como los adjuntos: se descarga siempre, nunca se abre en el navegador.</summary>
    [HttpGet("{id:int}/documento")]
    [Permiso("reclamaciones", NivelPermiso.Leer)]
    [Accion("ver_documento", "documento")]
    public async Task<IActionResult> Documento(int id, CancellationToken ct)
    {
        var d = await reclamaciones.DocumentoAsync(id, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)d.Id;   // en la caja negra cuenta como acceso al documento
        return PhysicalFile(d.Ruta, "application/octet-stream", d.Nombre);
    }

    [HttpGet("departamentos")]
    [Permiso("reclamaciones", NivelPermiso.Editar)]
    public Task<List<DepartamentoOpcion>> Departamentos(CancellationToken ct) => reclamaciones.DepartamentosAsync(ct);

    [HttpGet("clientes")]
    [Permiso("reclamaciones", NivelPermiso.Editar)]
    public Task<List<ClienteEncontrado>> Clientes([FromQuery] string? buscar, CancellationToken ct) => reclamaciones.BuscarClientesAsync(buscar, ct);

    [HttpGet("clientes/{id:int}/referencias")]
    [Permiso("reclamaciones", NivelPermiso.Editar)]
    public Task<List<ReferenciaCliente>> Referencias(int id, CancellationToken ct) => reclamaciones.ReferenciasAsync(id, ct);
}
