using System.Net;
using System.Text.RegularExpressions;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Amason.Api.Correo;

public class OpcionesImap
{
    public bool Activo { get; set; }                  // false en desarrollo (Mailpit no tiene IMAP)
    public string Host { get; set; } = "imap.gmail.com";
    public int Puerto { get; set; } = 993;
    public bool UsarSsl { get; set; } = true;
    public string Carpeta { get; set; } = "INBOX";
    public int IntervaloSegundos { get; set; } = 60;
    public int MaximoPorVuelta { get; set; } = 50;
}

// Lee por IMAP la bandeja de la cuenta de empresa con su contraseña de aplicación (user-secrets).
public partial class LectorImap(
    IOptions<OpcionesImap> opcionesImap,
    IOptions<OpcionesCuentaEmpresa> opcionesCuenta,
    ILogger<LectorImap> log) : ILectorCorreo
{
    public async Task<int> ProcesarNoLeidosAsync(Func<CorreoRecibido, CancellationToken, Task> procesar,
        CancellationToken ct = default)
    {
        var o = opcionesImap.Value;
        var cuenta = opcionesCuenta.Value;
        if (string.IsNullOrEmpty(cuenta.PasswordAplicacion))
            throw new InvalidOperationException(
                "Falta CuentaEmpresa:PasswordAplicacion. Ponedla con dotnet user-secrets, nunca en Git.");

        using var imap = new ImapClient();
        await imap.ConnectAsync(o.Host, o.Puerto, o.UsarSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, ct);
        await imap.AuthenticateAsync(cuenta.Email, cuenta.PasswordAplicacion, ct);

        var carpeta = await imap.GetFolderAsync(o.Carpeta, ct);
        await carpeta.OpenAsync(FolderAccess.ReadWrite, ct);

        var procesados = 0;
        foreach (var uid in (await carpeta.SearchAsync(SearchQuery.NotSeen, ct)).Take(o.MaximoPorVuelta))
        {
            var mime = await carpeta.GetMessageAsync(uid, ct); // no lo marca como leído (BODY.PEEK)
            var correo = Convertir(mime);
            try
            {
                if (correo is not null)
                    await procesar(correo, ct);
                else
                    log.LogWarning("Correo sin remitente ignorado (UID {Uid})", uid);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Se queda sin leer y se reintenta en la siguiente vuelta
                log.LogError(ex, "No se ha podido procesar el correo con UID {Uid}", uid);
                continue;
            }
            await carpeta.StoreAsync(uid, new StoreFlagsRequest(StoreAction.Add, MessageFlags.Seen) { Silent = true }, ct);
            procesados++;
        }

        await imap.DisconnectAsync(true, ct);
        return procesados;
    }

    // Separado de la conexión para poder probarlo sin servidor. Null si no tiene remitente.
    public static CorreoRecibido? Convertir(MimeMessage mime)
    {
        var de = mime.From.Mailboxes.FirstOrDefault();
        if (de is null || string.IsNullOrWhiteSpace(de.Address))
            return null;

        // Delivered-To primero: es la dirección exacta (con etiqueta) a la que Gmail lo entregó
        var para = mime.Headers.Where(h => h.Field.Equals("Delivered-To", StringComparison.OrdinalIgnoreCase))
            .Select(h => h.Value.Trim())
            .Concat(mime.To.Mailboxes.Select(m => m.Address))
            .Concat(mime.Cc.Mailboxes.Select(m => m.Address))
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new CorreoRecibido(
            de.Address,
            string.IsNullOrWhiteSpace(de.Name) ? null : de.Name,
            para,
            mime.Subject ?? "",
            mime.TextBody ?? HtmlATexto(mime.HtmlBody) ?? "",
            mime.Date == DateTimeOffset.MinValue ? DateTime.UtcNow : mime.Date.UtcDateTime,
            mime.MessageId,
            mime.InReplyTo ?? mime.References.LastOrDefault());
    }

    // El cuerpo se guarda SIEMPRE como texto: del HTML solo se queda el texto (sin scripts ni etiquetas).
    public static string? HtmlATexto(string? html)
    {
        if (html is null) return null;
        var texto = BloquesSinTexto().Replace(html, "");
        texto = SaltosDeLinea().Replace(texto, "\n");
        texto = Etiquetas().Replace(texto, "");
        texto = WebUtility.HtmlDecode(texto);
        return VariasLineasVacias().Replace(texto, "\n\n").Trim();
    }

    [GeneratedRegex(@"<(script|style|head)[^>]*>.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex BloquesSinTexto();

    [GeneratedRegex(@"<br\s*/?>|</(p|div|tr|li|h[1-6])\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex SaltosDeLinea();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Etiquetas();

    [GeneratedRegex(@"\n\s*\n(\s*\n)+")]
    private static partial Regex VariasLineasVacias();
}

// Cada IntervaloSegundos lee la bandeja de la empresa y pasa cada correo a RecepcionCorreo.
// Solo funciona con Imap:Activo = true (en producción, con la cuenta real de Gmail).
public class ServicioImap(IServiceScopeFactory scopes, IOptions<OpcionesImap> opciones, ILogger<ServicioImap> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var o = opciones.Value;
        if (!o.Activo)
        {
            log.LogInformation("Lectura por IMAP desactivada (Imap:Activo = false)");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                var lector = scope.ServiceProvider.GetRequiredService<ILectorCorreo>();
                await lector.ProcesarNoLeidosAsync(async (correo, ct) =>
                {
                    // Un scope (y un DbContext) por correo: si uno falla, no arrastra al siguiente
                    using var porCorreo = scopes.CreateScope();
                    var resultado = await porCorreo.ServiceProvider.GetRequiredService<RecepcionCorreo>().ProcesarAsync(correo, ct);
                    log.LogInformation("Correo recibido: {Resultado}", resultado);
                }, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Error al leer la bandeja de la cuenta de empresa");
            }

            try { await Task.Delay(TimeSpan.FromSeconds(Math.Max(10, o.IntervaloSegundos)), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
