using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Oficina;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Aplicacion.Solicitudes;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

public sealed record PeticionEliminar(bool Eliminado = true);

public sealed record PeticionNombreDocumento(string? Nombre);
public sealed record PeticionActivo(bool Activo);

/// <summary>Archivo de documentos por departamento. Cada apertura queda en la caja negra con tabla_afectada = 'documento'.</summary>
[ApiController]
[Route("api/documentos")]
public sealed class DocumentosController(ServicioDocumentos documentos) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet]
    [Permiso("documentos")]
    public Task<DocumentosDe> Listar([FromQuery] FiltroDocumentos filtro, CancellationToken ct) => documentos.ListarAsync(Yo, filtro, ct);

    /// <summary>En qué carpeta se guarda solo cada tipo de archivo que genera la aplicación.</summary>
    [HttpGet("destinos")]
    [Permiso("documentos")]
    public Task<List<DestinoArchivo>> Destinos([FromServices] ServicioArchivado archivado, CancellationToken ct) => archivado.DestinosAsync(ct);

    [HttpPut("destinos/{clase}")]
    [Permiso("documentos", NivelPermiso.Total)]
    [Accion("cambiar_destino_archivos", "configuracion")]
    public async Task<IActionResult> GuardarDestino(string clase, PeticionArchivar p, [FromServices] ServicioArchivado archivado, CancellationToken ct)
    {
        await archivado.GuardarDestinoAsync(Yo, clase, p, ct);
        return NoContent();
    }

    [HttpGet("{id:int}/permisos")]
    [Permiso("documentos", NivelPermiso.Editar)]
    public Task<PermisosDeDocumento> Permisos(int id, CancellationToken ct) => documentos.PermisosAsync(Yo, id, ct);

    [HttpPut("{id:int}/permisos")]
    [Permiso("documentos", NivelPermiso.Editar)]
    [Accion("compartir_documento", "documento")]
    public async Task<IActionResult> Compartir(int id, PeticionCompartir p, CancellationToken ct)
    {
        await documentos.CompartirAsync(Yo, id, p, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}/permisos/{idPermiso:int}")]
    [Permiso("documentos", NivelPermiso.Editar)]
    [Accion("dejar_de_compartir_documento", "documento")]
    public async Task<IActionResult> DejarDeCompartir(int id, int idPermiso, CancellationToken ct)
    {
        await documentos.DejarDeCompartirAsync(Yo, id, idPermiso, ct);
        return NoContent();
    }

    [HttpPost("carpetas")]
    [Permiso("documentos", NivelPermiso.Editar)]
    [Accion("crear_carpeta", "documento")]
    public async Task<IActionResult> CrearCarpeta(PeticionCarpetaArchivos p, CancellationToken ct)
    {
        await documentos.CrearCarpetaAsync(Yo, p, ct);
        return StatusCode(201);
    }

    [HttpPut("carpetas")]
    [Permiso("documentos", NivelPermiso.Editar)]
    [Accion("renombrar_carpeta", "documento")]
    public async Task<IActionResult> RenombrarCarpeta(PeticionCarpetaArchivos p, CancellationToken ct)
    {
        await documentos.RenombrarCarpetaAsync(Yo, p, ct);
        return NoContent();
    }

    [HttpDelete("carpetas")]
    [Permiso("documentos", NivelPermiso.Editar)]
    [Accion("borrar_carpeta", "documento")]
    public async Task<IActionResult> BorrarCarpeta([FromQuery] int? departamento, [FromQuery] string? carpeta, CancellationToken ct)
    {
        await documentos.BorrarCarpetaAsync(Yo, departamento, carpeta, ct);
        return NoContent();
    }

    [HttpPut("{id:int}/carpeta")]
    [Permiso("documentos", NivelPermiso.Editar)]
    [Accion("mover_documento", "documento")]
    public async Task<IActionResult> Mover(int id, PeticionMover p, CancellationToken ct)
    {
        await documentos.MoverAsync(Yo, id, p, ct);
        return NoContent();
    }

    [HttpPost]
    [Permiso("documentos", NivelPermiso.Editar)]
    [Accion("subir_documento", "documento")]
    [RequestSizeLimit(ServicioDocumentos.TamanoMaximo + 64 * 1024)]
    public async Task<IActionResult> Subir([FromForm] string? nombre, [FromForm] string? tipo, [FromForm] int? departamento, [FromForm] string? carpeta,
        IFormFile? fichero, CancellationToken ct)
    {
        if (fichero is null) throw new ExcepcionNegocio(400, "Elige un fichero de hasta 10 MB.");
        await using var contenido = fichero.OpenReadStream();
        var id = await documentos.SubirAsync(Yo, nombre, tipo, departamento, contenido, fichero.FileName, fichero.Length, ct, carpeta);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)id;
        return StatusCode(201, new Creado(id));
    }

    [HttpPost("{id:int}/version")]
    [Permiso("documentos", NivelPermiso.Editar)]
    [Accion("nueva_version_documento", "documento")]
    [RequestSizeLimit(ServicioDocumentos.TamanoMaximo + 64 * 1024)]
    public async Task<IActionResult> Version(int id, IFormFile? fichero, CancellationToken ct)
    {
        if (fichero is null) throw new ExcepcionNegocio(400, "Elige un fichero de hasta 10 MB.");
        await using var contenido = fichero.OpenReadStream();
        return Ok(new { version = await documentos.NuevaVersionAsync(Yo, id, contenido, fichero.FileName, fichero.Length, ct) });
    }

    [HttpPost("{id:int}/versiones/{version:int}/recuperar")]
    [Permiso("documentos", NivelPermiso.Editar)]
    [Accion("recuperar_version_documento", "documento")]
    public async Task<IActionResult> RecuperarVersion(int id, int version, CancellationToken ct) =>
        Ok(new { version = await documentos.RecuperarVersionAsync(Yo, id, version, ct) });

    [HttpPut("{id:int}/nombre")]
    [Permiso("documentos", NivelPermiso.Editar)]
    [Accion("renombrar_documento", "documento")]
    public async Task<IActionResult> Renombrar(int id, PeticionNombreDocumento p, CancellationToken ct)
    {
        await documentos.RenombrarAsync(Yo, id, p.Nombre, ct);
        return NoContent();
    }

    [HttpPut("{id:int}/eliminado")]
    [Permiso("documentos", NivelPermiso.Editar)]   // el servicio comprueba que es suyo, o que tiene el nivel total
    [Accion("eliminar_documento", "documento")]
    public async Task<IActionResult> Eliminar(int id, PeticionEliminar p, CancellationToken ct)
    {
        await documentos.EliminarAsync(Yo, id, p.Eliminado, ct);
        return NoContent();
    }

    /// <summary>Como los adjuntos: se descarga siempre, nunca se abre en el navegador.</summary>
    [HttpGet("{id:int}/fichero")]
    [Permiso("documentos")]
    [Accion("ver_documento", "documento")]
    public async Task<IActionResult> Fichero(int id, [FromQuery] int? version, CancellationToken ct)
    {
        var f = await documentos.FicheroAsync(Yo, id, version, ct);
        return File(f.Contenido, "application/octet-stream", f.Nombre);
    }

    [HttpGet("{id:int}/versiones")]
    [Permiso("documentos")]
    public Task<List<VersionDocumento>> Versiones(int id, CancellationToken ct) => documentos.VersionesAsync(Yo, id, ct);

    [HttpGet("{id:int}/accesos")]
    [Permiso("documentos")]
    public Task<List<AccesoDocumento>> Accesos(int id, CancellationToken ct) => documentos.AccesosAsync(Yo, id, ct);
}

