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
    // TODA consulta de mensajes de un usuario parte de aquí: así nadie ve los de otro.
    public IQueryable<Mensaje> Visibles(int usuarioId) => db.Mensajes
        .Where(m => m.Origen == OrigenMensaje.Interno &&
                    (m.RemitenteId == usuarioId || m.Destinatarios.Any(d => d.UsuarioId == usuarioId)));

    // Envía un mensaje. El remitente es siempre el usuario autenticado.
    // Si algún destinatario no es una cuenta amaSón activa, no se envía NADA y se devuelve la lista.
    public async Task<ResultadoEnvioInterno> EnviarAsync(Usuario remitente, IReadOnlyCollection<string> para,
        string asunto, string? cuerpo, int? respuestaA, CancellationToken ct = default)
    {
        if (!PuedeUsarlo(remitente))
            return ResultadoEnvioInterno.Error("Tu cuenta no puede usar el correo interno.");

        var direcciones = para.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).ToList();
        if (direcciones.Count == 0)
            return ResultadoEnvioInterno.Error("Indica al menos un destinatario.");
        if (direcciones.Count > MaximoDestinatarios)
            return ResultadoEnvioInterno.Error($"Como mucho {MaximoDestinatarios} destinatarios.");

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
            return ResultadoEnvioInterno.Rechazado(noAutorizados);

        if (respuestaA is not null)
        {
            var original = await db.Mensajes.AsNoTracking()
                .Where(m => m.Id == respuestaA)
                .Select(m => new { m.Origen, Visible = m.RemitenteId == remitente.Id || m.Destinatarios.Any(d => d.UsuarioId == remitente.Id) })
                .FirstOrDefaultAsync(ct);
            // Si no participa en ese mensaje, como si no existiera (no se revela que existe)
            if (original is null || !original.Visible)
                return ResultadoEnvioInterno.Error("El mensaje al que respondes no existe.", noEncontrado: true);
            if (original.Origen != OrigenMensaje.Interno)
                return ResultadoEnvioInterno.Error("Una respuesta por el correo interno solo puede ser a otro mensaje interno.");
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
            Destinatarios = destinatarios.Select(u => new MensajeDestinatario { UsuarioId = u.Id, Usuario = u }).ToList()
        };
        db.Mensajes.Add(mensaje);
        await db.SaveChangesAsync(ct);
        return ResultadoEnvioInterno.Enviado(mensaje);
    }

    // Todo el hilo de un mensaje (desde el primero hasta la última respuesta), solo con los
    // mensajes en los que participa el usuario, ordenado por fecha. Vacío si no puede verlo.
    public async Task<List<Mensaje>> HiloAsync(int mensajeId, int usuarioId, CancellationToken ct = default)
    {
        var visibles = Visibles(usuarioId);
        if (!await visibles.AnyAsync(m => m.Id == mensajeId, ct))
            return [];

        // Subir hasta el primer mensaje del hilo
        var raiz = mensajeId;
        for (var i = 0; i < 1000; i++) // límite por si algún dato estuviera mal y hubiera un ciclo
        {
            var padre = await db.Mensajes.Where(m => m.Id == raiz).Select(m => m.RespuestaAId).FirstAsync(ct);
            if (padre is null) break;
            raiz = padre.Value;
        }

        // Bajar por todas las respuestas
        var hilo = new HashSet<int> { raiz };
        var nivel = new List<int> { raiz };
        while (nivel.Count > 0 && hilo.Count < 10_000)
        {
            nivel = await db.Mensajes
                .Where(m => m.RespuestaAId != null && nivel.Contains(m.RespuestaAId.Value))
                .Select(m => m.Id).ToListAsync(ct);
            nivel.RemoveAll(id => !hilo.Add(id));
        }

        return await ConDetalles(visibles.Where(m => hilo.Contains(m.Id)))
            .OrderBy(m => m.Fecha).ThenBy(m => m.Id)
            .ToListAsync(ct);
    }

    public static IQueryable<Mensaje> ConDetalles(IQueryable<Mensaje> consulta) => consulta
        .Include(m => m.Remitente)
        .Include(m => m.Destinatarios).ThenInclude(d => d.Usuario);
}

public record ResultadoEnvioInterno(Mensaje? Mensaje, IReadOnlyList<string> NoAutorizados, string? Problema, bool NoEncontrado)
{
    public static ResultadoEnvioInterno Enviado(Mensaje m) => new(m, [], null, false);
    public static ResultadoEnvioInterno Rechazado(List<string> noAutorizados) => new(null, noAutorizados, null, false);
    public static ResultadoEnvioInterno Error(string problema, bool noEncontrado = false) => new(null, [], problema, noEncontrado);
}
