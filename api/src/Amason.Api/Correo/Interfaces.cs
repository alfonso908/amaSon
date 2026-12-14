using Amason.Api.Domain;

namespace Amason.Api.Correo;

public interface IEnvioCorreo
{
    /// <summary>
    /// Envía un correo EXTERNO por SMTP desde la cuenta de empresa con la etiqueta del remitente
    /// (amason.empresa+juan@gmail.com) y devuelve su Message-ID (guardadlo en Mensaje.MessageIdSmtp).
    /// Antes hay que comprobar cada destinatario con PoliticaCorreo.PuedeEscribirAsync.
    /// El chat interno NO pasa por aquí: se guarda directamente en la BD.
    /// </summary>
    Task<string> EnviarExternoAsync(
        Usuario remitente,
        IReadOnlyCollection<string> para,
        string asunto,
        string cuerpo,
        string? enRespuestaA = null,
        CancellationToken ct = default);
}

// Se implementará en el paso de IMAP (BackgroundService). Lee la bandeja de la cuenta de empresa.
public interface ILectorCorreo
{
    Task<IReadOnlyList<CorreoRecibido>> LeerNoLeidosAsync(CancellationToken ct = default);
}

// Para: direcciones de To / Cc / Delivered-To. De ahí sale la etiqueta que dice a quién entregarlo.
public record CorreoRecibido(
    string Remitente,
    IReadOnlyList<string> Para,
    string Asunto,
    string Cuerpo,
    DateTime Fecha,
    string? MessageId,
    string? InReplyTo);
