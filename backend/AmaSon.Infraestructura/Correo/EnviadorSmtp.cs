using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace AmaSon.Infraestructura.Correo;

public sealed record CorreoSaliente(string Asunto, string Cuerpo, IReadOnlyList<string> Para);

/// <summary>Envía por SMTP con la cuenta de Gmail indicada y su contraseña de aplicación.</summary>
public sealed class EnviadorSmtp(IOptions<OpcionesCorreo> opciones)
{
    public async Task<string> EnviarAsync(string cuenta, string passwordApp, string nombreRemitente, CorreoSaliente correo, CancellationToken ct = default)
    {
        var mensaje = new MimeMessage();
        mensaje.From.Add(new MailboxAddress(nombreRemitente, cuenta));
        foreach (var para in correo.Para)
            mensaje.To.Add(MailboxAddress.Parse(para));
        mensaje.MessageId = MimeKit.Utils.MimeUtils.GenerateMessageId();
        mensaje.Subject = correo.Asunto;
        mensaje.Body = new TextPart("plain") { Text = correo.Cuerpo };

        using var smtp = new SmtpClient();
        await smtp.ConnectAsync(opciones.Value.SmtpHost, opciones.Value.SmtpPuerto, SecureSocketOptions.StartTls, ct);
        await smtp.AuthenticateAsync(cuenta, passwordApp, ct);
        await smtp.SendAsync(mensaje, ct);
        await smtp.DisconnectAsync(true, ct);
        return mensaje.MessageId;
    }
}
