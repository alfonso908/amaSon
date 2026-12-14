using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Amason.Api.Correo;

// Reglas de la lista de confianza: qué direcciones pueden estar en ella y cómo cambia de estado
// un contacto. Las mismas que hace cumplir la BD (sp_validar_email_contacto y trg_contacto_upd).
//
//   Pendiente ──aprobar──► Aprobado ──revocar──► Revocado
//      │                     ▲                      │
//      └──rechazar──► Rechazado ──aprobar──┘◄──aprobar┘
public class ListaConfianza(AmasonDbContext db, IOptions<OpcionesCuentaEmpresa> cuentaEmpresa, Retenidos retenidos)
{
    // Por qué esa dirección no puede ser un contacto externo, o null si puede.
    public string? ProblemaConEmail(string? email)
    {
        if (!NormalizadorEmail.TryNormalizar(email, out var normalizado))
            return "El correo no es válido.";
        // amason.com no es un dominio real: nunca se escribe ahí por Gmail
        if (DireccionesEmpresa.EsDireccionInterna(normalizado))
            return "Las direcciones @amason.com no son correos reales: no pueden ser un contacto externo.";
        // amason.empresa+loquesea@gmail.com también es el buzón de la empresa
        if (normalizado == NormalizadorEmail.Normalizar(cuentaEmpresa.Value.Email))
            return "El buzón de la empresa no puede ser un contacto externo.";
        return null;
    }

    // Busca un contacto aunque esté escrito de otra forma (mayúsculas, "+algo", puntos en Gmail).
    public Task<ContactoExterno?> BuscarAsync(string email, CancellationToken ct = default)
    {
        var normalizado = NormalizadorEmail.Normalizar(email);
        return db.ContactosExternos.FirstOrDefaultAsync(c => c.EmailNormalizado == normalizado, ct);
    }

    public static bool PuedePasarA(EstadoContacto actual, EstadoContacto nuevo) => (actual, nuevo) switch
    {
        (not EstadoContacto.Aprobado, EstadoContacto.Aprobado) => true,
        (EstadoContacto.Pendiente, EstadoContacto.Rechazado) => true,   // uno aprobado se revoca, no se rechaza
        (EstadoContacto.Aprobado, EstadoContacto.Revocado) => true,
        _ => false
    };

    // Cambia el estado guardando quién y cuándo. False si ese cambio no está permitido.
    // Al aprobar se entregan sus correos retenidos y al rechazar se descartan (todo en un solo guardado).
    public async Task<bool> CambiarEstadoAsync(ContactoExterno contacto, EstadoContacto nuevo, int revisorId,
        CancellationToken ct = default)
    {
        if (!PuedePasarA(contacto.Estado, nuevo))
            return false;

        contacto.Estado = nuevo;
        contacto.ResueltoPorId = revisorId;
        contacto.FechaResolucion = DateTime.UtcNow;
        if (nuevo == EstadoContacto.Aprobado)
            await retenidos.AlAprobarAsync(contacto, ct);
        else if (nuevo == EstadoContacto.Rechazado)
            await retenidos.AlRechazarAsync(contacto, ct);
        await db.SaveChangesAsync(ct);
        return true;
    }

    // Un remitente desconocido que nos escribe se apunta como pendiente, para que administración lo revise.
    public ContactoExterno NuevoDesdeCorreoRecibido(string email, string? nombre)
    {
        var contacto = new ContactoExterno
        {
            Email = email.Trim().ToLowerInvariant(),
            EmailNormalizado = NormalizadorEmail.Normalizar(email),
            Nombre = string.IsNullOrWhiteSpace(nombre) ? null : Recortar(nombre.Trim(), 150),
            Estado = EstadoContacto.Pendiente,
            Origen = OrigenContacto.CorreoRecibido
        };
        db.ContactosExternos.Add(contacto);
        return contacto;
    }

    private static string Recortar(string texto, int largo) => texto.Length <= largo ? texto : texto[..largo];

    public static string DescribirEstado(EstadoContacto estado) => estado switch
    {
        EstadoContacto.Aprobado => "ya está aprobado",
        EstadoContacto.Pendiente => "ya está pendiente de revisar",
        EstadoContacto.Rechazado => "administración ya lo rechazó",
        EstadoContacto.Revocado => "administración le retiró la confianza",
        _ => "ya está en la lista"
    };
}
