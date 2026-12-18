using System.ComponentModel.DataAnnotations;
using Amason.Api.Correo;
using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Controllers;

// Panel de administración: correos de fuera retenidos. Es lo ÚNICO del correo externo que ve
// administración (los correos entregados a un empleado solo los ve él).
//   - Remitente no aprobado: se resuelve en /api/admin/contactos (aprobar entrega sus retenidos,
//     rechazar los descarta).
//   - Sin etiqueta válida: administración elige a quién entregarlo (con el remitente ya aprobado).
[ApiController]
[Route("api/admin/retenidos")]
[Authorize(Roles = nameof(Rol.JefeAdministracion))]
public class AdminRetenidosController(AmasonDbContext db, Retenidos retenidos) : ControllerBase
{
    // ?estado=Retenido (por defecto) | Entregado | Descartado   ?sinDestinatario=true: los que reparte administración
    [HttpGet]
    public async Task<ActionResult<PaginaDto<RetenidoDto>>> Listar(
        [FromQuery] EstadoRetenido estado = EstadoRetenido.Retenido, [FromQuery] bool? sinDestinatario = null,
        [FromQuery] int pagina = 1, [FromQuery] int tamano = 20)
    {
        if (pagina < 1) return this.Invalido(nameof(pagina), "La página empieza en 1.");
        if (tamano is < 1 or > 100) return this.Invalido(nameof(tamano), "El tamaño de página va de 1 a 100.");

        var consulta = db.MensajesRetenidos.Where(r => r.Estado == estado);
        if (sinDestinatario is not null)
            consulta = consulta.Where(r => (r.DestinatarioId == null) == sinDestinatario);

        var total = await consulta.CountAsync();
        var lista = await Consulta(consulta)
            .OrderByDescending(r => r.FechaRecepcion).ThenByDescending(r => r.Id)
            .Skip((pagina - 1) * tamano).Take(tamano).ToListAsync();
        return new PaginaDto<RetenidoDto>(total, pagina, tamano, lista.Select(RetenidoDto.Desde).ToList());
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<RetenidoDetalleDto>> Obtener(int id)
    {
        var retenido = await Consulta(db.MensajesRetenidos).FirstOrDefaultAsync(r => r.Id == id);
        return retenido is null ? NotFound() : RetenidoDetalleDto.Desde(retenido);
    }

    // Entregar a un empleado (los que llegaron sin etiqueta válida). El remitente no puede estar
    // rechazado y el empleado tiene que poder recibir correo de fuera.
    [HttpPost("{id:int}/entregar")]
    public async Task<ActionResult<RetenidoDto>> Entregar(int id, EntregarRetenidoDto dto)
    {
        var retenido = await db.MensajesRetenidos.Include(r => r.ContactoExterno).FirstOrDefaultAsync(r => r.Id == id);
        if (retenido is null) return NotFound();
        if (retenido.Estado != EstadoRetenido.Retenido)
            return this.Conflicto($"Ese correo ya está {retenido.Estado.ToString().ToLowerInvariant()}.");
        // Para recibir no hace falta que el remitente esté aprobado; solo se bloquea si está rechazado
        if (retenido.ContactoExterno!.Estado == EstadoContacto.Rechazado)
            return this.Conflicto($"El remitente está rechazado en la lista de confianza (contacto {retenido.ContactoExternoId}). " +
                                  "Si quieres entregarlo, apruébalo primero.");

        var empleado = await db.Usuarios.FindAsync(dto.UsuarioId);
        if (!CorreoExterno.PuedeUsarlo(empleado))
            return this.Invalido(nameof(dto.UsuarioId), "Ese empleado no puede recibir correo externo.");

        retenidos.Entregar(retenido, retenido.ContactoExterno, empleado!);
        await db.SaveChangesAsync();
        return RetenidoDto.Desde(await Consulta(db.MensajesRetenidos).FirstAsync(r => r.Id == id));
    }

    // Tirarlo (spam, publicidad...). No se borra: queda como descartado.
    [HttpPost("{id:int}/descartar")]
    public async Task<ActionResult<RetenidoDto>> Descartar(int id)
    {
        var retenido = await db.MensajesRetenidos.FindAsync(id);
        if (retenido is null) return NotFound();
        if (retenido.Estado != EstadoRetenido.Retenido)
            return this.Conflicto($"Ese correo ya está {retenido.Estado.ToString().ToLowerInvariant()}.");

        retenido.Estado = EstadoRetenido.Descartado;
        await db.SaveChangesAsync();
        return RetenidoDto.Desde(await Consulta(db.MensajesRetenidos).FirstAsync(r => r.Id == id));
    }

    private static IQueryable<MensajeRetenido> Consulta(IQueryable<MensajeRetenido> consulta) => consulta
        .AsNoTracking()
        .Include(r => r.ContactoExterno)
        .Include(r => r.Destinatario);
}

public record EntregarRetenidoDto([Required] int UsuarioId);

public record RetenidoDto(
    int Id,
    string De,                 // dirección del remitente
    string? NombreRemitente,
    int ContactoId,            // para aprobarlo o rechazarlo en /api/admin/contactos
    EstadoContacto EstadoContacto,
    string DireccionPara,      // a qué dirección escribió (amason.empresa+juan@gmail.com)
    PersonaDto? Destinatario,  // a quién iba (null: sin etiqueta válida, lo reparte administración)
    string Asunto,
    string Extracto,
    DateTime Fecha,
    EstadoRetenido Estado,
    int? MensajeId)
{
    public static RetenidoDto Desde(MensajeRetenido r) => new(
        r.Id, r.RemitenteEmail, r.ContactoExterno?.Nombre, r.ContactoExternoId,
        r.ContactoExterno?.Estado ?? EstadoContacto.Pendiente, r.DireccionPara, PersonaDto.Desde(r.Destinatario),
        r.Asunto, MensajeResumenDto.Extraer(r.Cuerpo), r.FechaRecepcion, r.Estado, r.MensajeId);
}

public record RetenidoDetalleDto(RetenidoDto Resumen, string Cuerpo)
{
    public static RetenidoDetalleDto Desde(MensajeRetenido r) => new(RetenidoDto.Desde(r), r.Cuerpo);
}
