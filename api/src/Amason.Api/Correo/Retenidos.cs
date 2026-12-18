using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Correo;

// Correos de fuera que esperan a administración (como sp_entregar_retenido de la BD): los que llegan
// sin etiqueta válida (sin destinatario). Administración elige a quién entregarlo o lo descarta;
// si rechaza al remitente, se descartan todos los suyos.
// Ninguno de estos métodos guarda: lo hace quien los llama, todo de una vez.
public class Retenidos(AmasonDbContext db)
{
    // Convierte un retenido en un mensaje entrante para ese empleado.
    public Mensaje Entregar(MensajeRetenido retenido, ContactoExterno remitente, Usuario destinatario)
    {
        // Última barrera: quien llama ya lo ha tenido que comprobar.
        if (retenido.Estado != EstadoRetenido.Retenido)
            throw new InvalidOperationException("Ese correo ya no está retenido.");
        if (remitente.Id != retenido.ContactoExternoId || remitente.Estado == EstadoContacto.Rechazado)
            throw new InvalidOperationException("No se entregan correos de remitentes rechazados.");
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
