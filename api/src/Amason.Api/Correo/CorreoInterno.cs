using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Correo;

// Correo interno: un chat con forma de correo entre cuentas amaSón. Solo existe en nuestra BD,
// nunca pasa por Gmail. Lo usan todas las cuentas amaSón activas (repartidores incluidos);
// los puntos de recogida no.
public class CorreoInterno(AmasonDbContext db, PoliticaCorreo politica)
{
    public const int MaximoDestinatarios = 50;

    // ¿Puede esta cuenta usar el correo interno?
    public static bool PuedeUsarlo(Usuario? usuario) =>
        usuario is { Activo: true, TipoEmail: TipoEmail.Amason };

    // Mensajes internos en los que participa el usuario (los escribió o los recibió).
    // TODA consulta de mensajes internos de un usuario parte de aquí: así nadie ve los de otro.
    public IQueryable<Mensaje> Visibles(int usuarioId) =>
        Buzon.EnLosQueParticipa(db.Mensajes.Where(m => m.Origen == OrigenMensaje.Interno), usuarioId);

    // Envía un mensaje. El remitente es siempre el usuario autenticado.
    // Si algún destinatario no es una cuenta amaSón activa, no se envía NADA y se devuelve la lista.
    public async Task<ResultadoEnvio> EnviarAsync(Usuario remitente, IReadOnlyCollection<string> para,
        string asunto, string? cuerpo, int? respuestaA, CancellationToken ct = default)
    {
        if (!PuedeUsarlo(remitente))
            return ResultadoEnvio.Error("Tu cuenta no puede usar el correo interno.");

        var direcciones = Buzon.Limpiar(para);
        if (direcciones.Count == 0)
            return ResultadoEnvio.Error("Indica al menos un destinatario.");
        if (direcciones.Count > MaximoDestinatarios)
            return ResultadoEnvio.Error($"Como mucho {MaximoDestinatarios} destinatarios.");

        // Cada dirección se decide con PoliticaCorreo, contra la BD (nunca por cómo está escrita).
        var noAutorizados = new List<string>();
        var normalizados = new HashSet<string>();
        foreach (var direccion in direcciones)
        {
            if (await politica.ClasificarAsync(direccion, ct) != TipoDestinatario.Interno)
                noAutorizados.Add(direccion);
            else
                normalizados.Add(NormalizadorEmail.Normalizar(direccion)); // sin repetidos
        }
        if (noAutorizados.Count > 0)
            return ResultadoEnvio.Rechazado(noAutorizados);

        if (respuestaA is not null)
        {
            var original = await Buzon.EnLosQueParticipa(db.Mensajes, remitente.Id).AsNoTracking()
                .Where(m => m.Id == respuestaA).Select(m => new { m.Origen }).FirstOrDefaultAsync(ct);
            // Si no participa en ese mensaje, como si no existiera (no se revela que existe)
            if (original is null)
                return ResultadoEnvio.Error("El mensaje al que respondes no existe.", noEncontrado: true);
            if (original.Origen != OrigenMensaje.Interno)
                return ResultadoEnvio.Error("Una respuesta por el correo interno solo puede ser a otro mensaje interno.");
        }

        var destinatarios = await db.Usuarios
            .Where(u => normalizados.Contains(u.EmailNormalizado) && u.TipoEmail == TipoEmail.Amason && u.Activo)
            .ToListAsync(ct);

        var mensaje = new Mensaje
        {
            RemitenteId = remitente.Id,
            Remitente = remitente,
            Origen = OrigenMensaje.Interno,
            Asunto = asunto.Trim(),
            Cuerpo = cuerpo ?? "",
            Fecha = DateTime.UtcNow,
            RespuestaAId = respuestaA,
            Destinatarios = destinatarios.Select(u => new MensajeDestinatario
            {
                UsuarioId = u.Id, Usuario = u, DireccionEnvio = u.Email
            }).ToList()
        };
        db.Mensajes.Add(mensaje);
        await db.SaveChangesAsync(ct);
        return ResultadoEnvio.Enviado(mensaje);
    }

    public Task<List<Mensaje>> HiloAsync(int mensajeId, int usuarioId, CancellationToken ct = default) =>
        Buzon.HiloAsync(db, Visibles(usuarioId), mensajeId, ct);
}
