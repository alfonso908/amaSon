using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Seguridad;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AmaSon.Aplicacion.Correo;

/// <summary>
/// Trae por IMAP los correos nuevos de cada cuenta y los reparte:
/// de un trabajador o de un contacto aprobado → bandeja de entrada; de cualquier otro → retenido en pendientes.
/// </summary>
public sealed class ServicioRecepcion(
    AmasonContext bd, CifradoCorreo cifrado, LectorImap imap, AlmacenAdjuntos almacen, ILogger<ServicioRecepcion> log)
{
    public async Task<int> RevisarTodasAsync(CancellationToken ct = default)
    {
        var ids = await bd.CuentaCorreo.Where(c => c.Activa != false && c.IdUsuarioNavigation.Activo != false)
            .Select(c => c.IdUsuario).ToListAsync(ct);
        var nuevos = 0;
        foreach (var id in ids)
        {
            try { nuevos += await RevisarAsync(id, ct); }
            catch (ExcepcionNegocio ex) { log.LogInformation("Correo del usuario {Id} sin revisar: {Motivo}", id, ex.Message); }
        }
        return nuevos;
    }

    /// <summary>Revisa la cuenta de un trabajador. Devuelve cuántos correos nuevos han llegado.</summary>
    public async Task<int> RevisarAsync(int idUsuario, CancellationToken ct = default)
    {
        var cuenta = await bd.CuentaCorreo.FirstOrDefaultAsync(c => c.IdUsuario == idUsuario && c.Activa != false, ct)
                     ?? throw new ExcepcionNegocio(403, "No tienes una cuenta de correo activa.");
        IReadOnlyList<CorreoEntrante> correos;
        try
        {
            correos = await imap.LeerNuevosAsync(cuenta.Email, cifrado.Descifrar(cuenta.PasswordAppCifrada), cuenta.UltimoUidImap, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogDebug(ex, "IMAP de {Cuenta}", cuenta.Email);
            throw new ExcepcionNegocio(502, "Gmail no ha dejado revisar la cuenta. Pide a administración que compruebe su contraseña de aplicación.");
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
        if (de is null) return;
        var asunto = Recortar(correo.Asunto, 200);
        var cuerpo = Recortar(correo.Cuerpo, 60000);

        // El mismo correo puede llegar a varias cuentas (varios trabajadores en copia)
        var existente = correo.MessageId is null ? null
            : await bd.Mensaje.Include(m => m.MensajeDestinatario).FirstOrDefaultAsync(m => m.MessageId == correo.MessageId, ct);
        if (existente is not null)
        {
            if (existente.Sentido == "entrante" && existente.MensajeDestinatario.All(d => d.IdUsuario != cuenta.IdUsuario))
            {
                existente.MensajeDestinatario.Add(new MensajeDestinatario { IdUsuario = cuenta.IdUsuario });
                await bd.SaveChangesAsync(ct);
            }
            return;
        }

        // De un trabajador: solo puede salir de la aplicación, pero si llega por fuera se trata como suyo
        var empleado = await bd.Usuario.AsNoTracking().FirstOrDefaultAsync(u => u.EmailBase == de && u.Empleado != null, ct);
        if (empleado is not null)
        {
            var interno = new Mensaje { Sentido = "saliente", IdRemitente = empleado.IdUsuario, Asunto = asunto, Cuerpo = cuerpo, Fecha = correo.Fecha, MessageId = correo.MessageId };
            interno.MensajeDestinatario.Add(new MensajeDestinatario { IdUsuario = cuenta.IdUsuario });
            await GuardarAdjuntosAsync(correo, a => interno.Adjunto.Add(a), ct);
            bd.Mensaje.Add(interno);
            await bd.SaveChangesAsync(ct);
            return;
        }

        var contacto = await bd.ContactoExterno.FirstOrDefaultAsync(c => c.Email == de, ct);
        if (contacto is null)
        {
            var usuario = await bd.Usuario.AsNoTracking().Include(u => u.Cliente).FirstOrDefaultAsync(u => u.EmailBase == de, ct);
            contacto = new ContactoExterno
            {
                Email = de, Nombre = Recortar(correo.DeNombre, 150) is { Length: > 0 } n ? n : null, Origen = "correo_recibido",
                IdCliente = usuario?.Cliente?.IdCliente, IdUsuario = usuario?.Cliente is null ? usuario?.IdUsuario : null,
                Estado = "pendiente", FechaAlta = DateTime.Now,
            };
            bd.ContactoExterno.Add(contacto);
            await bd.SaveChangesAsync(ct);
        }

        if (contacto.Estado == "aprobado")
        {
            var entrante = new Mensaje { Sentido = "entrante", IdContactoExterno = contacto.IdContactoExterno, Asunto = asunto, Cuerpo = cuerpo, Fecha = correo.Fecha, MessageId = correo.MessageId };
            entrante.MensajeDestinatario.Add(new MensajeDestinatario { IdUsuario = cuenta.IdUsuario });
            await GuardarAdjuntosAsync(correo, a => entrante.Adjunto.Add(a), ct);
            bd.Mensaje.Add(entrante);
        }
        else
        {
            var repetido = correo.MessageId is not null && await bd.MensajeRetenido.AnyAsync(r => r.MessageId == correo.MessageId, ct);
            var retenido = new MensajeRetenido
            {
                IdCuentaCorreo = cuenta.IdCuentaCorreo, IdContactoExterno = contacto.IdContactoExterno, Asunto = asunto, Cuerpo = cuerpo,
                FechaRecepcion = correo.Fecha, MessageId = repetido ? null : correo.MessageId,
                Estado = contacto.Estado == "rechazado" ? "descartado" : "retenido",
            };
            await GuardarAdjuntosAsync(correo, a => retenido.Adjunto.Add(a), ct);
            bd.MensajeRetenido.Add(retenido);
        }
        await bd.SaveChangesAsync(ct);
    }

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
