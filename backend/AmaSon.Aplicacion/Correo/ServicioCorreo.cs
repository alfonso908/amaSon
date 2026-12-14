using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Seguridad;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AmaSon.Aplicacion.Correo;

public sealed record EstadoCorreo(
    string? Email, bool Activa, bool PuedeEscribir, bool PuedeEscribirFuera, int SinLeer, int Pendientes, int Borradores);

public sealed record PersonaCorreo(string Nombre, string Email, bool Externo);

public sealed record AdjuntoVista(int Id, string Nombre, long TamanoBytes);

public sealed record ResumenMensaje(
    int Id, string Carpeta, PersonaCorreo De, List<PersonaCorreo> Para, string Asunto, string Extracto,
    DateTime Fecha, bool Leido, int Adjuntos, bool Externo);

/// <param name="ParecidoA">Si el remitente de fuera se parece a un trabajador, a cuál.</param>
/// <param name="EstadoContacto">Solo en pendientes: estado del remitente en la lista de confianza.</param>
public sealed record MensajeVista(
    int Id, string Carpeta, PersonaCorreo De, List<PersonaCorreo> Para, string Asunto, string Cuerpo, DateTime Fecha,
    bool Externo, string? ParecidoA, List<AdjuntoVista> Adjuntos, string? EstadoContacto = null);

public sealed record PeticionCorreo(List<string>? Para, string? Asunto, string? Cuerpo);

/// <param name="Descartados">Destinatarios que no se han guardado en el borrador porque no se les puede escribir.</param>
public sealed record BorradorGuardado(int Id, List<DestinatarioComprobado> Descartados);

