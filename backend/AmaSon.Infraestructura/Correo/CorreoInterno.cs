using MailKit.Net.Pop3;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using MimeKit;

namespace AmaSon.Infraestructura.Correo;

/// <summary>
/// Servidor del correo entre trabajadores (Mailpit, en docker compose): sale por SMTP y se recoge por POP3.
/// Sin CorreoInterno:Servidor no hay servidor y ese correo solo se guarda en la base de datos.
/// </summary>
public class CorreoInterno(IConfiguration config)
{
    private readonly string? servidor = config["CorreoInterno:Servidor"];
    private readonly string usuario = config["CorreoInterno:Usuario"] ?? "";
    private readonly string password = config["CorreoInterno:Password"] ?? "";

    public virtual bool Configurado => !string.IsNullOrWhiteSpace(servidor);

    /// <summary>Lo manda por SMTP y lo recoge por POP3 del buzón. Si no llega entero, falla: el correo no se da por entregado.</summary>
    public virtual async Task EntregarAsync(string nombreRemitente, string remitente, CorreoSaliente correo, CancellationToken ct = default)
    {
        var enviado = EnviadorSmtp.Montar(new MailboxAddress(nombreRemitente, remitente), correo);
        // shortcut: sin TLS, porque el servidor escucha solo en este ordenador; con uno de fuera, usar StartTls
        using (var smtp = new SmtpClient())
        {
            await smtp.ConnectAsync(servidor!, config.GetValue("CorreoInterno:PuertoSmtp", 1025), SecureSocketOptions.None, ct);
            await smtp.AuthenticateAsync(usuario, password, ct);
            await smtp.SendAsync(enviado, ct);
            await smtp.DisconnectAsync(true, ct);
        }
        var recibido = await RecogerAsync(enviado.MessageId, ct) ?? throw new IOException("El correo no ha llegado al buzón POP3.");
        if (recibido.Subject != enviado.Subject || recibido.Attachments.Count() != enviado.Attachments.Count())
            throw new IOException("El correo no ha llegado entero al buzón POP3.");
    }

    /// <summary>Mira por los dos extremos: el recién enviado es el primero o el último. No lo borra del servidor.</summary>
    private async Task<MimeMessage?> RecogerAsync(string messageId, CancellationToken ct)
    {
        using var pop = new Pop3Client();
        await pop.ConnectAsync(servidor!, config.GetValue("CorreoInterno:PuertoPop3", 1110), SecureSocketOptions.None, ct);
        await pop.AuthenticateAsync(usuario, password, ct);
        MimeMessage? mensaje = null;
        for (int a = 0, b = pop.Count - 1; a <= b && mensaje is null; a++, b--)
            foreach (var i in a == b ? new[] { a } : [a, b])
                if ((await pop.GetMessageHeadersAsync(i, ct))[HeaderId.MessageId]?.Trim('<', '>', ' ') == messageId)
                {
                    mensaje = await pop.GetMessageAsync(i, ct);
                    break;
                }
        await pop.DisconnectAsync(true, ct);
        return mensaje;
    }
}
