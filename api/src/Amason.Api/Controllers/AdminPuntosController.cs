using Amason.Api.Auth;
using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Controllers;

// Panel de administración: solicitudes de alta de puntos de recogida.
// Solo el jefe de administración.
[ApiController]
[Route("api/admin/puntos")]
[Authorize(Roles = nameof(Rol.JefeAdministracion))]
public class AdminPuntosController(AmasonDbContext db, UserManager<Usuario> usuarios) : ControllerBase
{
    // ?estado=Pendiente para ver las solicitudes que esperan respuesta
    [HttpGet]
    public async Task<List<PuntoDto>> Listar([FromQuery] EstadoSolicitudPunto? estado)
    {
        var consulta = db.PuntosColaboradores.AsNoTracking().Include(p => p.Usuario).AsQueryable();
        if (estado is not null) consulta = consulta.Where(p => p.Estado == estado);

        var lista = await consulta.OrderBy(p => p.FechaSolicitud).ToListAsync();
        return lista.Select(PuntoDto.Desde).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PuntoDto>> Obtener(int id)
    {
        var punto = await BuscarAsync(id);
        return punto is null ? NotFound() : PuntoDto.Desde(punto);
    }

    // Aceptar: ya puede entrar. Como hace la BD, se propone su correo para la lista de confianza
    // (queda pendiente: se aprueba aparte, en la lista de confianza).
    [HttpPost("{id:int}/aceptar")]
    public async Task<ActionResult<PuntoDto>> Aceptar(int id)
    {
        var punto = await BuscarAsync(id);
        if (punto is null) return NotFound();
        if (punto.Estado == EstadoSolicitudPunto.Aprobada)
            return this.Conflicto("Este punto de recogida ya está aceptado.");

        var usuario = punto.Usuario!;
        punto.Estado = EstadoSolicitudPunto.Aprobada;
        punto.FechaResolucion = DateTime.UtcNow;
        punto.ResueltoPorId = ClaimsUsuario.IdUsuario(User);
        usuario.Validado = true;

        if (!await db.ContactosExternos.AnyAsync(c => c.EmailNormalizado == usuario.EmailNormalizado))
        {
            db.ContactosExternos.Add(new ContactoExterno
            {
                Email = usuario.Email!,
                EmailNormalizado = usuario.EmailNormalizado,
                Nombre = punto.NombreComercial,
                Estado = EstadoContacto.Pendiente,
                Origen = OrigenContacto.PuntoRecogida,
                Motivo = "Punto de recogida aceptado"
            });
        }

        await db.SaveChangesAsync();
        return PuntoDto.Desde(punto);
    }

    // Rechazar (también sirve para quitar a un punto que ya estaba aceptado): no puede entrar
    // y sus sesiones abiertas se cierran al momento.
    [HttpPost("{id:int}/rechazar")]
    public async Task<ActionResult<PuntoDto>> Rechazar(int id)
    {
        var punto = await BuscarAsync(id);
        if (punto is null) return NotFound();
        if (punto.Estado == EstadoSolicitudPunto.Rechazada)
            return this.Conflicto("Este punto de recogida ya está rechazado.");

        punto.Estado = EstadoSolicitudPunto.Rechazada;
        punto.FechaResolucion = DateTime.UtcNow;
        punto.ResueltoPorId = ClaimsUsuario.IdUsuario(User);
        punto.Usuario!.Validado = false;

        // Cambia el sello de seguridad y guarda todo (el punto y el usuario comparten el mismo DbContext).
        await usuarios.UpdateSecurityStampAsync(punto.Usuario);
        return PuntoDto.Desde(punto);
    }

    private Task<PuntoColaborador?> BuscarAsync(int id) =>
        db.PuntosColaboradores.Include(p => p.Usuario).FirstOrDefaultAsync(p => p.UsuarioId == id);
}

public record PuntoDto(
    int Id,                  // el mismo que el de su cuenta (para desactivarla o restablecer la contraseña)
    string Nombre,
    string Email,
    string NombreComercial,
    string Cif,
    string Direccion,
    string Ciudad,
    string CodigoPostal,
    string? Telefono,
    string? Horario,
    EstadoSolicitudPunto Estado,
    DateTime FechaSolicitud,
    DateTime? FechaResolucion,
    bool Activo)
{
    public static PuntoDto Desde(PuntoColaborador p) => new(
        p.UsuarioId, p.Usuario?.Nombre ?? "", p.Usuario?.Email ?? "", p.NombreComercial, p.Cif,
        p.Direccion, p.Ciudad, p.CodigoPostal, p.Telefono, p.Horario, p.Estado,
        p.FechaSolicitud, p.FechaResolucion, p.Usuario?.Activo ?? false);
}
