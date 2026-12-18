using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Correo;
using AmaSon.Aplicacion.Permisos;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

public sealed record PeticionCarpeta(string Carpeta);
public sealed record PeticionDirecciones(List<string> Direcciones);
/// <summary>Para aprobar a alguien sin cuenta de amaSón hay que darle un rol (Alta con sus datos), a la vez.</summary>
public sealed record PeticionEstadoContacto(string Estado, string? Alta = null, AmaSon.Aplicacion.Registro.PeticionRegistroCliente? Cliente = null,
    AmaSon.Aplicacion.Oficina.PeticionEmpleado? Empleado = null);
public sealed record PeticionRolContacto(string? Alta, AmaSon.Aplicacion.Registro.PeticionRegistroCliente? Cliente = null,
    AmaSon.Aplicacion.Oficina.PeticionEmpleado? Empleado = null);

/// <summary>
/// Webmail. Con "correo" (leer) se lee y se ordena el correo propio; con "correo" (editar), se escribe.
/// Cada trabajador solo llega a sus propios correos: lo comprueba el servicio con su id, nunca con lo que mande la web.
/// </summary>
[ApiController]
[Route("api/correo")]
public sealed class CorreoController(ServicioCorreo correo, ServicioDestinatarios destinatarios, ServicioRecepcion recepcion) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet("estado")]
    [Permiso("correo", NivelPermiso.Leer)]
    public Task<EstadoCorreo> Estado(CancellationToken ct) => correo.EstadoAsync(Yo, ct);

    [HttpGet("carpetas/{carpeta}")]
    [Permiso("correo", NivelPermiso.Leer)]
    public Task<List<ResumenMensaje>> Carpeta(string carpeta, CancellationToken ct) => correo.ListarAsync(Yo, carpeta, ct);

    [HttpGet("mensajes/{id:int}")]
    [Permiso("correo", NivelPermiso.Leer)]
    public Task<MensajeVista> Mensaje(int id, CancellationToken ct) => correo.LeerAsync(Yo, id, ct);

    [HttpPost("mensajes/{id:int}/no-leido")]
    [Accion("marcar_no_leido", "mensaje")]
    [Permiso("correo", NivelPermiso.Leer)]
    public async Task<IActionResult> NoLeido(int id, CancellationToken ct)
    {
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)id;
        await correo.MarcarNoLeidoAsync(Yo, id, ct);
        return NoContent();
    }

    /// <summary>Los contactos de fuera que ha pedido este trabajador.</summary>
    [HttpGet("contactos/solicitudes")]
    [Permiso("correo", NivelPermiso.Leer)]
    public Task<List<SolicitudContacto>> MisSolicitudes([FromServices] ServicioListaConfianza lista, CancellationToken ct) =>
        lista.MisSolicitudesAsync(Yo, ct);

    /// <summary>Pide que se añada un contacto a la lista de confianza (lo aprueba administración).</summary>
    [HttpPost("contactos/solicitudes")]
    [Accion("pedir_contacto", "contacto_externo")]
    [Permiso("correo", NivelPermiso.Editar)]
    public async Task<IActionResult> PedirContacto(PeticionSolicitudContacto p, [FromServices] ServicioListaConfianza lista, CancellationToken ct)
    {
        var id = await lista.SolicitarAsync(Yo, p, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)id;
        return Ok(new { id });
    }

    [HttpGet("mensajes/{id:int}/hilo")]
    [Permiso("correo", NivelPermiso.Leer)]
    public Task<List<MensajeVista>> Hilo(int id, CancellationToken ct) => correo.HiloAsync(Yo, id, ct);

    [HttpGet("pendientes/{id:int}")]
    [Permiso("correo", NivelPermiso.Leer)]
    public Task<MensajeVista> Pendiente(int id, CancellationToken ct) => correo.LeerPendienteAsync(Yo, id, ct);

    [HttpPut("mensajes/{id:int}/carpeta")]
    [Accion("mover_correo", "mensaje")]
    [Permiso("correo", NivelPermiso.Leer)]
    public async Task<IActionResult> Mover(int id, PeticionCarpeta p, CancellationToken ct)
    {
        await correo.MoverAsync(Yo, id, p.Carpeta, ct);
        return NoContent();
    }

    /// <summary>Clasifica direcciones mientras se escribe: Pertenece, En la lista o No pertenece.</summary>
    [HttpPost("destinatarios/comprobar")]
    [SinCajaNegra]
    [Permiso("correo", NivelPermiso.Editar)]
    public Task<List<DestinatarioComprobado>> Comprobar(PeticionDirecciones p, CancellationToken ct) =>
        destinatarios.ComprobarAsync(Yo, p.Direcciones.Take(100), ct);

    [HttpGet("destinatarios")]
    [Permiso("correo", NivelPermiso.Editar)]
    public Task<List<DestinatarioComprobado>> Sugerir([FromQuery] string q, CancellationToken ct) => destinatarios.SugerirAsync(Yo, q ?? "", ct);

    [HttpPost("enviar")]
    [Accion("enviar_correo", "mensaje")]
    [Permiso("correo", NivelPermiso.Editar)]
    public async Task<IActionResult> Enviar(PeticionCorreo p, CancellationToken ct) =>
        Ok(new { id = await correo.EnviarAsync(Yo, null, p, ct) });

    [HttpPost("borradores")]
    [Accion("guardar_borrador", "mensaje")]
    [Permiso("correo", NivelPermiso.Editar)]
    public Task<BorradorGuardado> NuevoBorrador(PeticionCorreo p, CancellationToken ct) => correo.GuardarBorradorAsync(Yo, null, p, ct);

    [HttpPut("borradores/{id:int}")]
    [Accion("guardar_borrador", "mensaje")]
    [Permiso("correo", NivelPermiso.Editar)]
    public Task<BorradorGuardado> GuardarBorrador(int id, PeticionCorreo p, CancellationToken ct) => correo.GuardarBorradorAsync(Yo, id, p, ct);

    [HttpPost("borradores/{id:int}/enviar")]
    [Accion("enviar_correo", "mensaje")]
    [Permiso("correo", NivelPermiso.Editar)]
    public async Task<IActionResult> EnviarBorrador(int id, PeticionCorreo p, CancellationToken ct) =>
        Ok(new { id = await correo.EnviarAsync(Yo, id, p, ct) });

    [HttpDelete("borradores/{id:int}")]
    [Accion("borrar_borrador", "mensaje")]
    [Permiso("correo", NivelPermiso.Editar)]
    public async Task<IActionResult> BorrarBorrador(int id, CancellationToken ct)
    {
        await correo.BorrarBorradorAsync(Yo, id, ct);
        return NoContent();
    }

    [HttpPost("borradores/{id:int}/adjuntos")]
    [Accion("adjuntar", "mensaje")]
    [Permiso("correo", NivelPermiso.Editar)]
    [RequestSizeLimit(ServicioCorreo.MaxBytesAdjunto + 1024 * 1024)]
    public async Task<AdjuntoVista> Adjuntar(int id, IFormFile? fichero, CancellationToken ct)
    {
        if (fichero is null) throw new ExcepcionNegocio(400, "Elige un fichero de hasta 10 MB.");
        await using var contenido = fichero.OpenReadStream();
        return await correo.AdjuntarAsync(Yo, id, fichero.FileName, fichero.Length, contenido, ct);
    }

    [HttpDelete("borradores/{id:int}/adjuntos/{idAdjunto:int}")]
    [Accion("quitar_adjunto", "mensaje")]
    [Permiso("correo", NivelPermiso.Editar)]
    public async Task<IActionResult> QuitarAdjunto(int id, int idAdjunto, CancellationToken ct)
    {
        await correo.QuitarAdjuntoAsync(Yo, id, idAdjunto, ct);
        return NoContent();
    }

    /// <summary>Siempre como descarga: un adjunto nunca se abre dentro de la página.</summary>
    [HttpGet("adjuntos/{id:int}")]
    [Accion("descargar_adjunto", "adjunto")]
    [Permiso("correo", NivelPermiso.Leer)]
    public async Task<IActionResult> Adjunto(int id, CancellationToken ct)
    {
        var (nombre, contenido) = await correo.AdjuntoAsync(Yo, id, ct);
        return File(contenido, "application/octet-stream", nombre);
    }

    /// <summary>Guarda en Archivos el adjunto de un correo propio. Los de remitentes sin aprobar no se pueden guardar.</summary>
    [HttpPost("adjuntos/{id:int}/archivar")]
    [Accion("archivar_adjunto", "documento")]
    [Permiso("correo", NivelPermiso.Leer)]
    [Permiso("documentos", NivelPermiso.Editar)]
    public async Task<Creado> Archivar(int id, AmaSon.Aplicacion.Oficina.PeticionArchivar p, [FromServices] AmaSon.Aplicacion.Oficina.ServicioDocumentos documentos, CancellationToken ct)
    {
        var (nombre, contenido) = await correo.AdjuntoAsync(Yo, id, ct, entregado: true);
        var idDocumento = await documentos.GuardarCopiaAsync(Yo, nombre, p.Departamento, p.Carpeta, contenido, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)idDocumento;
        return new Creado(idDocumento);
    }

    /// <summary>Revisa ahora la cuenta propia, sin esperar a la revisión de cada minuto.</summary>
    [HttpPost("revisar")]
    [Accion("revisar_correo", "cuenta_correo")]
    [Permiso("correo", NivelPermiso.Leer)]
    public async Task<IActionResult> Revisar(CancellationToken ct) => Ok(new { nuevos = await recepcion.RevisarAsync(ct) });
}

