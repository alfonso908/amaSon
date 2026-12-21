using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace AmaSon.Infraestructura.Correo;

public sealed record AdjuntoSaliente(string Nombre, byte[] Contenido);

/// <param name="Para">Direcciones que se ven en la cabecera "Para".</param>
/// <param name="Envio">A quién se entrega de verdad; si es null, a todos los de "Para".</param>
public sealed record CorreoSaliente(
    string Asunto,
    string Cuerpo,
    IReadOnlyList<string> Para,
    IReadOnlyList<string>? Envio = null,
    IReadOnlyList<AdjuntoSaliente>? Adjuntos = null,
    string? MessageId = null,
    string? EnRespuestaA = null);

/// <summary>
/// Envía por SMTP con el buzón de Gmail indicado y su contraseña de aplicación.
/// <paramref name="direccionRemitente"/> es la dirección que se ve (buzon+etiqueta@gmail.com); si es null, el propio buzón.
/// </summary>
public class EnviadorSmtp(IOptions<OpcionesCorreo> opciones)
{
    public virtual async Task<string> EnviarAsync(string cuenta, string passwordApp, string nombreRemitente, CorreoSaliente correo, string? direccionRemitente = null, CancellationToken ct = default)
    {
        var de = new MailboxAddress(nombreRemitente, direccionRemitente ?? cuenta);
        var mensaje = new MimeMessage();
        mensaje.From.Add(de);
        // Gmail quita la etiqueta (+juan) del From, pero respeta el Reply-To: así la respuesta vuelve a quien escribió
        mensaje.ReplyTo.Add(de);
        foreach (var para in correo.Para)
            mensaje.To.Add(MailboxAddress.Parse(para));
        mensaje.MessageId = correo.MessageId?.Trim('<', '>') ?? MimeKit.Utils.MimeUtils.GenerateMessageId();
        mensaje.Subject = correo.Asunto;
        if (correo.EnRespuestaA?.Trim('<', '>') is { Length: > 0 } original)
        {
            mensaje.InReplyTo = original;
            mensaje.References.Add(original);
        }

        var cuerpo = new BodyBuilder { TextBody = correo.Cuerpo };
        foreach (var a in correo.Adjuntos ?? [])
            cuerpo.Attachments.Add(a.Nombre, a.Contenido);
        mensaje.Body = cuerpo.ToMessageBody();

        using var smtp = new SmtpClient();
        var local = opciones.Value.LaboratorioLocal && opciones.Value.SmtpHost == "127.0.0.1";
        await smtp.ConnectAsync(opciones.Value.SmtpHost, opciones.Value.SmtpPuerto,
            local ? SecureSocketOptions.None : SecureSocketOptions.StartTls, ct);
        await smtp.AuthenticateAsync(cuenta, passwordApp, ct);
        // GreenMail no agrupa los alias +etiqueta como Gmail. Conservamos To y agrupamos el sobre.
        if (local && correo.Para.All(p => p.StartsWith(cuenta.Split('@')[0] + "+", StringComparison.OrdinalIgnoreCase)
            && p.EndsWith("@" + cuenta.Split('@')[1], StringComparison.OrdinalIgnoreCase)))
            await smtp.SendAsync(mensaje, de, [MailboxAddress.Parse(cuenta)], ct);
        else if (correo.Envio is null)
            await smtp.SendAsync(mensaje, ct);
        else
            await smtp.SendAsync(mensaje, de, correo.Envio.Select(MailboxAddress.Parse), ct);
        await smtp.DisconnectAsync(true, ct);
        return $"<{mensaje.MessageId}>";
    }
}