/// <summary>
/// El webmail de cada trabajador. Cada uno ve solo sus correos: los que ha escrito y los que ha recibido.
/// Lo de fuera se devuelve siempre como texto; el HTML se quita al recibirlo.
/// </summary>
public sealed class ServicioCorreo(
    AmasonContext bd, ServicioDestinatarios destinatarios, ServicioPermisos permisos, CifradoCorreo cifrado,
    EnviadorSmtp smtp, AlmacenAdjuntos almacen, ILogger<ServicioCorreo> log)
{
    public static readonly string[] CarpetasRecibidos = ["entrada", "archivados", "papelera"];
    public const long MaxBytesAdjunto = 10 * 1024 * 1024;
    public const long MaxBytesMensaje = 20 * 1024 * 1024;   // Gmail acepta hasta 25 MB con la codificación

    public async Task<EstadoCorreo> EstadoAsync(int yo, CancellationToken ct = default)
    {
        var cuenta = await bd.CuentaCorreo.AsNoTracking().FirstOrDefaultAsync(c => c.IdUsuario == yo, ct);
        var activa = cuenta?.Activa != false && cuenta is not null;
        return new EstadoCorreo(
            cuenta?.Email, activa,
            activa && await permisos.TieneAsync(yo, "correo", NivelPermiso.Editar, ct),
            activa && await permisos.TieneAsync(yo, "correo_externo", NivelPermiso.Leer, ct),
            await bd.MensajeDestinatario.CountAsync(d => d.IdUsuario == yo && d.Carpeta == "entrada" && !d.Leido && !d.IdMensajeNavigation.Borrador, ct),
            await bd.MensajeRetenido.CountAsync(r => r.IdCuentaCorreoNavigation.IdUsuario == yo && r.Estado == "retenido", ct),
            await bd.Mensaje.CountAsync(m => m.IdRemitente == yo && m.Borrador, ct));
    }

    // shortcut: los 200 más recientes de cada carpeta, sin paginar; paginar si alguna bandeja crece mucho más
    public async Task<List<ResumenMensaje>> ListarAsync(int yo, string carpeta, CancellationToken ct = default)
    {
        await CuentaActivaAsync(yo, ct);
        if (carpeta == "pendientes")
            return (await bd.MensajeRetenido.AsNoTracking()
                    .Include(r => r.IdContactoExternoNavigation).Include(r => r.Adjunto)
                    .Where(r => r.IdCuentaCorreoNavigation.IdUsuario == yo && r.Estado == "retenido")
                    .OrderByDescending(r => r.FechaRecepcion).Take(200).ToListAsync(ct))
                .Select(r => new ResumenMensaje(r.IdMensajeRetenido, carpeta, Persona(r.IdContactoExternoNavigation), [],
                    r.Asunto, Extracto(r.Cuerpo), r.FechaRecepcion, true, r.Adjunto.Count, true))
                .ToList();

        var consulta = carpeta switch
        {
            "enviados" => Mensajes().Where(m => m.IdRemitente == yo && !m.Borrador && m.Sentido == "saliente"),
            "borradores" => Mensajes().Where(m => m.IdRemitente == yo && m.Borrador),
            _ when CarpetasRecibidos.Contains(carpeta) =>
                Mensajes().Where(m => !m.Borrador && m.MensajeDestinatario.Any(d => d.IdUsuario == yo && d.Carpeta == carpeta)),
            _ => throw new ExcepcionNegocio(400, "Esa carpeta no existe."),
        };
        var mensajes = await consulta.OrderByDescending(m => m.Fecha).Take(200).ToListAsync(ct);
        return mensajes.Select(m => new ResumenMensaje(m.IdMensaje, carpeta, Remitente(m), Para(m), m.Asunto, Extracto(m.Cuerpo),
            m.Fecha, m.MensajeDestinatario.Where(d => d.IdUsuario == yo).All(d => d.Leido), m.Adjunto.Count, m.Sentido == "entrante")).ToList();
    }

    /// <summary>Abre un correo propio y lo marca como leído.</summary>
    public async Task<MensajeVista> LeerAsync(int yo, int id, CancellationToken ct = default)
    {
        await CuentaActivaAsync(yo, ct);
        var m = await Mensajes().FirstOrDefaultAsync(m => m.IdMensaje == id
                    && (m.IdRemitente == yo || (!m.Borrador && m.MensajeDestinatario.Any(d => d.IdUsuario == yo))), ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese correo.");
        await bd.MensajeDestinatario.Where(d => d.IdMensaje == id && d.IdUsuario == yo && !d.Leido)
            .ExecuteUpdateAsync(d => d.SetProperty(x => x.Leido, true), ct);

        var carpeta = m.Borrador ? "borradores"
            : m.MensajeDestinatario.FirstOrDefault(d => d.IdUsuario == yo)?.Carpeta ?? "enviados";
        var externo = m.Sentido == "entrante";
        var parecido = externo ? Parecidos.Buscar(m.IdContactoExternoNavigation!.Email, await destinatarios.CorreosEmpleadosAsync(ct)) : null;
        return new MensajeVista(m.IdMensaje, carpeta, Remitente(m), Para(m), m.Asunto, m.Cuerpo ?? "", m.Fecha, externo, parecido,
            m.Adjunto.Select(a => new AdjuntoVista(a.IdAdjunto, a.NombreFichero, a.TamanoBytes)).ToList());
    }

    /// <summary>Correo retenido porque el remitente no está aprobado. Lo ve quien lo recibió, sin poder responder.</summary>
    public async Task<MensajeVista> LeerPendienteAsync(int yo, int id, CancellationToken ct = default)
    {
        await CuentaActivaAsync(yo, ct);
        var r = await bd.MensajeRetenido.AsNoTracking()
                    .Include(r => r.IdContactoExternoNavigation).Include(r => r.Adjunto)
                    .FirstOrDefaultAsync(r => r.IdMensajeRetenido == id && r.IdCuentaCorreoNavigation.IdUsuario == yo && r.Estado == "retenido", ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese correo.");
        return new MensajeVista(r.IdMensajeRetenido, "pendientes", Persona(r.IdContactoExternoNavigation), [], r.Asunto, r.Cuerpo ?? "",
            r.FechaRecepcion, true, Parecidos.Buscar(r.IdContactoExternoNavigation.Email, await destinatarios.CorreosEmpleadosAsync(ct)),
            r.Adjunto.Select(a => new AdjuntoVista(a.IdAdjunto, a.NombreFichero, a.TamanoBytes)).ToList(),
            r.IdContactoExternoNavigation.Estado);
    }

    public async Task MoverAsync(int yo, int id, string carpeta, CancellationToken ct = default)
    {
        await CuentaActivaAsync(yo, ct);
        if (!CarpetasRecibidos.Contains(carpeta))
            throw new ExcepcionNegocio(400, "Solo se puede mover a Entrada, Archivados o Papelera.");
        var cambiados = await bd.MensajeDestinatario
            .Where(d => d.IdMensaje == id && d.IdUsuario == yo && !d.IdMensajeNavigation.Borrador)
            .ExecuteUpdateAsync(d => d.SetProperty(x => x.Carpeta, carpeta), ct);
        if (cambiados == 0) throw new ExcepcionNegocio(404, "No se ha encontrado ese correo en tus carpetas.");
    }

    public async Task<BorradorGuardado> GuardarBorradorAsync(int yo, int? id, PeticionCorreo p, CancellationToken ct = default)
    {
        await PuedeEscribirAsync(yo, ct);
        var mensaje = id is null
            ? bd.Mensaje.Add(new Mensaje { Sentido = "saliente", IdRemitente = yo, Borrador = true }).Entity
            : await BorradorAsync(yo, id.Value, ct);
        var comprobados = await destinatarios.ComprobarAsync(yo, p.Para ?? [], ct);
        Rellenar(mensaje, p, comprobados.Where(d => d.PuedeEnviar));
        mensaje.Fecha = DateTime.Now;
        await bd.SaveChangesAsync(ct);
        return new BorradorGuardado(mensaje.IdMensaje, comprobados.Where(d => !d.PuedeEnviar).ToList());
    }

    public async Task BorrarBorradorAsync(int yo, int id, CancellationToken ct = default)
    {
        var mensaje = await BorradorAsync(yo, id, ct);
        foreach (var a in mensaje.Adjunto) almacen.Borrar(a.RutaFichero);
        bd.Adjunto.RemoveRange(mensaje.Adjunto.ToList());
        bd.MensajeDestinatario.RemoveRange(mensaje.MensajeDestinatario.ToList());
        bd.Mensaje.Remove(mensaje);
        await bd.SaveChangesAsync(ct);
    }

    public async Task<AdjuntoVista> AdjuntarAsync(int yo, int idBorrador, string nombre, long tamano, Stream contenido, CancellationToken ct = default)
    {
        var mensaje = await BorradorAsync(yo, idBorrador, ct);
        nombre = Path.GetFileName(nombre).Trim();
        if (nombre == "" || tamano == 0) throw new ExcepcionNegocio(400, "El fichero está vacío.");
        if (nombre.Length > 150) nombre = nombre[^150..];
        if (tamano > MaxBytesAdjunto) throw new ExcepcionNegocio(400, "Cada adjunto puede ocupar como mucho 10 MB.");
        if (mensaje.Adjunto.Sum(a => a.TamanoBytes) + tamano > MaxBytesMensaje)
            throw new ExcepcionNegocio(400, "Los adjuntos de un correo pueden ocupar como mucho 20 MB en total.");

        var adjunto = new Adjunto { IdMensaje = idBorrador, NombreFichero = nombre, TipoMime = MimeKit.MimeTypes.GetMimeType(nombre), TamanoBytes = tamano, RutaFichero = await almacen.GuardarAsync(contenido, nombre, ct) };
        bd.Adjunto.Add(adjunto);
        await bd.SaveChangesAsync(ct);
        return new AdjuntoVista(adjunto.IdAdjunto, adjunto.NombreFichero, adjunto.TamanoBytes);
    }

    public async Task QuitarAdjuntoAsync(int yo, int idBorrador, int idAdjunto, CancellationToken ct = default)
    {
        var mensaje = await BorradorAsync(yo, idBorrador, ct);
        var adjunto = mensaje.Adjunto.FirstOrDefault(a => a.IdAdjunto == idAdjunto)
                      ?? throw new ExcepcionNegocio(404, "Ese adjunto no está en el borrador.");
        almacen.Borrar(adjunto.RutaFichero);
        bd.Adjunto.Remove(adjunto);
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Solo lo descarga quien escribió o recibió el correo (o el retenido de su cuenta).</summary>
    public async Task<(string Nombre, string RutaCompleta)> AdjuntoAsync(int yo, int id, CancellationToken ct = default)
    {
        var a = await bd.Adjunto.AsNoTracking().FirstOrDefaultAsync(a => a.IdAdjunto == id && (
                    (a.IdMensajeNavigation != null && (a.IdMensajeNavigation.IdRemitente == yo
                        || (!a.IdMensajeNavigation.Borrador && a.IdMensajeNavigation.MensajeDestinatario.Any(d => d.IdUsuario == yo))))
                    || (a.IdMensajeRetenidoNavigation != null && a.IdMensajeRetenidoNavigation.IdCuentaCorreoNavigation.IdUsuario == yo)), ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese adjunto.");
        if (!almacen.Existe(a.RutaFichero)) throw new ExcepcionNegocio(404, "El fichero de este adjunto ya no está en el servidor.");
        return (a.NombreFichero, almacen.RutaCompleta(a.RutaFichero));
    }

    /// <summary>
    /// Envía un correo nuevo o un borrador. A los trabajadores se les entrega en la aplicación; a los contactos de fuera,
    /// por SMTP desde la cuenta de Gmail del remitente. Si Gmail falla, no se envía a nadie y queda en borradores.
    /// </summary>
    public async Task<int> EnviarAsync(int yo, int? idBorrador, PeticionCorreo p, CancellationToken ct = default)
    {
        var cuenta = await PuedeEscribirAsync(yo, ct);
        var comprobados = await destinatarios.ComprobarAsync(yo, p.Para ?? [], ct);
        if (comprobados.Count == 0) throw new ExcepcionNegocio(400, "Añade al menos un destinatario.");
        if (string.IsNullOrWhiteSpace(p.Asunto)) throw new ExcepcionNegocio(400, "Escribe un asunto.");
        var rechazados = comprobados.Where(d => !d.PuedeEnviar).ToList();
        if (rechazados.Count > 0)
            throw new ExcepcionNegocio(400, "No se ha enviado. " + string.Join(" ", rechazados.Select(d => $"{d.Email}: {d.Motivo}")));

        // Con un punto de guardado también se puede deshacer dentro de una transacción de fuera (las pruebas la usan)
        var propia = bd.Database.CurrentTransaction is null;
        var transaccion = bd.Database.CurrentTransaction ?? await bd.Database.BeginTransactionAsync(ct);
        try
        {
            await transaccion.CreateSavepointAsync("envio", ct);
            var mensaje = idBorrador is null
                ? bd.Mensaje.Add(new Mensaje { Sentido = "saliente", IdRemitente = yo }).Entity
                : await BorradorAsync(yo, idBorrador.Value, ct);
            Rellenar(mensaje, p, comprobados);
            mensaje.Borrador = false;
            mensaje.Fecha = DateTime.Now;
            mensaje.MessageId = $"<{Guid.NewGuid():N}@amason.local>";
            await bd.SaveChangesAsync(ct);

            var externos = comprobados.Where(d => d.Externo).Select(d => d.Email).ToList();
            if (externos.Count > 0)
            {
                try
                {
                    // El trigger pone direccion_envio (con el "+departamento" de los trabajadores): se lee de la base de datos
                    var para = await bd.MensajeDestinatario.AsNoTracking().Where(d => d.IdMensaje == mensaje.IdMensaje)
                        .Select(d => d.DireccionEnvio!).ToListAsync(ct);
                    var yoUsuario = await bd.Usuario.AsNoTracking().FirstAsync(u => u.IdUsuario == yo, ct);
                    await smtp.EnviarAsync(cuenta.Email, cifrado.Descifrar(cuenta.PasswordAppCifrada), $"{yoUsuario.Nombre} {yoUsuario.Apellidos}".Trim(),
                        new CorreoSaliente(mensaje.Asunto, mensaje.Cuerpo ?? "", para, externos,
                            mensaje.Adjunto.Select(a => new AdjuntoSaliente(a.NombreFichero, almacen.RutaCompleta(a.RutaFichero))).ToList(),
                            mensaje.MessageId), ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogWarning(ex, "Gmail no ha aceptado el correo de {Cuenta}", cuenta.Email);
                    await transaccion.RollbackToSavepointAsync("envio", ct);
                    bd.ChangeTracker.Clear();
                    if (idBorrador is null) await GuardarBorradorAsync(yo, null, p, ct);
                    if (propia) await transaccion.CommitAsync(ct);
                    throw new ExcepcionNegocio(502, (ex is System.Security.Cryptography.CryptographicException
                        ? "Tu cuenta de correo no tiene guardada la contraseña de aplicación de Gmail; pide a administración que la configure."
                        : "Gmail no ha aceptado el envío.") + " No ha salido a nadie: lo tienes en Borradores para intentarlo más tarde.");
                }
            }
            if (propia) await transaccion.CommitAsync(ct);
            return mensaje.IdMensaje;
        }
        finally
        {
            if (propia) await transaccion.DisposeAsync();
        }
    }

    private void Rellenar(Mensaje mensaje, PeticionCorreo p, IEnumerable<DestinatarioComprobado> para)
    {
        var asunto = (p.Asunto ?? "").Trim();
        var cuerpo = p.Cuerpo ?? "";
        if (asunto.Length > 200) throw new ExcepcionNegocio(400, "El asunto puede tener como mucho 200 caracteres.");
        if (cuerpo.Length > 60000) throw new ExcepcionNegocio(400, "El correo es demasiado largo (máximo 60.000 caracteres).");
        mensaje.Asunto = asunto;
        mensaje.Cuerpo = cuerpo;
        bd.MensajeDestinatario.RemoveRange(mensaje.MensajeDestinatario.ToList());
        foreach (var d in para)
            mensaje.MensajeDestinatario.Add(new MensajeDestinatario { IdUsuario = d.IdUsuario, IdContactoExterno = d.IdContacto });
    }

    private async Task<Mensaje> BorradorAsync(int yo, int id, CancellationToken ct) =>
        await bd.Mensaje.Include(m => m.MensajeDestinatario).Include(m => m.Adjunto)
            .FirstOrDefaultAsync(m => m.IdMensaje == id && m.IdRemitente == yo && m.Borrador, ct)
        ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese borrador.");

    private async Task<CuentaCorreo> CuentaActivaAsync(int yo, CancellationToken ct) =>
        await bd.CuentaCorreo.AsNoTracking().FirstOrDefaultAsync(c => c.IdUsuario == yo && c.Activa != false && c.IdUsuarioNavigation.Activo != false, ct)
        ?? throw new ExcepcionNegocio(403, "No tienes una cuenta de correo activa. Si la necesitas, pídesela a administración.");

    private async Task<CuentaCorreo> PuedeEscribirAsync(int yo, CancellationToken ct)
    {
        var cuenta = await CuentaActivaAsync(yo, ct);
        if (!await permisos.TieneAsync(yo, "correo", NivelPermiso.Editar, ct))
            throw new ExcepcionNegocio(403, "Puedes leer tu correo, pero no tienes permiso para escribir.");
        return cuenta;
    }

    private IQueryable<Mensaje> Mensajes() => bd.Mensaje.AsNoTracking().AsSplitQuery()
        .Include(m => m.IdRemitenteNavigation).ThenInclude(u => u!.CuentaCorreo)
        .Include(m => m.IdContactoExternoNavigation)
        .Include(m => m.MensajeDestinatario).ThenInclude(d => d.IdUsuarioNavigation)
        .Include(m => m.MensajeDestinatario).ThenInclude(d => d.IdContactoExternoNavigation)
        .Include(m => m.Adjunto);

    private static PersonaCorreo Persona(ContactoExterno c) => new(c.Nombre ?? c.Email, c.Email, true);

    private static PersonaCorreo Persona(Usuario u, string? direccion) =>
        new($"{u.Nombre} {u.Apellidos}".Trim(), direccion ?? u.CuentaCorreo?.Email ?? u.Email ?? "", false);

    private static PersonaCorreo Remitente(Mensaje m) =>
        m.IdContactoExternoNavigation is { } c ? Persona(c) : Persona(m.IdRemitenteNavigation!, null);

    private static List<PersonaCorreo> Para(Mensaje m) => m.MensajeDestinatario
        .Select(d => d.IdContactoExternoNavigation is { } c ? Persona(c) : Persona(d.IdUsuarioNavigation!, d.DireccionEnvio))
        .ToList();

    private static string Extracto(string? cuerpo)
    {
        var texto = string.Join(' ', (cuerpo ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return texto.Length <= 120 ? texto : texto[..120] + "…";
    }
}
