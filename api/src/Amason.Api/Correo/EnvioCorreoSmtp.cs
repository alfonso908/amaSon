using Amason.Api.Domain;
using MailKit.Security;
using Microsoft.AspNetCore.DataProtection;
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

// Cifra y descifra las contraseñas de aplicación de Gmail antes de guardarlas en la BD.
// Ojo: las claves de Data Protection son de cada máquina; en producción hay que
// configurar dónde se guardan (PersistKeysToFileSystem) para que no se pierdan.
public class ProtectorCredenciales(IDataProtectionProvider proveedor)
{
    private readonly IDataProtector _protector = proveedor.CreateProtector("Amason.CuentasCorreo.v1");

    public string Cifrar(string textoPlano) => _protector.Protect(textoPlano);
    public string Descifrar(string textoCifrado) => _protector.Unprotect(textoCifrado);
}

public class EnvioCorreoSmtp(IOptions<OpcionesSmtp> opciones, ProtectorCredenciales protector) : IEnvioCorreo
{
    public async Task<string> EnviarAsync(
        CuentaCorreo desde,
        string nombreVisible,
        string para,
        string asunto,
        string cuerpo,
        string? enRespuestaA = null,
        CancellationToken ct = default)
    {
        var o = opciones.Value;

        var msg = new MimeMessage(); // genera Message-ID y fecha automáticamente
        msg.From.Add(new MailboxAddress(nombreVisible, desde.Email));
        msg.To.Add(MailboxAddress.Parse(para));
        msg.Subject = asunto;
        if (enRespuestaA is not null)
        {
            msg.InReplyTo = enRespuestaA;
            msg.References.Add(enRespuestaA);
        }
        msg.Body = new TextPart("plain") { Text = cuerpo };

        using var smtp = new MailKit.Net.Smtp.SmtpClient();
        await smtp.ConnectAsync(o.Host, o.Puerto,
            o.UsarStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.None, ct);

        if (!o.SinAutenticacion)
            await smtp.AuthenticateAsync(desde.Email, protector.Descifrar(desde.AppPasswordCifrada), ct);

        await smtp.SendAsync(msg, ct);
        await smtp.DisconnectAsync(true, ct);

        return msg.MessageId;
    }
}
