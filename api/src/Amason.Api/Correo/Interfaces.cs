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

// Lee la bandeja de la cuenta de empresa (LectorImap). La usa ServicioImap cada pocos segundos.
public interface ILectorCorreo
{
    /// <summary>
    /// Pasa cada correo sin leer a <paramref name="procesar"/> y, si va bien, lo marca como leído
    /// en Gmail. Si falla, se queda sin leer y se reintenta en la siguiente vuelta (no se duplica:
    /// RecepcionCorreo descarta los Message-ID que ya tiene). Devuelve cuántos ha procesado.
    /// </summary>
    Task<int> ProcesarNoLeidosAsync(Func<CorreoRecibido, CancellationToken, Task> procesar, CancellationToken ct = default);
}

// Un correo que ha llegado a la cuenta de empresa, ya convertido a texto.
// Para: direcciones de Delivered-To / To / Cc. De ahí sale la etiqueta que dice a quién entregarlo.
public record CorreoRecibido(
    string Remitente,
    string? NombreRemitente,
    IReadOnlyList<string> Para,
    string Asunto,
    string Cuerpo,
    DateTime Fecha,
    string? MessageId,
    string? InReplyTo);