[ApiController]
[Route("api/informes")]
public sealed class InformesController(ServicioInformes informes, ServicioArchivado archivado) : ControllerBase
{
    [HttpGet]
    [Permiso("informes")]
    public Task<List<InformeVista>> Listar(CancellationToken ct) => informes.ListarAsync(ct);

    [HttpGet("{id:int}")]
    [Permiso("informes")]
    public Task<InformeDetalle> Detalle(int id, CancellationToken ct) => informes.DetalleAsync(id, ct);

    [HttpPost]
    [Permiso("informes", NivelPermiso.Editar)]
    [Accion("generar_informe", "informe")]
    public async Task<IActionResult> Generar(PeticionInforme p, CancellationToken ct)
    {
        var id = await informes.GenerarAsync(User.IdUsuario()!.Value, p, ct);
        var (csv, nombre) = await informes.CsvAsync(id, ct);
        await archivado.GuardarAsync(User.IdUsuario()!.Value, "informe", Path.GetFileNameWithoutExtension(nombre), csv, nombre, CancellationToken.None);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)id;
        return StatusCode(201, new Creado(id));
    }

    [HttpGet("{id:int}/csv")]
    [Permiso("informes")]
    [Accion("exportar_informe", "informe")]
    public async Task<IActionResult> Csv(int id, CancellationToken ct)
    {
        var (datos, nombre) = await informes.CsvAsync(id, ct);
        Response.Headers[ClavesContexto.CabeceraGuardado] = await archivado.AlDescargarAsync(User.IdUsuario()!.Value, "informe", datos, nombre, CancellationToken.None) ? "si" : "no";
        return File(datos, "text/csv; charset=utf-8", nombre);
    }
}