[ApiController]
[Route("api/lista-confianza")]
public sealed class ListaConfianzaController(ServicioListaConfianza lista) : ControllerBase
{
    [HttpGet]
    [Permiso("lista_confianza", NivelPermiso.Leer)]
    public Task<List<ContactoVista>> Listar([FromQuery] string? estado, CancellationToken ct) => lista.ListarAsync(estado, ct);

    [HttpPut("{id:int}/estado")]
    [Accion("cambiar_contacto", "contacto_externo")]
    [Permiso("lista_confianza", NivelPermiso.Editar)]
    public async Task<IActionResult> CambiarEstado(int id, PeticionEstadoContacto p, CancellationToken ct)
    {
        await lista.CambiarEstadoAsync(id, p.Estado, User.IdUsuario()!.Value, ct, new AltaContacto(p.Alta, p.Cliente, p.Empleado));
        return NoContent();
    }

    /// <summary>Da un rol (cliente o empleado) a un contacto aprobado que aún no tiene cuenta.</summary>
    [HttpPost("{id:int}/rol")]
    [Accion("rol_contacto", "contacto_externo")]
    [Permiso("lista_confianza", NivelPermiso.Editar)]
    public async Task<IActionResult> DarRol(int id, PeticionRolContacto p, CancellationToken ct)
    {
        await lista.DarRolAsync(id, new AltaContacto(p.Alta, p.Cliente, p.Empleado), User.IdUsuario()!.Value, ct);
        return NoContent();
    }

