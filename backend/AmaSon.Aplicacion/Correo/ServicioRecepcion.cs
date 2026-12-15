using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AmaSon.Aplicacion.Correo;

/// <summary>
/// Trae por IMAP los correos nuevos del buzón de empresa y los reparte por la etiqueta de la dirección
/// (amason.empresa+juan@gmail.com → juan): de un contacto aprobado → bandeja de entrada de ese trabajador;
/// de cualquier otro, o sin una etiqueta válida → retenido en pendientes.
/// </summary>
public sealed class ServicioRecepcion(
    AmasonContext bd, BuzonEmpresa buzon, ServicioDestinatarios destinatarios, LectorImap imap, AlmacenAdjuntos almacen,
    ILogger<ServicioRecepcion> log)
{
    public async Task<int> RevisarTodasAsync(CancellationToken ct = default)
    {
        try { return await RevisarAsync(ct); }
        catch (ExcepcionNegocio ex) { log.LogInformation("Buzón de empresa sin revisar: {Motivo}", ex.Message); return 0; }
    }

    /// <summary>Revisa el buzón de empresa. Devuelve cuántos correos nuevos han llegado.</summary>
    public async Task<int> RevisarAsync(CancellationToken ct = default)
    {
        var (cuenta, password) = await buzon.ParaGmailAsync(ct);
        IReadOnlyList<CorreoEntrante> correos;
        try
        {
            correos = await imap.LeerNuevosAsync(cuenta.Email, password, cuenta.UltimoUidImap, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogDebug(ex, "IMAP de {Cuenta}", cuenta.Email);
            throw new ExcepcionNegocio(502, "Gmail no ha dejado revisar el buzón de empresa. Pide a administración que compruebe su contraseña de aplicación.");
        }

        foreach (var correo in correos.OrderBy(c => c.Uid))
        {
            try { await ImportarAsync(cuenta, correo, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "No se ha podido guardar el correo {Uid} de {Cuenta}", correo.Uid, cuenta.Email);
                bd.ChangeTracker.Clear();
            }
        }
        await bd.CuentaCorreo.Where(c => c.IdCuentaCorreo == cuenta.IdCuentaCorreo).ExecuteUpdateAsync(c => c
            .SetProperty(x => x.UltimaSincronizacion, DateTime.Now)
            .SetProperty(x => x.UltimoUidImap, correos.Count > 0 ? correos.Max(x => x.Uid) : cuenta.UltimoUidImap), ct);
        return correos.Count;
    }

    public async Task ImportarAsync(CuentaCorreo cuenta, CorreoEntrante correo, CancellationToken ct = default)
    {
        var de = ServicioAutenticacion.CorreoBase(correo.DeEmail);
        if (de is null || de == cuenta.EmailBase) return;   // lo que el propio buzón se manda no se reparte
        // @amason.com no existe fuera de la aplicación: si llega por IMAP, el remitente es falso
        if (de.EndsWith("@amason.com", StringComparison.Ordinal))
        {
            log.LogWarning("Correo ignorado: remitente falso {De} (Message-ID {MessageId})", de, correo.MessageId);
            return;
        }
        var asunto = Recortar(correo.Asunto, 200);
        var cuerpo = Recortar(correo.Cuerpo, 60000);

        // A quién iba: la primera dirección del buzón con etiqueta. Si no hay, se queda sin destinatario.
        var direccionPara = (correo.Para ?? []).FirstOrDefault(d => BuzonEmpresa.Etiqueta(cuenta.Email, d) is not null) ?? cuenta.Email;
        var etiqueta = BuzonEmpresa.Etiqueta(cuenta.Email, direccionPara);
        int? destinatario = etiqueta is null ? null
            : await destinatarios.ConCorreoExterno().Where(u => u.EtiquetaCorreo == etiqueta).Select(u => (int?)u.IdUsuario).FirstOrDefaultAsync(ct);

        // El mismo correo puede llegar varias veces (varios trabajadores en copia): se añade el destinatario
        var existente = correo.MessageId is null ? null
            : await bd.Mensaje.Include(m => m.MensajeDestinatario).FirstOrDefaultAsync(m => m.MessageId == correo.MessageId, ct);
        if (existente is not null)
        {
            if (existente.Sentido == "entrante" && destinatario is { } d && existente.MensajeDestinatario.All(x => x.IdUsuario != d))
            {
                existente.MensajeDestinatario.Add(new MensajeDestinatario { IdUsuario = d });
                await bd.SaveChangesAsync(ct);
            }
            return;
        }

        var contacto = await bd.ContactoExterno.FirstOrDefaultAsync(c => c.EmailBase == de, ct);
        if (contacto is null)
        {
            var usuario = await bd.Usuario.AsNoTracking().Include(u => u.Cliente).FirstOrDefaultAsync(u => u.EmailBase == de, ct);
            contacto = new ContactoExterno
            {
                Email = correo.DeEmail.Trim().ToLowerInvariant(), Nombre = Recortar(correo.DeNombre, 150) is { Length: > 0 } n ? n : null,
                Origen = "correo_recibido", IdCliente = usuario?.Cliente?.IdCliente, IdUsuario = usuario?.Cliente is null ? usuario?.IdUsuario : null,
                Estado = "pendiente", FechaAlta = DateTime.Now,
            };
            bd.ContactoExterno.Add(contacto);
            await bd.SaveChangesAsync(ct);
        }

        if (contacto.Estado == "aprobado" && destinatario is not null)
        {
            var entrante = new Mensaje { Sentido = "entrante", IdContactoExterno = contacto.IdContactoExterno, Asunto = asunto, Cuerpo = cuerpo, Fecha = correo.Fecha, MessageId = correo.MessageId, CarpetaRemitente = "enviados",
                IdRespuestaA = await RespondeAAsync(correo.EnRespuestaA, destinatario.Value, ct) };
            entrante.MensajeDestinatario.Add(new MensajeDestinatario { IdUsuario = destinatario.Value });
            await GuardarAdjuntosAsync(correo, a => entrante.Adjunto.Add(a), ct);
            bd.Mensaje.Add(entrante);
        }
        else
        {
            var repetido = correo.MessageId is not null && await bd.MensajeRetenido.AnyAsync(r => r.MessageId == correo.MessageId, ct);
            var retenido = new MensajeRetenido
            {
                IdCuentaCorreo = cuenta.IdCuentaCorreo, IdContactoExterno = contacto.IdContactoExterno,
                // De un contacto aprobado solo se retiene si no tiene a quién ir: lo reparte administración
                IdDestinatario = contacto.Estado == "aprobado" ? null : destinatario, DireccionPara = Recortar(direccionPara, 150),
                Asunto = asunto, Cuerpo = cuerpo, FechaRecepcion = correo.Fecha, MessageId = repetido ? null : correo.MessageId,
                Estado = contacto.Estado == "rechazado" ? "descartado" : "retenido",
            };
            await GuardarAdjuntosAsync(correo, a => retenido.Adjunto.Add(a), ct);
            bd.MensajeRetenido.Add(retenido);
        }
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>El correo externo de ese trabajador al que responde, si lo hay: así queda en el mismo hilo.</summary>
    private async Task<int?> RespondeAAsync(string? enRespuestaA, int trabajador, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(enRespuestaA) ? null
        : await bd.Mensaje.Where(m => m.MessageId == enRespuestaA.Trim() && m.Sentido != "interno" && !m.Borrador
                && (m.IdRemitente == trabajador || m.MensajeDestinatario.Any(d => d.IdUsuario == trabajador)))
            .Select(m => (int?)m.IdMensaje).FirstOrDefaultAsync(ct);

    private async Task GuardarAdjuntosAsync(CorreoEntrante correo, Action<Adjunto> anadir, CancellationToken ct)
    {
        foreach (var a in correo.Adjuntos)
        {
            var nombre = Path.GetFileName(a.Nombre) is { Length: > 0 } n ? Recortar(n, 150) : "adjunto";
            using var contenido = new MemoryStream(a.Contenido);
            anadir(new Adjunto { NombreFichero = nombre, TipoMime = MimeKit.MimeTypes.GetMimeType(nombre), TamanoBytes = a.Contenido.LongLength, RutaFichero = await almacen.GuardarAsync(contenido, nombre, ct) });
        }
    }

    private static string Recortar(string? texto, int max) => texto is null ? "" : texto.Length <= max ? texto : texto[..max];
}
