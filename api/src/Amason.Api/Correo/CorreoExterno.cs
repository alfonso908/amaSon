using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Correo;

// Correo externo: lo que se envía a clientes y proveedores (Saliente) y lo que llega de ellos
// (Entrante). Sale por la cuenta de empresa con la etiqueta del empleado (amason.empresa+juan@gmail.com).
// Privacidad: los correos externos de un empleado solo los ve él (ni la CEO ni administración).
public class CorreoExterno(AmasonDbContext db, PoliticaCorreo politica, IEnvioCorreo envio, ILogger<CorreoExterno> log)
{
    public const int MaximoDestinatarios = 20;

    // Puede enviar y recibir correo de fuera: cuenta amaSón activa, con el permiso que marca el
    // admin y con etiqueta. Lo mismo que fn_puede_correo_externo de la BD.
    public static bool PuedeUsarlo(Usuario? usuario) =>
        usuario is { Activo: true, TipoEmail: TipoEmail.Amason, PuedeEnviarExterno: true, EtiquetaCorreo: not null };

    // Mensajes externos en los que participa el usuario: los que envió y los que le llegaron.
    // TODA consulta de correo externo de un usuario parte de aquí.
    public IQueryable<Mensaje> Visibles(int usuarioId) =>
        Buzon.EnLosQueParticipa(db.Mensajes.Where(m => m.Origen != OrigenMensaje.Interno), usuarioId);

    public Task<List<Mensaje>> HiloAsync(int mensajeId, int usuarioId, CancellationToken ct = default) =>
        Buzon.HiloAsync(db, Visibles(usuarioId), mensajeId, ct);

    // Envía un correo a contactos aprobados. Si algún destinatario no lo está (o es una cuenta
    // amaSón: un mensaje no mezcla internos y externos), no se envía NADA y se devuelve la lista.
    // Primero se envía por SMTP y solo si sale bien se guarda: así no quedan "enviados" que no salieron.
    public async Task<ResultadoEnvio> EnviarAsync(Usuario remitente, IReadOnlyCollection<string> para,
        string asunto, string? cuerpo, int? respuestaA, CancellationToken ct = default)
    {
        if (!PuedeUsarlo(remitente))
            return ResultadoEnvio.Error("Tu cuenta no puede enviar correo externo.");

        var direcciones = Buzon.Limpiar(para);
        if (direcciones.Count == 0)
            return ResultadoEnvio.Error("Indica al menos un destinatario.");
        if (direcciones.Count > MaximoDestinatarios)
            return ResultadoEnvio.Error($"Como mucho {MaximoDestinatarios} destinatarios.");

        // Cada dirección se decide con PoliticaCorreo, contra la lista de confianza de la BD.
        var noAutorizados = new List<string>();
        var normalizados = new HashSet<string>();
        foreach (var direccion in direcciones)
        {
            if (await politica.ClasificarAsync(direccion, ct) != TipoDestinatario.ExternoAprobado)
                noAutorizados.Add(direccion);
            else
                normalizados.Add(NormalizadorEmail.Normalizar(direccion));
        }
        if (noAutorizados.Count > 0)
            return ResultadoEnvio.Rechazado(noAutorizados);

        string? messageIdOriginal = null;
        if (respuestaA is not null)
        {
            var original = await Buzon.EnLosQueParticipa(db.Mensajes, remitente.Id).AsNoTracking()
                .Where(m => m.Id == respuestaA).Select(m => new { m.Origen, m.MessageIdSmtp }).FirstOrDefaultAsync(ct);
            if (original is null)
                return ResultadoEnvio.Error("El mensaje al que respondes no existe.", noEncontrado: true);
            if (original.Origen == OrigenMensaje.Interno)
                return ResultadoEnvio.Error("Una respuesta por el correo externo solo puede ser a otro correo externo.");
            messageIdOriginal = original.MessageIdSmtp;
        }

        // Se escribe a la dirección que aprobó administración, no a la variante que haya tecleado el empleado
        var contactos = await db.ContactosExternos
            .Where(c => normalizados.Contains(c.EmailNormalizado) && c.Estado == EstadoContacto.Aprobado)
            .ToListAsync(ct);

        string messageId;
        try
        {
            messageId = await envio.EnviarExternoAsync(remitente, contactos.Select(c => c.Email).ToList(),
                asunto.Trim(), cuerpo ?? "", messageIdOriginal, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "No se ha podido enviar el correo externo del usuario {UsuarioId}", remitente.Id);
            return ResultadoEnvio.ErrorServidor("El servidor de correo no responde. No se ha enviado nada: inténtalo más tarde.");
        }

        var mensaje = new Mensaje
        {
            RemitenteId = remitente.Id,
            Remitente = remitente,
            Origen = OrigenMensaje.Saliente,
            Asunto = asunto.Trim(),
            Cuerpo = cuerpo ?? "",
            Fecha = DateTime.UtcNow,
            MessageIdSmtp = string.IsNullOrEmpty(messageId) ? null : messageId,
            RespuestaAId = respuestaA,
            Destinatarios = contactos.Select(c => new MensajeDestinatario
            {
                ContactoExternoId = c.Id, ContactoExterno = c, DireccionEnvio = c.Email
            }).ToList()
        };
        db.Mensajes.Add(mensaje);
        await db.SaveChangesAsync(ct);
        return ResultadoEnvio.Enviado(mensaje);
    }
}