/// <summary>Bandeja de solicitudes de la oficina.</summary>
[ApiController]
[Route("api/bandeja-solicitudes")]
public sealed class BandejaSolicitudesController(ServicioSolicitudes solicitudes) : ControllerBase
{
    [HttpGet]
    [Permiso("solicitudes")]
    public Task<List<SolicitudBandeja>> Listar([FromQuery] string? etiqueta, [FromQuery] string? estado, CancellationToken ct) =>
        solicitudes.BandejaAsync(etiqueta, estado, ct);

    [HttpPost("{id:int}/en-curso")]
    [Permiso("solicitudes", NivelPermiso.Editar)]
    [Accion("solicitud_en_curso", "solicitud")]
    public async Task<IActionResult> EnCurso(int id, CancellationToken ct)
    {
        await solicitudes.EnCursoAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/responder")]
    [Permiso("solicitudes", NivelPermiso.Editar)]
    [Accion("responder_solicitud", "solicitud")]
    public async Task<IActionResult> Responder(int id, PeticionRespuesta p, CancellationToken ct)
    {
        await solicitudes.ResponderAsync(User.IdUsuario()!.Value, id, p, ct);
        return NoContent();
    }
}

/// <summary>Trabajadores, su cuenta y sus permisos.</summary>
[ApiController]
[Route("api/empleados")]
public sealed class EmpleadosController(ServicioEmpleados empleados) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet]
    [Permiso("empleados")]
    public Task<List<EmpleadoVista>> Listar([FromQuery] string? buscar, CancellationToken ct) => empleados.ListarAsync(buscar, ct);

    [HttpGet("roles")]
    [Permiso("empleados")]
    public Task<List<RolOpcion>> Roles(CancellationToken ct) => empleados.RolesAsync(ct);

    [HttpGet("departamentos")]
    [Permiso("empleados")]
    public Task<List<DepartamentoOpcionOficina>> Departamentos(CancellationToken ct) => empleados.DepartamentosAsync(ct);

    [HttpGet("permisos")]
    [Permiso("empleados")]
    public Task<List<PermisoEmpleado>> CatalogoPermisos(CancellationToken ct) => empleados.CatalogoPermisosAsync(ct);

    /// <summary>Un rol propio: su departamento y los permisos que se copian a quien lo tenga.</summary>
    [HttpPost("roles")]
    [Permiso("empleados", NivelPermiso.Total)]
    [Accion("crear_rol", "rol")]
    public async Task<IActionResult> CrearRol(PeticionRol p, CancellationToken ct)
    {
        var id = await empleados.CrearRolAsync(p, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)id;
        return StatusCode(201, new Creado(id));
    }

    [HttpDelete("roles/{id:int}")]
    [Permiso("empleados", NivelPermiso.Total)]
    [Accion("borrar_rol", "rol")]
    public async Task<IActionResult> BorrarRol(int id, CancellationToken ct)
    {
        await empleados.BorrarRolAsync(id, ct);
        return NoContent();
    }

    [HttpGet("{id:int}")]
    [Permiso("empleados")]
    public Task<EmpleadoFicha> Ficha(int id, CancellationToken ct) => empleados.FichaAsync(id, ct);

    [HttpPost]
    [Permiso("empleados", NivelPermiso.Editar)]
    [Accion("alta_empleado", "usuario")]
    public async Task<IActionResult> Crear(PeticionEmpleado p, CancellationToken ct)
    {
        var id = await empleados.CrearAsync(Yo, p, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)id;
        return StatusCode(201, new Creado(id));
    }

    [HttpPut("{id:int}")]
    [Permiso("empleados", NivelPermiso.Editar)]
    [Accion("modificar_empleado", "usuario")]
    public async Task<IActionResult> Editar(int id, DatosEmpleado p, CancellationToken ct)
    {
        await empleados.EditarAsync(id, p, ct);
        return NoContent();
    }

    [HttpPut("{id:int}/permisos")]
    [Permiso("empleados", NivelPermiso.Editar)]
    [Accion("cambiar_permisos", "usuario_permiso")]
    public async Task<IActionResult> Permisos(int id, PeticionPermisos p, CancellationToken ct)
    {
        await empleados.GuardarPermisosAsync(Yo, id, p, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/permisos/plantilla")]
    [Permiso("empleados", NivelPermiso.Editar)]
    [Accion("copiar_permisos_rol", "usuario_permiso")]
    public async Task<IActionResult> Plantilla(int id, CancellationToken ct)
    {
        await empleados.CopiarPlantillaAsync(Yo, id, ct);
        return NoContent();
    }

    [HttpPut("{id:int}/activo")]
    [Permiso("empleados", NivelPermiso.Total)]
    [Accion("activar_empleado", "usuario")]
    public async Task<IActionResult> Activo(int id, PeticionActivo p, CancellationToken ct)
    {
        await empleados.ActivarAsync(Yo, id, p.Activo, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/desbloquear")]
    [Permiso("empleados", NivelPermiso.Editar)]
    [Accion("desbloquear_empleado", "usuario")]
    public async Task<IActionResult> Desbloquear(int id, CancellationToken ct)
    {
        await empleados.DesbloquearAsync(Yo, id, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/password")]
    [Permiso("empleados", NivelPermiso.Editar)]
    [Accion("password_provisional", "usuario")]
    public async Task<IActionResult> Password(int id, PeticionPassword p, CancellationToken ct)
    {
        await empleados.PasswordProvisionalAsync(Yo, id, p, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/ajustes")]
public sealed class AjustesController(ServicioAjustes ajustes) : ControllerBase
{
    [HttpGet]
    [Permiso("ajustes")]
    public Task<Ajustes> Leer(CancellationToken ct) => ajustes.LeerAsync(ct);

    [HttpPut("{clave}")]
    [Permiso("ajustes", NivelPermiso.Editar)]
    [Accion("cambiar_ajuste", "configuracion")]
    public async Task<IActionResult> Guardar(string clave, PeticionAjuste p, CancellationToken ct)
    {
        await ajustes.GuardarAsync(User.IdUsuario()!.Value, clave, p, ct);
        return NoContent();
    }

    [HttpPut("tarifas/{id:int}")]
    [Permiso("ajustes", NivelPermiso.Editar)]
    [Accion("cambiar_tarifa", "tarifa")]
    public async Task<IActionResult> Tarifa(int id, PeticionTarifa p, CancellationToken ct)
    {
        await ajustes.GuardarTarifaAsync(id, p, ct);
        return NoContent();
    }
}