    [HttpPost]
    [Accion("anadir_contacto", "contacto_externo")]
    [Permiso("lista_confianza", NivelPermiso.Editar)]
    public async Task<IActionResult> Anadir(PeticionContacto p, CancellationToken ct) =>
        Ok(await lista.AnadirAsync(p, User.IdUsuario()!.Value, ct));

    [HttpGet("roles")]
    [Permiso("lista_confianza", NivelPermiso.Editar)]
    public Task<List<AmaSon.Aplicacion.Oficina.RolOpcion>> Roles(CancellationToken ct) => lista.RolesAsync(ct);

    [HttpGet("trabajadores")]
    [Permiso("lista_confianza", NivelPermiso.Leer)]
    public Task<List<TrabajadorCorreo>> Trabajadores(CancellationToken ct) => lista.TrabajadoresAsync(ct);

    [HttpPost("retenidos/{id:int}/descartar")]
    [Accion("descartar_retenido", "mensaje_retenido")]
    [Permiso("lista_confianza", NivelPermiso.Editar)]
    public async Task<IActionResult> Descartar(int id, CancellationToken ct)
    {
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)id;
        await lista.DescartarAsync(id, ct);
        return NoContent();
    }

    [HttpPost("retenidos/{id:int}/entregar")]
    [Accion("entregar_retenido", "mensaje_retenido")]
    [Permiso("lista_confianza", NivelPermiso.Editar)]
    public async Task<IActionResult> Entregar(int id, PeticionEntregar p, CancellationToken ct)
    {
        await lista.EntregarAsync(id, p.IdUsuario, ct);
        return NoContent();
    }
}

public sealed record PeticionEntregar(int IdUsuario);
