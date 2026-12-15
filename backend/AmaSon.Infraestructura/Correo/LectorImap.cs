using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using Microsoft.Extensions.Options;
using MimeKit;
using MimeKit.Text;

namespace AmaSon.Infraestructura.Correo;

public sealed record AdjuntoEntrante(string Nombre, byte[] Contenido);

public sealed record CorreoEntrante(
    long Uid, string? MessageId, string DeEmail, string? DeNombre, string Asunto, string Cuerpo, DateTime Fecha,
    IReadOnlyList<AdjuntoEntrante> Adjuntos, IReadOnlyList<string>? Para = null, string? EnRespuestaA = null);

/// <summary>Lee por IMAP los correos nuevos de la bandeja de entrada de una cuenta de Gmail.</summary>
public class LectorImap(IOptions<OpcionesCorreo> opciones)
{
    /// <param name="ultimoUid">Último mensaje ya leído. Si es null (cuenta nueva), solo se leen los de los dos últimos días.</param>
    public virtual async Task<IReadOnlyList<CorreoEntrante>> LeerNuevosAsync(string cuenta, string passwordApp, long? ultimoUid, CancellationToken ct = default)
    {
        using var imap = new ImapClient();
        await imap.ConnectAsync(opciones.Value.ImapHost, opciones.Value.ImapPuerto, true, ct);
        await imap.AuthenticateAsync(cuenta, passwordApp, ct);
        await imap.Inbox.OpenAsync(FolderAccess.ReadOnly, ct);

        SearchQuery consulta = ultimoUid is { } u
            ? SearchQuery.Uids(new UniqueIdRange(new UniqueId((uint)u + 1), UniqueId.MaxValue))
            : SearchQuery.DeliveredAfter(DateTime.Today.AddDays(-2));
        var uids = (await imap.Inbox.SearchAsync(consulta, ct)).Where(x => ultimoUid is null || x.Id > ultimoUid).ToList();

        var correos = new List<CorreoEntrante>();
        foreach (var uid in uids)
        {
            var m = await imap.Inbox.GetMessageAsync(uid, ct);
            var de = m.From.Mailboxes.FirstOrDefault();
            if (de is null) continue;
            var adjuntos = new List<AdjuntoEntrante>();
            foreach (var parte in m.Attachments.OfType<MimePart>())
            {
                using var ms = new MemoryStream();
                await parte.Content.DecodeToAsync(ms, ct);
                adjuntos.Add(new AdjuntoEntrante(parte.FileName ?? "adjunto", ms.ToArray()));
            }
            correos.Add(new CorreoEntrante(uid.Id, m.MessageId is null ? null : $"<{m.MessageId}>", de.Address, de.Name,
                m.Subject ?? "(sin asunto)", TextoPlano(m), m.Date.LocalDateTime, adjuntos, Destinos(m),
                m.InReplyTo is null ? null : $"<{m.InReplyTo}>"));
        }
        await imap.DisconnectAsync(true, ct);
        return correos;
    }

    /// <summary>Direcciones a las que iba: Delivered-To (la de verdad, también en copia oculta), Para y Copia.</summary>
    private static List<string> Destinos(MimeMessage m) =>
        m.Headers.Where(h => h.Field == "Delivered-To").Select(h => h.Value.Trim())
            .Concat(m.To.Mailboxes.Concat(m.Cc.Mailboxes).Select(x => x.Address))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Solo texto: si el correo viene en HTML se le quitan las etiquetas. Nunca se guarda HTML.</summary>
    private static string TextoPlano(MimeMessage m) => m.TextBody ?? (m.HtmlBody is { } html ? SinEtiquetas(html) : "");

    private static readonly HashSet<string> Bloques = ["p", "br", "div", "li", "tr", "h1", "h2", "h3", "h4", "blockquote"];

    public static string SinEtiquetas(string html)
    {
        var texto = new System.Text.StringBuilder();
        var tokens = new HtmlTokenizer(new StringReader(html));
        var oculto = 0;   // dentro de <script>, <style> o <head> no hay texto que mostrar
        while (tokens.ReadNextToken(out var token))
        {
            if (token is HtmlTagToken etiqueta)
            {
                if (etiqueta.Name is "script" or "style" or "head")
                    oculto = Math.Max(0, oculto + (etiqueta.IsEndTag ? -1 : etiqueta.IsEmptyElement ? 0 : 1));
                else if (Bloques.Contains(etiqueta.Name) && texto.Length > 0 && texto[^1] != '\n')
                    texto.Append('\n');
            }
            else if (token is HtmlDataToken datos && oculto == 0)
                texto.Append(datos.Data);
        }
        return texto.ToString().Trim();
    }
}
