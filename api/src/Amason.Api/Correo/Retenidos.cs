using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Correo;

// Correos de fuera que esperan a administración (como sp_entregar_retenido y
// trg_contacto_entregar_retenidos de la BD):
//   - remitente no aprobado: al aprobarlo se entregan; al rechazarlo se descartan.
//   - sin etiqueta válida (sin destinatario): administración elige a quién entregarlo.
// Ninguno de estos métodos guarda: lo hace quien los llama, todo de una vez.
public class Retenidos(AmasonDbContext db)
{
    // Convierte un retenido en un mensaje entrante para ese empleado.
    public Mensaje Entregar(MensajeRetenido retenido, ContactoExterno remitente, Usuario destinatario)
    {
        // Última barrera: quien llama ya lo ha tenido que comprobar.
        if (retenido.Estado != EstadoRetenido.Retenido)
            throw new InvalidOperationException("Ese correo ya no está retenido.");
        if (remitente.Id != retenido.ContactoExternoId || remitente.Estado != EstadoContacto.Aprobado)
            throw new InvalidOperationException("Solo se entregan correos de remitentes aprobados.");
        if (!CorreoExterno.PuedeUsarlo(destinatario))
            throw new InvalidOperationException("Ese empleado no puede recibir correo externo.");

        var mensaje = new Mensaje
        {
            Origen = OrigenMensaje.Entrante,
            ContactoExternoId = remitente.Id,
            ContactoExterno = remitente,
            EmailExterno = retenido.RemitenteEmail,
            Asunto = retenido.Asunto,
            Cuerpo = retenido.Cuerpo,
            Fecha = retenido.FechaRecepcion,
            MessageIdSmtp = retenido.MessageIdSmtp,
            Destinatarios =
            [
                new MensajeDestinatario { UsuarioId = destinatario.Id, Usuario = destinatario, DireccionEnvio = retenido.DireccionPara }
            ]
        };
        db.Mensajes.Add(mensaje);
        retenido.Estado = EstadoRetenido.Entregado;
        retenido.Mensaje = mensaje;
        retenido.DestinatarioId = destinatario.Id;
        return mensaje;
    }

    // Al aprobar un contacto: se entregan sus retenidos que tienen destinatario. Si ese empleado
    // ya no puede recibir correo de fuera, se le quita y lo reparte administración.
    public async Task AlAprobarAsync(ContactoExterno contacto, CancellationToken ct = default)
    {
        var pendientes = await db.MensajesRetenidos.Include(r => r.Destinatario)
            .Where(r => r.ContactoExternoId == contacto.Id && r.Estado == EstadoRetenido.Retenido && r.DestinatarioId != null)
            .ToListAsync(ct);
        foreach (var retenido in pendientes)
        {
            if (CorreoExterno.PuedeUsarlo(retenido.Destinatario))
                Entregar(retenido, contacto, retenido.Destinatario!);
            else
            {
                retenido.DestinatarioId = null;
                retenido.Destinatario = null;
            }
        }
    }

    // Al rechazar un contacto: sus retenidos se descartan (no se borran).
    public async Task AlRechazarAsync(ContactoExterno contacto, CancellationToken ct = default)
    {
        var pendientes = await db.MensajesRetenidos
            .Where(r => r.ContactoExternoId == contacto.Id && r.Estado == EstadoRetenido.Retenido)
            .ToListAsync(ct);
        foreach (var retenido in pendientes)
            retenido.Estado = EstadoRetenido.Descartado;
    }
}
