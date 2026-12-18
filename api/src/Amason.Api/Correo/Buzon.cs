using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Correo;

// Lo que comparten el correo interno y el externo: qué mensajes son de un usuario y los hilos.
public static class Buzon
{
    // Mensajes en los que participa el usuario: los escribió o los recibió.
    public static IQueryable<Mensaje> EnLosQueParticipa(IQueryable<Mensaje> mensajes, int usuarioId) =>
        mensajes.Where(m => m.RemitenteId == usuarioId || m.Destinatarios.Any(d => d.UsuarioId == usuarioId));

    // Todo el hilo de un mensaje (desde el primero hasta la última respuesta), solo con los
    // mensajes de "visibles", ordenado por fecha. Vacío si el mensaje no está en "visibles".
    public static async Task<List<Mensaje>> HiloAsync(AmasonDbContext db, IQueryable<Mensaje> visibles, int mensajeId,
        CancellationToken ct = default)
    {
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

    // Con remitente y destinatarios (empleados o contactos externos) para poder mostrarlo.
    public static IQueryable<Mensaje> ConDetalles(IQueryable<Mensaje> consulta) => consulta
        .Include(m => m.Remitente)
        .Include(m => m.ContactoExterno)
        .Include(m => m.Destinatarios).ThenInclude(d => d.Usuario)
        .Include(m => m.Destinatarios).ThenInclude(d => d.ContactoExterno);

    // Lo que hay que hacer con las direcciones del "Para": quitar vacías y espacios.
    public static List<string> Limpiar(IEnumerable<string>? para) =>
        (para ?? []).Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).ToList();
}

// Resultado de enviar un mensaje (interno o externo).
//   NoAutorizados: destinatarios que no valen (no se ha enviado nada)
//   NoEncontrado:  el mensaje al que responde no existe o no es suyo (404)
//   FalloServidor: el servidor de correo no ha respondido (no se ha guardado nada)
public record ResultadoEnvio(Mensaje? Mensaje, IReadOnlyList<string> NoAutorizados, string? Problema,
    bool NoEncontrado = false, bool FalloServidor = false)
{
    public static ResultadoEnvio Enviado(Mensaje m) => new(m, [], null);
    public static ResultadoEnvio Rechazado(List<string> noAutorizados) => new(null, noAutorizados, null);
    public static ResultadoEnvio Error(string problema, bool noEncontrado = false) => new(null, [], problema, noEncontrado);
    public static ResultadoEnvio ErrorServidor(string problema) => new(null, [], problema, FalloServidor: true);
}
