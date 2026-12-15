using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Amason.Api.Correo;

public enum ResultadoRecepcion
{
    Entregado,   // etiqueta de un empleado que puede recibir correo de fuera (esté o no aprobado el remitente)
    Retenido,    // espera a administración: sin etiqueta válida, no se sabe para quién es
    Descartado,  // de un contacto rechazado: se guarda como descartado, nadie lo ve
    Duplicado,   // ese Message-ID ya lo teníamos
    Ignorado     // remitente imposible (una dirección @amason.com o el propio buzón): falso o un rebote
}

// Decide qué pasa con cada correo que llega a la cuenta de empresa (lo llama ServicioImap).
//   1. Lo que llega por IMAP es SIEMPRE externo, aunque el "De:" diga una dirección @amason.com.
//   2. La etiqueta (+juan) solo dice A QUIÉN entregarlo, nunca que nos fiemos del remitente.
//   3. Lo que llega se entrega sin mirar la lista de confianza (decisión del product owner, 14/12/2026):
//      la lista solo limita a quién se escribe. Un remitente nuevo entra como Pendiente, para que
//      administración pueda aprobarlo y así se le pueda contestar. Los rechazados se descartan.
public class RecepcionCorreo(
    AmasonDbContext db,
    PoliticaCorreo politica,
    ListaConfianza lista,
    IOptions<OpcionesCuentaEmpresa> cuentaEmpresa,
    ILogger<RecepcionCorreo> log)
{
    public const int LargoMaximoCuerpo = 100_000;

    public async Task<ResultadoRecepcion> ProcesarAsync(CorreoRecibido correo, CancellationToken ct = default)
    {
        var messageId = string.IsNullOrWhiteSpace(correo.MessageId) ? null : Recortar(correo.MessageId.Trim(), 255);
        if (messageId is not null &&
            (await db.Mensajes.AnyAsync(m => m.MessageIdSmtp == messageId, ct) ||
             await db.MensajesRetenidos.AnyAsync(r => r.MessageIdSmtp == messageId, ct)))
            return ResultadoRecepcion.Duplicado;

        // Un "De: juan@amason.com" por IMAP es falso (esa dirección no existe fuera de nuestra BD).
        if (lista.ProblemaConEmail(correo.Remitente) is { } problema)
        {
            log.LogWarning("Correo recibido ignorado ({Problema}). Message-ID: {MessageId}", problema, messageId);
            return ResultadoRecepcion.Ignorado;
        }

        var contacto = await lista.BuscarAsync(correo.Remitente, ct)
                       ?? lista.NuevoDesdeCorreoRecibido(correo.Remitente, correo.NombreRemitente);

        // A quién va: la primera dirección con la etiqueta de un empleado que puede recibir correo de fuera
        Usuario? destinatario = null;
        string? direccionPara = null;
        foreach (var direccion in correo.Para.Where(d => !string.IsNullOrWhiteSpace(d)))
        {
            destinatario = await politica.DestinatarioDeEntranteAsync(direccion, ct);
            if (destinatario is not null)
            {
                direccionPara = direccion.Trim().ToLowerInvariant();
                break;
            }
        }
        direccionPara ??= correo.Para.FirstOrDefault(d => !string.IsNullOrWhiteSpace(d))?.Trim().ToLowerInvariant()
                          ?? cuentaEmpresa.Value.Email;

        var asunto = Recortar(string.IsNullOrWhiteSpace(correo.Asunto) ? "(sin asunto)" : correo.Asunto.Trim(), 200);
        var cuerpo = Recortar(correo.Cuerpo ?? "", LargoMaximoCuerpo);
        var fecha = correo.Fecha == default ? DateTime.UtcNow : correo.Fecha;

        // Lo que llega se entrega aunque el remitente no esté aprobado: la lista de confianza solo
        // limita a quién se ESCRIBE. Se descarta solo si administración ha rechazado al remitente.
        var rechazado = contacto.Estado == EstadoContacto.Rechazado;
        if (!rechazado && destinatario is not null)
        {
            db.Mensajes.Add(new Mensaje
            {
                Origen = OrigenMensaje.Entrante,
                ContactoExterno = contacto,
                EmailExterno = Recortar(correo.Remitente.Trim().ToLowerInvariant(), 150),
                Asunto = asunto,
                Cuerpo = cuerpo,
                Fecha = fecha,
                MessageIdSmtp = messageId,
                RespuestaAId = await RespondeAAsync(correo.InReplyTo, destinatario.Id, ct),
                Destinatarios = [new MensajeDestinatario { Usuario = destinatario, DireccionEnvio = Recortar(direccionPara, 150) }]
            });
            await db.SaveChangesAsync(ct);
            return ResultadoRecepcion.Entregado;
        }

        var retenido = new MensajeRetenido
        {
            ContactoExterno = contacto,
            // Se retiene solo si no tiene a quién ir (lo reparte administración) o si el remitente
            // está rechazado (se guarda ya descartado, con el destinatario para que conste)
            Destinatario = rechazado ? destinatario : null,
            DireccionPara = Recortar(direccionPara, 150),
            RemitenteEmail = Recortar(correo.Remitente.Trim().ToLowerInvariant(), 150),
            Asunto = asunto,
            Cuerpo = cuerpo,
            FechaRecepcion = fecha,
            MessageIdSmtp = messageId,
            Estado = rechazado ? EstadoRetenido.Descartado : EstadoRetenido.Retenido
        };
        db.MensajesRetenidos.Add(retenido);
        await db.SaveChangesAsync(ct);
        return retenido.Estado == EstadoRetenido.Descartado ? ResultadoRecepcion.Descartado : ResultadoRecepcion.Retenido;
    }

    // Si es la respuesta a un correo externo de ese empleado, queda en el mismo hilo.
    private async Task<int?> RespondeAAsync(string? inReplyTo, int destinatarioId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(inReplyTo)) return null;
        var id = inReplyTo.Trim();
        return await Buzon.EnLosQueParticipa(db.Mensajes.Where(m => m.Origen != OrigenMensaje.Interno), destinatarioId)
            .Where(m => m.MessageIdSmtp == id)
            .Select(m => (int?)m.Id)
            .FirstOrDefaultAsync(ct);
    }

    private static string Recortar(string texto, int largo) => texto.Length <= largo ? texto : texto[..largo];
}
