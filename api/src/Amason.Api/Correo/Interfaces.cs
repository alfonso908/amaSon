using Amason.Api.Domain;

namespace Amason.Api.Correo;

public interface IEnvioCorreo
{
    /// <summary>Envía un correo por SMTP y devuelve su Message-ID (guardadlo en Mensaje.MessageIdSmtp).</summary>
    Task<string> EnviarAsync(
        CuentaCorreo desde,
        string nombreVisible,
        string para,
        string asunto,
        string cuerpo,
        string? enRespuestaA = null,
        CancellationToken ct = default);
}

// Se implementará en el paso de IMAP (BackgroundService).
public interface ILectorCorreo
{
    Task<IReadOnlyList<CorreoRecibido>> LeerNoLeidosAsync(CuentaCorreo cuenta, CancellationToken ct = default);
}

public record CorreoRecibido(
    string Remitente,
    string Asunto,
    string Cuerpo,
    DateTime Fecha,
    string? MessageId,
    string? InReplyTo);
