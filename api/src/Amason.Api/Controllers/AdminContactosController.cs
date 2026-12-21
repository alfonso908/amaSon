using System.ComponentModel.DataAnnotations;
using Amason.Api.Auth;
using Amason.Api.Correo;
using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Controllers;

// Panel de administración: lista de confianza (con quién se puede escribir fuera de la empresa).
// Solo el jefe de administración. Los contactos no se borran: se rechazan o se revocan.
[ApiController]
[Route("api/admin/contactos")]
[Authorize(Roles = nameof(Rol.JefeAdministracion))]
public class AdminContactosController(AmasonDbContext db, ListaConfianza lista) : ControllerBase
{
    // Filtros opcionales: ?estado=Pendiente|Aprobado|Rechazado|Revocado  ?origen=SolicitudEmpleado|...
    [HttpGet]
    public async Task<List<ContactoDto>> Listar([FromQuery] EstadoContacto? estado, [FromQuery] OrigenContacto? origen)
    {
        var consulta = Consulta();
        if (estado is not null) consulta = consulta.Where(c => c.Estado == estado);
        if (origen is not null) consulta = consulta.Where(c => c.Origen == origen);

        var contactos = await consulta.OrderByDescending(c => c.FechaSolicitud).ToListAsync();
        return contactos.Select(ContactoDto.Desde).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ContactoDto>> Obtener(int id)
    {
        var contacto = await Consulta().FirstOrDefaultAsync(c => c.Id == id);
        return contacto is null ? NotFound() : ContactoDto.Desde(contacto);
    }

    // Administración añade un contacto directamente: queda aprobado.
    [HttpPost]
    public async Task<ActionResult<ContactoDto>> Anadir(AnadirContactoDto dto)
    {
        var problema = lista.ProblemaConEmail(dto.Email);
        if (problema is not null)
            return this.Invalido(nameof(dto.Email), problema);

        var existente = await lista.BuscarAsync(dto.Email);
        if (existente is not null)
            return this.Conflicto($"Ese contacto {ListaConfianza.DescribirEstado(existente.Estado)} (id {existente.Id}). Cámbialo desde la lista.");

        var contacto = new ContactoExterno
        {
            Email = dto.Email.Trim().ToLowerInvariant(),
            EmailNormalizado = NormalizadorEmail.Normalizar(dto.Email),
            Nombre = string.IsNullOrWhiteSpace(dto.Nombre) ? null : dto.Nombre.Trim(),
            Origen = OrigenContacto.Manual,
            Estado = EstadoContacto.Aprobado,
            ResueltoPorId = ClaimsUsuario.IdUsuario(User),
            FechaResolucion = DateTime.UtcNow
        };
        db.ContactosExternos.Add(contacto);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(Obtener), new { id = contacto.Id }, ContactoDto.Desde(contacto));
    }

    [HttpPost("{id:int}/aprobar")]
    public Task<ActionResult<ContactoDto>> Aprobar(int id) => CambiarEstadoAsync(id, EstadoContacto.Aprobado);

    [HttpPost("{id:int}/rechazar")]
    public Task<ActionResult<ContactoDto>> Rechazar(int id) => CambiarEstadoAsync(id, EstadoContacto.Rechazado);

    // Quitar la confianza a un contacto aprobado: desde ese momento no se le puede escribir
    // y lo que envíe se retiene (paso 5).
    [HttpPost("{id:int}/revocar")]
    public Task<ActionResult<ContactoDto>> Revocar(int id) => CambiarEstadoAsync(id, EstadoContacto.Revocado);

    private async Task<ActionResult<ContactoDto>> CambiarEstadoAsync(int id, EstadoContacto nuevo)
    {
        var contacto = await db.ContactosExternos.FindAsync(id);
        if (contacto is null) return NotFound();

        var anterior = contacto.Estado;
        if (!await lista.CambiarEstadoAsync(contacto, nuevo, ClaimsUsuario.IdUsuario(User)!.Value))
            return this.Conflicto(nuevo switch
            {
                EstadoContacto.Rechazado when anterior == EstadoContacto.Aprobado =>
                    "Un contacto aprobado no se rechaza: se revoca.",
                EstadoContacto.Revocado => "Solo se puede revocar un contacto aprobado.",
                _ => $"El contacto ya está {anterior.ToString().ToLowerInvariant()}."
            });

        return ContactoDto.Desde((await Consulta().FirstAsync(c => c.Id == id)));
    }

    private IQueryable<ContactoExterno> Consulta() => db.ContactosExternos.AsNoTracking()
        .Include(c => c.SolicitadoPor)
        .Include(c => c.ResueltoPor);
}

public record AnadirContactoDto(
    [Required, StringLength(150)] string Email,
    [StringLength(150)] string? Nombre);

// Datos mínimos de una persona para mostrar en el panel (nunca la entidad Usuario).
public record PersonaDto(int Id, string Nombre, string Email)
{
    public static PersonaDto? Desde(Usuario? u) => u is null ? null : new(u.Id, u.Nombre, u.Email ?? "");
}

public record ContactoDto(
    int Id,
    string Email,
    string? Nombre,
    EstadoContacto Estado,
    OrigenContacto Origen,
    PersonaDto? SolicitadoPor,
    string? Motivo,
    DateTime FechaSolicitud,
    PersonaDto? ResueltoPor,
    DateTime? FechaResolucion)
{
    public static ContactoDto Desde(ContactoExterno c) => new(
        c.Id, c.Email, c.Nombre, c.Estado, c.Origen, PersonaDto.Desde(c.SolicitadoPor), c.Motivo,
        c.FechaSolicitud, PersonaDto.Desde(c.ResueltoPor), c.FechaResolucion);
}
