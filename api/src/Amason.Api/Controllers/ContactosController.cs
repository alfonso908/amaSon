using System.ComponentModel.DataAnnotations;
using Amason.Api.Auth;
using Amason.Api.Correo;
using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Controllers;

// Lista de confianza vista por un empleado que puede escribir fuera (PuedeEnviarExterno):
// a quién puede escribir y pedir a administración que añada a alguien.
// El resto de cuentas (sin permiso externo, puntos de recogida) reciben 403.
[ApiController]
[Route("api/contactos")]
[Authorize]
public class ContactosController(AmasonDbContext db, ListaConfianza lista) : ControllerBase
{
    // Contactos aprobados, para el autocompletado del campo "Para" del correo externo.
    // ?buscar=texto filtra por correo o nombre.
    [HttpGet]
    public async Task<ActionResult<List<ContactoAprobadoDto>>> Aprobados([FromQuery] string? buscar)
    {
        if (await EmpleadoConCorreoExternoAsync() is null) return SinPermiso();

        var consulta = db.ContactosExternos.AsNoTracking().Where(c => c.Estado == EstadoContacto.Aprobado);
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var texto = buscar.Trim().ToLower();
            consulta = consulta.Where(c => c.Email.ToLower().Contains(texto) ||
                                           (c.Nombre != null && c.Nombre.ToLower().Contains(texto)));
        }

        return await consulta.OrderBy(c => c.Email)
            .Select(c => new ContactoAprobadoDto(c.Email, c.Nombre))
            .ToListAsync();
    }

    // Pedir que se añada un contacto. Queda pendiente hasta que administración lo apruebe.
    [HttpPost("solicitudes")]
    public async Task<ActionResult<MiSolicitudDto>> Solicitar(SolicitudContactoDto dto)
    {
        var yo = await EmpleadoConCorreoExternoAsync();
        if (yo is null) return SinPermiso();

        var problema = lista.ProblemaConEmail(dto.Email);
        if (problema is not null)
            return this.Invalido(nameof(dto.Email), problema);

        var existente = await lista.BuscarAsync(dto.Email);
        if (existente is not null)
            return this.Conflicto($"Ese contacto {ListaConfianza.DescribirEstado(existente.Estado)}." +
                (existente.Estado == EstadoContacto.Aprobado ? " Ya puedes escribirle." : ""));

        var contacto = new ContactoExterno
        {
            Email = dto.Email.Trim().ToLowerInvariant(),
            EmailNormalizado = NormalizadorEmail.Normalizar(dto.Email),
            Nombre = string.IsNullOrWhiteSpace(dto.Nombre) ? null : dto.Nombre.Trim(),
            Origen = OrigenContacto.SolicitudEmpleado,
            Estado = EstadoContacto.Pendiente,
            SolicitadoPorId = yo.Id,   // siempre el usuario autenticado, nunca un campo del formulario
            Motivo = dto.Motivo.Trim()
        };
        db.ContactosExternos.Add(contacto);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(MisSolicitudes), null, MiSolicitudDto.Desde(contacto));
    }

    // Las solicitudes que he hecho yo y cómo van. Solo las mías.
    [HttpGet("solicitudes")]
    public async Task<ActionResult<List<MiSolicitudDto>>> MisSolicitudes()
    {
        var yo = await EmpleadoConCorreoExternoAsync();
        if (yo is null) return SinPermiso();

        var mias = await db.ContactosExternos.AsNoTracking()
            .Where(c => c.SolicitadoPorId == yo.Id)
            .OrderByDescending(c => c.FechaSolicitud)
            .ToListAsync();
        return mias.Select(MiSolicitudDto.Desde).ToList();
    }

    private async Task<Usuario?> EmpleadoConCorreoExternoAsync()
    {
        var id = ClaimsUsuario.IdUsuario(User);
        var yo = id is null ? null : await db.Usuarios.FindAsync(id.Value);
        return yo is { Activo: true, TipoEmail: TipoEmail.Amason, PuedeEnviarExterno: true } ? yo : null;
    }

    private ObjectResult SinPermiso() => Problem(
        statusCode: StatusCodes.Status403Forbidden,
        title: "Sin permiso",
        detail: "Tu cuenta no puede escribir fuera de la empresa. Si lo necesitas, habla con administración.");
}

public record ContactoAprobadoDto(string Email, string? Nombre);

public record SolicitudContactoDto(
    [Required, StringLength(150)] string Email,
    [StringLength(150)] string? Nombre,
    [Required, StringLength(255, MinimumLength = 5)] string Motivo);

public record MiSolicitudDto(
    int Id,
    string Email,
    string? Nombre,
    string? Motivo,
    EstadoContacto Estado,
    DateTime FechaSolicitud,
    DateTime? FechaResolucion)
{
    public static MiSolicitudDto Desde(ContactoExterno c) =>
        new(c.Id, c.Email, c.Nombre, c.Motivo, c.Estado, c.FechaSolicitud, c.FechaResolucion);
}
