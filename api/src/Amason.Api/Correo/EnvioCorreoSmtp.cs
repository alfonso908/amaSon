using Amason.Api.Domain;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Amason.Api.Correo;

public class OpcionesSmtp
{
    public string Host { get; set; } = "localhost";
    public int Puerto { get; set; } = 1025;        // Mailpit
    public bool UsarStartTls { get; set; }          // true para Gmail (puerto 587)
    public bool SinAutenticacion { get; set; } = true; // true con Mailpit, false con Gmail
}

// Todo el correo externo sale por la cuenta de empresa (amason.empresa@gmail.com),
// con la etiqueta de cada empleado: amason.empresa+juan@gmail.com.
public class EnvioCorreoSmtp(IOptions<OpcionesSmtp> opcionesSmtp, IOptions<OpcionesCuentaEmpresa> opcionesCuenta)
    : IEnvioCorreo
{
    public async Task<string> EnviarExternoAsync(
        Usuario remitente,
        IReadOnlyCollection<string> para,
        string asunto,
        string cuerpo,
        string? enRespuestaA = null,
        CancellationToken ct = default)
    {
        var o = opcionesSmtp.Value;
        var cuenta = opcionesCuenta.Value;
        var msg = ConstruirMensaje(cuenta, remitente, para, asunto, cuerpo, enRespuestaA);

        using var smtp = new MailKit.Net.Smtp.SmtpClient();
        await smtp.ConnectAsync(o.Host, o.Puerto,
            o.UsarStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None, ct);

        if (!o.SinAutenticacion)
        {
            if (string.IsNullOrEmpty(cuenta.PasswordAplicacion))
                throw new InvalidOperationException(
                    "Falta CuentaEmpresa:PasswordAplicacion. Ponedla con dotnet user-secrets, nunca en Git.");
            await smtp.AuthenticateAsync(cuenta.Email, cuenta.PasswordAplicacion, ct);
        }

        await smtp.SendAsync(msg, ct);
        await smtp.DisconnectAsync(true, ct);

        return msg.MessageId ?? "";
    }

    // Separado del envío para poder probarlo sin servidor SMTP.
    public static MimeMessage ConstruirMensaje(
        OpcionesCuentaEmpresa cuenta,
        Usuario remitente,
        IReadOnlyCollection<string> para,
        string asunto,
        string cuerpo,
        string? enRespuestaA = null)
    {
        // Última barrera: PoliticaCorreo ya lo ha tenido que comprobar antes.
        if (!remitente.Activo || !remitente.PuedeEnviarExterno || remitente.EtiquetaCorreo is null)
            throw new InvalidOperationException("Este usuario no puede enviar correo externo.");
        if (para.Count == 0)
            throw new ArgumentException("Hace falta al menos un destinatario.", nameof(para));
        if (para.Any(DireccionesEmpresa.EsDireccionInterna))
            throw new ArgumentException("Las direcciones @amason.com no son reales: nunca se envían por SMTP.", nameof(para));

        var direccion = DireccionesEmpresa.DireccionConEtiqueta(cuenta.Email, remitente.EtiquetaCorreo);
        var yo = new MailboxAddress($"{remitente.Nombre} · {cuenta.Marca}", direccion);

        var msg = new MimeMessage(); // genera Message-ID y fecha automáticamente
        msg.From.Add(yo);
        msg.ReplyTo.Add(yo); // por si Gmail reescribe el From: las respuestas llegan igual a la etiqueta
        foreach (var destinatario in para)
            msg.To.Add(MailboxAddress.Parse(destinatario));
        msg.Subject = asunto;
        if (enRespuestaA is not null)
        {
            msg.InReplyTo = enRespuestaA;
            msg.References.Add(enRespuestaA);
        }
        msg.Body = new TextPart("plain") { Text = cuerpo };
        return msg;
    }
}
