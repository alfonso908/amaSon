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
    IReadOnlyList<AdjuntoEntrante> Adjuntos, IReadOnlyList<string>? Para = null, string? EnRespuestaA = null)
{
    public string? Uidl { get; init; }
}

/// <summary>
/// Lo leído en una revisión, y lo que hay que guardar en cuenta_correo para la siguiente:
/// el UIDVALIDITY del buzón y el UID del último mensaje ya visto.
/// </summary>
public sealed record LecturaImap(IReadOnlyList<CorreoEntrante> Correos, long UidValidity, long? UltimoUid);

/// <summary>Lee por IMAP los correos nuevos de la bandeja de entrada de una cuenta de Gmail.</summary>
public class LectorImap(IOptions<OpcionesCorreo> opciones)
{
    /// <summary>
    /// Desde qué UID seguir leyendo. Los UID solo valen dentro de un mismo UIDVALIDITY: si el guardado no
    /// es el del buzón (otro buzón, o datos de ejemplo cargados a mano), o el contador va por delante del
    /// buzón (apunta a mensajes que no existen), no sirve y se empieza de cero (null: los dos últimos días).
    /// Si no, nunca llegaría nada: se pedirían para siempre mensajes que no existen.
    /// </summary>
    public static long? DesdeUid(long? ultimoUid, long? uidValidityGuardado, long uidValidityBuzon, long? uidSiguiente)
    {
        if (ultimoUid is null) return null;
        if (uidValidityGuardado is { } v && v != uidValidityBuzon) return null;
        if (uidSiguiente is { } s && ultimoUid >= s) return null;
        return ultimoUid;
    }

    public bool UsaPop => !string.IsNullOrEmpty(opciones.Value.PopHost);

    /// <param name="ultimoUid">Último mensaje ya leído. Si es null (cuenta nueva), solo se leen los de los dos últimos días.</param>
    /// <param name="uidValidity">UIDVALIDITY con el que se guardó ultimoUid (null si no se sabe).</param>
    public virtual async Task<LecturaImap> LeerNuevosAsync(string cuenta, string passwordApp, long? ultimoUid, long? uidValidity,
        CancellationToken ct = default, HashSet<string>? yaLeidos = null)
    {
        if (opciones.Value.PopHost is { Length: > 0 } host)
        {
            using var pop = new MailKit.Net.Pop3.Pop3Client();
            var local = opciones.Value.LaboratorioLocal && host == "127.0.0.1";
            await pop.ConnectAsync(host, opciones.Value.PopPuerto, !local, ct);
            await pop.AuthenticateAsync(cuenta, passwordApp, ct);
            var nuevos = new List<CorreoEntrante>();
            var ids = await pop.GetMessageUidsAsync(ct);
            // POP3 conserva los mensajes. El UIDL es estable aunque cambien sus posiciones.
            for (var i = 0; i < ids.Count; i++)
            {
                if (yaLeidos?.Contains(ids[i]) == true) continue;
                var mensaje = await pop.GetMessageAsync(i, ct);
                if (mensaje.From.Mailboxes.FirstOrDefault() is not { } origen) continue;
                nuevos.Add(new CorreoEntrante(i + 1, mensaje.MessageId is null ? null : $"<{mensaje.MessageId}>",
                    origen.Address, origen.Name, mensaje.Subject ?? "(sin asunto)", TextoPlano(mensaje),
                    mensaje.Date.LocalDateTime, await AdjuntosDeAsync(mensaje, ct), Destinos(mensaje),
                    mensaje.InReplyTo is null ? null : $"<{mensaje.InReplyTo}>") { Uidl = ids[i] });
            }
            await pop.DisconnectAsync(true, ct);
            return new LecturaImap(nuevos, uidValidity ?? 0, ultimoUid);
        }
        using var imap = new ImapClient();
        await imap.ConnectAsync(opciones.Value.ImapHost, opciones.Value.ImapPuerto,
            !(opciones.Value.LaboratorioLocal && opciones.Value.ImapHost == "127.0.0.1"), ct);
        await imap.AuthenticateAsync(cuenta, passwordApp, ct);
        await imap.Inbox.OpenAsync(FolderAccess.ReadOnly, ct);

        var validezBuzon = (long)imap.Inbox.UidValidity;
        long? siguiente = imap.Inbox.UidNext?.Id;   // Gmail siempre lo da; si no, no se comprueba
        ultimoUid = DesdeUid(ultimoUid, uidValidity, validezBuzon, siguiente);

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
            var adjuntos = await AdjuntosDeAsync(m, ct);
            correos.Add(new CorreoEntrante(uid.Id, m.MessageId is null ? null : $"<{m.MessageId}>", de.Address, de.Name,
                m.Subject ?? "(sin asunto)", TextoPlano(m), m.Date.LocalDateTime, adjuntos, Destinos(m),
                m.InReplyTo is null ? null : $"<{m.InReplyTo}>"));
        }
        await imap.DisconnectAsync(true, ct);

        // Si se empezó de cero y no ha llegado nada, se guarda el último UID que tiene el buzón:
        // lo de antes ya se ha mirado y no se vuelve a buscar
        long? ultimoVisto = correos.Count > 0 ? correos.Max(c => c.Uid)
            : ultimoUid ?? (siguiente is { } s ? Math.Max(0, s - 1) : null);
        return new LecturaImap(correos, validezBuzon, ultimoVisto);
    }

    /// <summary>Los adjuntos de un correo que ya se leyó, por su Message-ID, buscándolo en todo el buzón. Vacío si ya no está.</summary>
    public virtual async Task<IReadOnlyList<AdjuntoEntrante>> AdjuntosAsync(string cuenta, string passwordApp, string messageId, CancellationToken ct = default)
    {
        using var imap = new ImapClient();
        await imap.ConnectAsync(opciones.Value.ImapHost, opciones.Value.ImapPuerto,
            !(opciones.Value.LaboratorioLocal && opciones.Value.ImapHost == "127.0.0.1"), ct);
        await imap.AuthenticateAsync(cuenta, passwordApp, ct);
        var todos = imap.Capabilities.HasFlag(ImapCapabilities.SpecialUse) ? imap.GetFolder(SpecialFolder.All) : null;
        var carpeta = todos ?? imap.Inbox!;
        await carpeta.OpenAsync(FolderAccess.ReadOnly, ct);
        var uids = await carpeta.SearchAsync(SearchQuery.HeaderContains("Message-ID", messageId), ct);
        var adjuntos = uids.Count == 0 ? [] : await AdjuntosDeAsync(await carpeta.GetMessageAsync(uids[0], ct), ct);
        await imap.DisconnectAsync(true, ct);
        return adjuntos;
    }

    private static async Task<List<AdjuntoEntrante>> AdjuntosDeAsync(MimeMessage m, CancellationToken ct)
    {
        var adjuntos = new List<AdjuntoEntrante>();
        foreach (var parte in m.Attachments.OfType<MimePart>())
        {
            if (parte.Content is null) continue;   // un adjunto sin contenido no se puede abrir
            using var ms = new MemoryStream();
            await parte.Content.DecodeToAsync(ms, ct);
            adjuntos.Add(new AdjuntoEntrante(parte.FileName ?? "adjunto", ms.ToArray()));
        }
        return adjuntos;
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
