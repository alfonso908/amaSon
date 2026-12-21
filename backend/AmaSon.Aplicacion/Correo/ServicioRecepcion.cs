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
/// (amason.empresa+juan@gmail.com → juan): con etiqueta válida → bandeja de entrada de ese trabajador,
/// esté o no aprobado el remitente (uno nuevo queda pendiente en la lista de confianza);
/// sin una etiqueta válida → retenido para administración; de un remitente rechazado → descartado.
/// </summary>
public sealed class ServicioRecepcion(
    AmasonContext bd, BuzonEmpresa buzon, ServicioDestinatarios destinatarios, LectorImap imap, AlmacenAdjuntos almacen,
    ILogger<ServicioRecepcion> log)
{
    // La revisión manual y el proceso periódico comparten buzón y cursor.
    private static readonly SemaphoreSlim Revision = new(1, 1);

    public async Task<int> RevisarTodasAsync(CancellationToken ct = default)
    {
        try { return await RevisarAsync(ct); }
        catch (ExcepcionNegocio ex) { log.LogInformation("Buzón de empresa sin revisar: {Motivo}", ex.Message); return 0; }
    }

    /// <summary>Revisa el buzón de empresa. Devuelve cuántos correos nuevos han llegado.</summary>
    public async Task<int> RevisarAsync(CancellationToken ct = default)
    {
        await Revision.WaitAsync(ct);
        try { return await LeerBuzonAsync(ct); }
        finally { Revision.Release(); }
    }

    private async Task<int> LeerBuzonAsync(CancellationToken ct)
    {
        var (cuenta, password) = await buzon.ParaGmailAsync(ct);
        LecturaImap lectura;
        try
        {
            HashSet<string>? conocidos = null;
            if (imap.UsaPop)
                conocidos = (await bd.Database.SqlQuery<string>($"SELECT uidl AS Value FROM correo_pop WHERE cuenta={cuenta.IdCuentaCorreo}").ToListAsync(ct)).ToHashSet();
            lectura = await imap.LeerNuevosAsync(cuenta.Email, password, cuenta.UltimoUidImap, cuenta.UidValidityImap, ct, conocidos);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogDebug(ex, "IMAP de {Cuenta}", cuenta.Email);
            throw new ExcepcionNegocio(502, "Gmail no ha dejado revisar el buzón de empresa. Pide a administración que compruebe su contraseña de aplicación.");
        }

        var correos = lectura.Correos;
        foreach (var correo in correos.OrderBy(c => c.Uid))
        {
            try
            {
                await ImportarAsync(cuenta, correo, ct);
                if (correo.Uidl is { } uidl)
                    await bd.Database.ExecuteSqlInterpolatedAsync($"INSERT IGNORE INTO correo_pop(cuenta,uidl) VALUES ({cuenta.IdCuentaCorreo},{uidl})", ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogWarning(ex, "No se ha podido guardar el correo {Uid} de {Cuenta}", correo.Uid, cuenta.Email);
                bd.ChangeTracker.Clear();
            }
        }
        await bd.CuentaCorreo.Where(c => c.IdCuentaCorreo == cuenta.IdCuentaCorreo).ExecuteUpdateAsync(c => c
            .SetProperty(x => x.UltimaSincronizacion, DateTime.Now)
            .SetProperty(x => x.UltimoUidImap, lectura.UltimoUid)
            .SetProperty(x => x.UidValidityImap, lectura.UidValidity), ct);
        return correos.Count;
    }

    public async Task ImportarAsync(CuentaCorreo cuenta, CorreoEntrante correo, CancellationToken ct = default)
    {
        var de = ServicioAutenticacion.CorreoBase(correo.DeEmail);
        if (de is null) return;
        if (de == cuenta.EmailBase)
        {
            // Solo se confirma un envío ya autorizado. Nunca se crean destinatarios a partir del From.
            if (correo.MessageId is null) return;
            if (correo.MessageId.StartsWith("<incidencia-", StringComparison.Ordinal))
            {
                await RecibirJustificanteAsync(cuenta, correo, ct);
                return;
            }
            var pendientes = await bd.MensajeDestinatario.Include(d => d.IdUsuarioNavigation)
                .Where(d => d.Carpeta == "pendiente" && d.IdMensajeNavigation.Sentido == "interno"
                    && d.IdMensajeNavigation.MessageId == correo.MessageId).ToListAsync(ct);
            foreach (var d in pendientes)
            {
                if (d.IdUsuarioNavigation?.EtiquetaCorreo is not { } alias ||
                    !(correo.Para ?? []).Contains(BuzonEmpresa.DireccionExterna(cuenta.Email, alias), StringComparer.OrdinalIgnoreCase)) continue;
                d.Carpeta = "entrada";
                bd.RegistroActividad.Add(new RegistroActividad { Accion = "recibir_correo", IdUsuario = d.IdUsuario,
                    TablaAfectada = "mensaje", IdAfectado = d.IdMensaje, Fecha = DateTime.Now, Resultado = "correcto" });
            }
            await bd.SaveChangesAsync(ct);
            return;
        }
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

        // Lo que llega no pasa por la lista de confianza (decidido el 14/12): con una etiqueta válida se
        // entrega aunque el remitente no esté aprobado. La lista solo limita a quién se escribe.
        if (contacto.Estado != "rechazado" && destinatario is not null)
        {
            var entrante = new Mensaje { Sentido = "entrante", IdContactoExterno = contacto.IdContactoExterno, Asunto = asunto, Cuerpo = cuerpo, Fecha = correo.Fecha, MessageId = correo.MessageId, CarpetaRemitente = "enviados",
                IdRespuestaA = await RespondeAAsync(correo.EnRespuestaA, destinatario.Value, ct) };
            entrante.MensajeDestinatario.Add(new MensajeDestinatario { IdUsuario = destinatario.Value });
            await GuardarAdjuntosAsync(correo, a => entrante.Adjunto.Add(a), ct);
            bd.Mensaje.Add(entrante);
            bd.RegistroActividad.Add(new RegistroActividad { Accion = "recibir_correo", IdUsuario = destinatario,
                TablaAfectada = "mensaje", Fecha = DateTime.Now, Resultado = "correcto" });
        }
        else
        {
            var repetido = correo.MessageId is not null && await bd.MensajeRetenido.AnyAsync(r => r.MessageId == correo.MessageId, ct);
            var retenido = new MensajeRetenido
            {
                IdCuentaCorreo = cuenta.IdCuentaCorreo, IdContactoExterno = contacto.IdContactoExterno,
                // Sin etiqueta válida no tiene a quién ir: lo reparte administración.
                // El de un rechazado se guarda ya descartado, con su destinatario para que conste.
                IdDestinatario = contacto.Estado == "rechazado" ? destinatario : null, DireccionPara = Recortar(direccionPara, 150),
                Asunto = asunto, Cuerpo = cuerpo, FechaRecepcion = correo.Fecha, MessageId = repetido ? null : correo.MessageId,
                Estado = contacto.Estado == "rechazado" ? "descartado" : "retenido",
            };
            await GuardarAdjuntosAsync(correo, a => retenido.Adjunto.Add(a), ct);
            bd.MensajeRetenido.Add(retenido);
        }
        await bd.SaveChangesAsync(ct);
    }

    private async Task RecibirJustificanteAsync(CuentaCorreo cuenta, CorreoEntrante correo, CancellationToken ct)
    {
        var partes = correo.MessageId!.Split('-');
        if (partes.Length != 3 || !int.TryParse(partes[1], out var id)
            || await bd.Mensaje.AnyAsync(m => m.MessageId == correo.MessageId, ct)) return;
        var i = await bd.IncidenciaPaquete.FindAsync([id], ct);
        if (i?.FotoUrl == null || i.IdUsuario == null || Justificante.Identificador(id, i.FotoUrl) != correo.MessageId) return;
        var alias = BuzonEmpresa.Etiqueta(cuenta.Email, correo.Para?.FirstOrDefault() ?? "");
        if (alias == null) return;
        var flota = await bd.Empleado.Where(e => e.IdDepartamento == 3 && e.IdUsuarioNavigation.Activo == true
            && e.IdUsuarioNavigation.EtiquetaCorreo == alias).Select(e => (int?)e.IdUsuario).SingleOrDefaultAsync(ct);
        if (flota == null) return;
        // Tanto el enlace como el remitente proceden del registro de reparto, nunca de texto externo.
        var aviso = new Mensaje { Sentido = "interno", IdRemitente = i.IdUsuario, MessageId = correo.MessageId,
            Asunto = $"Entrega fallida · Paquete {i.IdPaquete}", Cuerpo = $"Justificante /logistica/pruebas-entrega?incidencia={id}",
            Fecha = correo.Fecha, CarpetaRemitente = "enviados" };
        aviso.MensajeDestinatario.Add(new MensajeDestinatario { IdUsuario = flota });
        bd.Mensaje.Add(aviso);
        bd.RegistroActividad.Add(new RegistroActividad { Accion = "recibir_correo", IdUsuario = flota,
            TablaAfectada = "incidencia_paquete", IdAfectado = id, Fecha = DateTime.Now, Resultado = "correcto" });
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
