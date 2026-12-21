using AmaSon.Aplicacion.CajaNegra;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AmaSon.Aplicacion.Correo;

/// <param name="Email">La cuenta amaSón (juan@amason.com), con la que se escribe a los compañeros.</param>
/// <param name="DireccionExterna">La dirección que ven los de fuera (amason.empresa+juan@gmail.com).</param>
public sealed record EstadoCorreo(
    string? Email, bool Activa, bool PuedeEscribir, bool PuedeEscribirFuera, int SinLeer, int Pendientes, int Borradores,
    string? DireccionExterna = null);

public sealed record PersonaCorreo(string Nombre, string Email, bool Externo);

public sealed record AdjuntoVista(int Id, string Nombre, long TamanoBytes);

public sealed record ResumenMensaje(
    int Id, string Carpeta, PersonaCorreo De, List<PersonaCorreo> Para, string Asunto, string Extracto,
    DateTime Fecha, bool Leido, int Adjuntos, bool Externo);

/// <param name="ParecidoA">Si el remitente de fuera se parece a un trabajador, a cuál.</param>
/// <param name="EstadoContacto">Solo en pendientes: estado del remitente en la lista de confianza.</param>
/// <param name="RespuestaA">El correo al que responde, si lo puede ver quien lo lee.</param>
public sealed record MensajeVista(
    int Id, string Carpeta, PersonaCorreo De, List<PersonaCorreo> Para, string Asunto, string Cuerpo, DateTime Fecha,
    bool Externo, string? ParecidoA, List<AdjuntoVista> Adjuntos, string? EstadoContacto = null, int? RespuestaA = null);

/// <param name="RespuestaA">Si es una respuesta, el correo al que responde: queda en el mismo hilo.</param>
public sealed record PeticionCorreo(List<string>? Para, string? Asunto, string? Cuerpo, int? RespuestaA = null);

/// <param name="Descartados">Destinatarios que no se han guardado en el borrador porque no se les puede escribir.</param>
public sealed record BorradorGuardado(int Id, List<DestinatarioComprobado> Descartados);

/// <summary>
/// El webmail de cada trabajador. Cada uno ve solo sus correos: los que ha escrito y los que ha recibido.
/// Un correo es interno (entre cuentas amaSón, por el servidor interno: sale por SMTP y se recoge por POP3) o externo (sale por el buzón de empresa
/// con la etiqueta de quien lo escribe), nunca las dos cosas. Lo de fuera se devuelve siempre como texto.
/// </summary>
public sealed class ServicioCorreo(
    AmasonContext bd, ServicioDestinatarios destinatarios, ServicioPermisos permisos, BuzonEmpresa buzon,
    EnviadorSmtp smtp, AlmacenAdjuntos almacen, LectorImap imap, CorreoInterno interno, ServicioCajaNegra cajaNegra, ILogger<ServicioCorreo> log)
{
    public static readonly string[] CarpetasRecibidos = ["entrada", "archivados", "papelera"];
    public const long MaxBytesAdjunto = 10 * 1024 * 1024;
    public const long MaxBytesMensaje = 20 * 1024 * 1024;   // Gmail acepta hasta 25 MB con la codificación

    public async Task<EstadoCorreo> EstadoAsync(int yo, CancellationToken ct = default)
    {
        var u = await CuentaAmasonAsync(yo, ct);
        var buzonActivo = (await buzon.ActivoAsync(ct))?.Email;
        var activa = u is not null;
        return new EstadoCorreo(
            u?.Email, activa,
            activa && await permisos.TieneAsync(yo, "correo", NivelPermiso.Editar, ct),
            activa && buzonActivo is not null && await permisos.TieneAsync(yo, "correo_externo", NivelPermiso.Leer, ct),
            await bd.MensajeDestinatario.CountAsync(d => d.IdUsuario == yo && d.Carpeta == "entrada" && !d.Leido && !d.IdMensajeNavigation.Borrador, ct),
            await bd.MensajeRetenido.CountAsync(r => r.IdDestinatario == yo && r.Estado == "retenido", ct),
            await bd.Mensaje.CountAsync(m => m.IdRemitente == yo && m.Borrador, ct),
            activa && buzonActivo is not null ? BuzonEmpresa.DireccionExterna(buzonActivo, u!.EtiquetaCorreo!) : null);
    }

    // shortcut: los 200 más recientes de cada carpeta, sin paginar; paginar si alguna bandeja crece mucho más
    public async Task<List<ResumenMensaje>> ListarAsync(int yo, string carpeta, CancellationToken ct = default)
    {
        await CuentaActivaAsync(yo, ct);
        if (carpeta == "pendientes")
            return (await bd.MensajeRetenido.AsNoTracking()
                    .Include(r => r.IdContactoExternoNavigation).Include(r => r.Adjunto)
                    .Where(r => r.IdDestinatario == yo && r.Estado == "retenido")
                    .OrderByDescending(r => r.FechaRecepcion).Take(200).ToListAsync(ct))
                .Select(r => new ResumenMensaje(r.IdMensajeRetenido, carpeta, Persona(r.IdContactoExternoNavigation), [],
                    r.Asunto, Extracto(r.Cuerpo), r.FechaRecepcion, true, r.Adjunto.Count, true))
                .ToList();

        var consulta = carpeta switch
        {
            "enviados" => Mensajes().Where(m => m.IdRemitente == yo && !m.Borrador && m.CarpetaRemitente == "enviados"),
            "borradores" => Mensajes().Where(m => m.IdRemitente == yo && m.Borrador),
            // En Archivados y Papelera están también los enviados que uno ha movido allí
            _ when CarpetasRecibidos.Contains(carpeta) =>
                Mensajes().Where(m => !m.Borrador && (m.MensajeDestinatario.Any(d => d.IdUsuario == yo && d.Carpeta == carpeta)
                                                      || (carpeta != "entrada" && m.IdRemitente == yo && m.CarpetaRemitente == carpeta))),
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

        return await VistaAsync(yo, m, ct);
    }

    /// <summary>
    /// La conversación entera de un correo (el primero, sus respuestas y las respuestas a estas), de la más antigua
    /// a la más nueva. Solo salen los correos en los que participa quien lo pide. No los marca como leídos.
    /// </summary>
    public async Task<List<MensajeVista>> HiloAsync(int yo, int id, CancellationToken ct = default)
    {
        await CuentaActivaAsync(yo, ct);
        if (!await Visibles(yo).AnyAsync(m => m.IdMensaje == id, ct))
            throw new ExcepcionNegocio(404, "No se ha encontrado ese correo.");

        // shortcut: hasta 100 niveles y 200 correos por conversación; de sobra para un webmail
        var primero = id;
        for (var i = 0; i < 100 && await bd.Mensaje.Where(m => m.IdMensaje == primero).Select(m => m.IdRespuestaA).FirstAsync(ct) is { } anterior; i++)
            primero = anterior;
        var ids = new HashSet<int> { primero };
        var nivel = new List<int> { primero };
        for (var i = 0; i < 100 && nivel.Count > 0 && ids.Count < 200; i++)
        {
            var actual = nivel;
            nivel = await bd.Mensaje.Where(m => m.IdRespuestaA != null && actual.Contains(m.IdRespuestaA.Value))
                .Select(m => m.IdMensaje).ToListAsync(ct);
            nivel.RemoveAll(x => !ids.Add(x));
        }

        var hilo = new List<MensajeVista>();
        foreach (var m in await Visibles(yo).Where(m => ids.Contains(m.IdMensaje)).OrderBy(m => m.Fecha).ToListAsync(ct))
            hilo.Add(await VistaAsync(yo, m, ct));
        return hilo;
    }

    private async Task<MensajeVista> VistaAsync(int yo, Mensaje m, CancellationToken ct)
    {
        var carpeta = m.Borrador ? "borradores"
            : m.MensajeDestinatario.FirstOrDefault(d => d.IdUsuario == yo)?.Carpeta ?? m.CarpetaRemitente;
        var externo = m.Sentido == "entrante";
        var parecido = externo ? Parecidos.Buscar(m.IdContactoExternoNavigation!.Email, await destinatarios.CorreosEmpleadosAsync(ct)) : null;
        var respuestaA = m.IdRespuestaA is { } r && await Visibles(yo).AnyAsync(x => x.IdMensaje == r, ct) ? r : (int?)null;
        return new MensajeVista(m.IdMensaje, carpeta, Remitente(m), Para(m), m.Asunto, m.Cuerpo ?? "", m.Fecha, externo, parecido,
            m.Adjunto.Select(a => new AdjuntoVista(a.IdAdjunto, a.NombreFichero, a.TamanoBytes)).ToList(), RespuestaA: respuestaA);
    }

    /// <summary>Los correos enviados o recibidos de un trabajador (sin sus borradores).</summary>
    private IQueryable<Mensaje> Visibles(int yo) =>
        Mensajes().Where(m => !m.Borrador && (m.IdRemitente == yo || m.MensajeDestinatario.Any(d => d.IdUsuario == yo)));

    /// <summary>Correo retenido porque el remitente no está aprobado. Lo ve quien lo recibió, sin poder responder.</summary>
    public async Task<MensajeVista> LeerPendienteAsync(int yo, int id, CancellationToken ct = default)
    {
        await CuentaActivaAsync(yo, ct);
        var r = await bd.MensajeRetenido.AsNoTracking()
                    .Include(r => r.IdContactoExternoNavigation).Include(r => r.Adjunto)
                    .FirstOrDefaultAsync(r => r.IdMensajeRetenido == id && r.IdDestinatario == yo && r.Estado == "retenido", ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese correo.");
        return new MensajeVista(r.IdMensajeRetenido, "pendientes", Persona(r.IdContactoExternoNavigation), [], r.Asunto, r.Cuerpo ?? "",
            r.FechaRecepcion, true, Parecidos.Buscar(r.IdContactoExternoNavigation.Email, await destinatarios.CorreosEmpleadosAsync(ct)),
            r.Adjunto.Select(a => new AdjuntoVista(a.IdAdjunto, a.NombreFichero, a.TamanoBytes)).ToList(),
            r.IdContactoExternoNavigation.Estado);
    }

    /// <summary>
    /// Mueve la copia propia de un correo: la de quien lo recibió (Entrada, Archivados, Papelera) o la de quien lo escribió
    /// (Enviados, Archivados, Papelera; "entrada" o "enviados" lo devuelven a Enviados). Los demás no notan nada.
    /// </summary>
    public async Task MoverAsync(int yo, int id, string carpeta, CancellationToken ct = default)
    {
        await CuentaActivaAsync(yo, ct);
        if (!CarpetasRecibidos.Contains(carpeta) && carpeta != "enviados")
            throw new ExcepcionNegocio(400, "Solo se puede mover a Entrada, Enviados, Archivados o Papelera.");
        var recibido = carpeta == "enviados" ? 0 : await bd.MensajeDestinatario
            .Where(d => d.IdMensaje == id && d.IdUsuario == yo && !d.IdMensajeNavigation.Borrador)
            .ExecuteUpdateAsync(d => d.SetProperty(x => x.Carpeta, carpeta), ct);
        var deEnviados = carpeta is "entrada" or "enviados" ? "enviados" : carpeta;
        var enviado = await bd.Mensaje.Where(m => m.IdMensaje == id && m.IdRemitente == yo && !m.Borrador)
            .ExecuteUpdateAsync(m => m.SetProperty(x => x.CarpetaRemitente, deEnviados), ct);
        if (recibido + enviado == 0) throw new ExcepcionNegocio(404, "No se ha encontrado ese correo en tus carpetas.");
    }

    /// <summary>Lo vuelve a marcar como no leído, solo para quien lo pide.</summary>
    public async Task MarcarNoLeidoAsync(int yo, int id, CancellationToken ct = default)
    {
        await CuentaActivaAsync(yo, ct);
        var cambiados = await bd.MensajeDestinatario
            .Where(d => d.IdMensaje == id && d.IdUsuario == yo && !d.IdMensajeNavigation.Borrador)
            .ExecuteUpdateAsync(d => d.SetProperty(x => x.Leido, false), ct);
        if (cambiados == 0) throw new ExcepcionNegocio(404, "No se ha encontrado ese correo entre los que has recibido.");
    }

    public async Task<BorradorGuardado> GuardarBorradorAsync(int yo, int? id, PeticionCorreo p, CancellationToken ct = default)
    {
        await PuedeEscribirAsync(yo, ct);
        var mensaje = id is null
            ? bd.Mensaje.Add(new Mensaje { Sentido = "interno", IdRemitente = yo, Borrador = true, CarpetaRemitente = "enviados" }).Entity
            : await BorradorAsync(yo, id.Value, ct);
        var comprobados = await destinatarios.ComprobarAsync(yo, p.Para ?? [], ct);
        await RellenarAsync(yo, mensaje, p, comprobados.Where(d => d.PuedeEnviar).ToList(), ct);
        mensaje.Fecha = DateTime.Now;
        await bd.SaveChangesAsync(ct);
        return new BorradorGuardado(mensaje.IdMensaje, comprobados.Where(d => !d.PuedeEnviar).ToList());
    }

    public async Task BorrarBorradorAsync(int yo, int id, CancellationToken ct = default)
    {
        var mensaje = await BorradorAsync(yo, id, ct);
        foreach (var a in mensaje.Adjunto) await almacen.BorrarAsync(a.RutaFichero, ct);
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
        Ficheros.ComprobarAdjunto(nombre, contenido);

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
        await almacen.BorrarAsync(adjunto.RutaFichero, ct);
        bd.Adjunto.Remove(adjunto);
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Solo lo descarga quien escribió o recibió el correo (o el retenido de su cuenta).</summary>
    /// <param name="entregado">Sin los retenidos: lo de un remitente sin aprobar no se guarda en los archivos de todos.</param>
    public async Task<(string Nombre, byte[] Contenido)> AdjuntoAsync(int yo, int id, CancellationToken ct = default, bool entregado = false)
    {
        var a = await bd.Adjunto.AsNoTracking().Include(x => x.IdMensajeNavigation).Include(x => x.IdMensajeRetenidoNavigation).FirstOrDefaultAsync(a => a.IdAdjunto == id && (
                    (a.IdMensajeNavigation != null && (a.IdMensajeNavigation.IdRemitente == yo
                        || (!a.IdMensajeNavigation.Borrador && a.IdMensajeNavigation.MensajeDestinatario.Any(d => d.IdUsuario == yo))))
                    || (!entregado && a.IdMensajeRetenidoNavigation != null && a.IdMensajeRetenidoNavigation.IdDestinatario == yo)), ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese adjunto.");
        return (a.NombreFichero, await almacen.LeerAsync(a.RutaFichero, ct) ?? await RecuperarDeGmailAsync(a, ct));
    }

    /// <summary>
    /// El fichero no está en este servidor de ficheros: lo recibió otra copia de la API, que comparte la base pero no el FTP.
    /// Se vuelve a leer del buzón de empresa y se deja guardado para la próxima vez.
    /// </summary>
    private async Task<byte[]> RecuperarDeGmailAsync(Adjunto a, CancellationToken ct)
    {
        const string falta = "El fichero de este adjunto no está en este servidor de archivos";
        var messageId = a.IdMensajeNavigation?.MessageId ?? a.IdMensajeRetenidoNavigation?.MessageId
                        ?? throw new ExcepcionNegocio(404, falta + ".");
        IReadOnlyList<AdjuntoEntrante> adjuntos;
        try
        {
            var (cuenta, password) = await buzon.ParaGmailAsync(ct);
            adjuntos = await imap.AdjuntosAsync(cuenta.Email, password, messageId, ct);
        }
        catch (ExcepcionNegocio e)
        {
            throw new ExcepcionNegocio(404, $"{falta}, y no se ha podido volver a traer de Gmail. {e.Message}");
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning(e, "No se ha podido recuperar el adjunto {Id} de Gmail", a.IdAdjunto);
            throw new ExcepcionNegocio(502, $"{falta}, y Gmail no ha respondido. Inténtalo de nuevo en unos minutos.");
        }
        var contenido = adjuntos.FirstOrDefault(x => x.Contenido.LongLength == a.TamanoBytes && Path.GetFileName(x.Nombre).StartsWith(a.NombreFichero, StringComparison.Ordinal))?.Contenido
                        ?? throw new ExcepcionNegocio(404, $"{falta} ni en Gmail.");
        try { await almacen.ReponerAsync(a.RutaFichero, contenido, ct); }
        catch (Exception e) when (e is not OperationCanceledException) { log.LogWarning(e, "No se ha podido guardar el adjunto {Id} recuperado", a.IdAdjunto); }
        return contenido;
    }

    /// <summary>
    /// Envía un correo nuevo o un borrador. El interno va por el servidor interno (SMTP y POP3); el externo sale por SMTP desde el
    /// buzón de empresa, con la dirección +etiqueta del remitente. Si el servidor falla, no llega a nadie y queda en borradores.
    /// </summary>
    public async Task<int> EnviarAsync(int yo, int? idBorrador, PeticionCorreo p, CancellationToken ct = default)
    {
        var yoUsuario = await PuedeEscribirAsync(yo, ct);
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
                ? bd.Mensaje.Add(new Mensaje { Sentido = "interno", IdRemitente = yo, CarpetaRemitente = "enviados" }).Entity
                : await BorradorAsync(yo, idBorrador.Value, ct);
            mensaje.Borrador = false;
            mensaje.Fecha = DateTime.Now;
            await RellenarAsync(yo, mensaje, p, comprobados, ct);
            if (mensaje.Sentido == "saliente") mensaje.MessageId = $"<{Guid.NewGuid():N}@amason.local>";
            await bd.SaveChangesAsync(ct);

            var dentro = mensaje.Sentido == "interno";
            if (!dentro || interno.Configurado)
            {
                try
                {
                    // El trigger pone direccion_envio: se lee de la base de datos
                    var para = await bd.MensajeDestinatario.AsNoTracking().Where(d => d.IdMensaje == mensaje.IdMensaje)
                        .Select(d => d.DireccionEnvio!).ToListAsync(ct);
                    var original = mensaje.IdRespuestaA is { } r
                        ? await bd.Mensaje.Where(x => x.IdMensaje == r).Select(x => x.MessageId).FirstOrDefaultAsync(ct) : null;
                    var adjuntos = new List<AdjuntoSaliente>();
                    foreach (var a in mensaje.Adjunto)
                        adjuntos.Add(new AdjuntoSaliente(a.NombreFichero, await almacen.LeerAsync(a.RutaFichero, ct)
                            ?? throw new ExcepcionNegocio(404, $"El adjunto {a.NombreFichero} ya no está en el servidor.")));
                    var nombre = $"{yoUsuario.Nombre} {yoUsuario.Apellidos}".Trim();
                    var correo = new CorreoSaliente(mensaje.Asunto, mensaje.Cuerpo ?? "", para, null, adjuntos, mensaje.MessageId, original);
                    if (dentro) await interno.EntregarAsync(nombre, yoUsuario.Email!, correo, ct);
                    else
                    {
                        var (cuenta, password) = await buzon.ParaGmailAsync(ct);
                        await smtp.EnviarAsync(cuenta.Email, password, nombre, correo, BuzonEmpresa.DireccionExterna(cuenta.Email, yoUsuario.EtiquetaCorreo!), ct);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    log.LogWarning(ex, "El servidor de correo no ha aceptado el envío del usuario {Id}", yo);
                    await transaccion.RollbackToSavepointAsync("envio", ct);
                    bd.ChangeTracker.Clear();
                    if (idBorrador is null) await GuardarBorradorAsync(yo, null, p, ct);
                    if (propia) await transaccion.CommitAsync(ct);
                    throw new ExcepcionNegocio(502, (ex is ExcepcionNegocio n ? n.Message : dentro ? "El servidor de correo interno no responde." : "Gmail no ha aceptado el envío.")
                        + " No ha salido a nadie: lo tienes en Borradores para intentarlo más tarde.");
                }
            }
            if (propia) await transaccion.CommitAsync(ct);
            if (dentro) await AnotarRecibidosAsync(mensaje.IdMensaje, comprobados.Select(d => d.IdUsuario!.Value));
            return mensaje.IdMensaje;
        }
        finally
        {
            if (propia) await transaccion.DisposeAsync();
        }
    }

    /// <summary>
    /// Aviso automático a otros trabajadores (una entrega fallida). Va como un correo interno de quien lo provoca, que no
    /// necesita permiso para escribir correos. Si el servidor falla no se guarda nada y lo decide quien llama.
    /// </summary>
    public async Task AvisarDentroAsync(int de, IReadOnlyCollection<int> para, string asunto, string cuerpo, CancellationToken ct = default)
    {
        var remitente = await CuentaActivaAsync(de, ct);
        var propia = bd.Database.CurrentTransaction is null;
        var transaccion = bd.Database.CurrentTransaction ?? await bd.Database.BeginTransactionAsync(ct);
        try
        {
            await transaccion.CreateSavepointAsync("aviso", ct);
            var mensaje = new Mensaje { Sentido = "interno", IdRemitente = de, CarpetaRemitente = "enviados", Asunto = asunto, Cuerpo = cuerpo, Fecha = DateTime.Now };
            foreach (var id in para) mensaje.MensajeDestinatario.Add(new MensajeDestinatario { IdUsuario = id });
            try
            {
                bd.Mensaje.Add(mensaje);
                await bd.SaveChangesAsync(ct);
                if (interno.Configurado)
                    await interno.EntregarAsync($"{remitente.Nombre} {remitente.Apellidos}".Trim(), remitente.Email!, new CorreoSaliente(asunto, cuerpo,
                        await bd.MensajeDestinatario.Where(d => d.IdMensaje == mensaje.IdMensaje).Select(d => d.DireccionEnvio!).ToListAsync(ct)), ct);
            }
            catch
            {
                await transaccion.RollbackToSavepointAsync("aviso", CancellationToken.None);
                bd.ChangeTracker.Clear();
                throw;
            }
            if (propia) await transaccion.CommitAsync(ct);
            await AnotarRecibidosAsync(mensaje.IdMensaje, para);
        }
        finally
        {
            if (propia) await transaccion.DisposeAsync();
        }
    }

    /// <summary>La caja negra guarda también quién ha recibido cada correo. Solo si de verdad ha pasado por el servidor.</summary>
    private async Task AnotarRecibidosAsync(int idMensaje, IEnumerable<int> quienes)
    {
        if (!interno.Configurado) return;
        foreach (var id in quienes)
            await cajaNegra.RegistrarAsync(new EntradaCajaNegra(id, "recibir_correo", "mensaje", idMensaje, "Correo interno recogido por POP3", true));
    }

    /// <summary>Un correo va solo a compañeros (interno) o solo a contactos de fuera (externo): lo exige la base de datos.</summary>
    private async Task RellenarAsync(int yo, Mensaje mensaje, PeticionCorreo p, List<DestinatarioComprobado> para, CancellationToken ct)
    {
        if (para.Any(d => d.Externo) && para.Any(d => !d.Externo))
            throw new ExcepcionNegocio(400, "Un correo va solo a compañeros de amaSón o solo a contactos de fuera. Escribe uno para cada grupo.");
        var asunto = (p.Asunto ?? "").Trim();
        var cuerpo = p.Cuerpo ?? "";
        if (asunto.Length > 200) throw new ExcepcionNegocio(400, "El asunto puede tener como mucho 200 caracteres.");
        if (cuerpo.Length > 60000) throw new ExcepcionNegocio(400, "El correo es demasiado largo (máximo 60.000 caracteres).");
        mensaje.Asunto = asunto;
        mensaje.Cuerpo = cuerpo;
        bd.MensajeDestinatario.RemoveRange(mensaje.MensajeDestinatario.ToList());
        var sentido = para.Any(d => d.Externo) ? "saliente" : "interno";

        // Solo se responde a un correo propio. Si la respuesta ha cambiado de interna a externa (o al revés),
        // ya no es la misma conversación: la base de datos no deja mezclarlas, así que va como correo nuevo.
        mensaje.IdRespuestaA = null;
        if (p.RespuestaA is { } idOriginal)
        {
            var original = await Visibles(yo).Where(m => m.IdMensaje == idOriginal).Select(m => m.Sentido).FirstOrDefaultAsync(ct)
                           ?? throw new ExcepcionNegocio(404, "No se ha encontrado el correo al que respondes.");
            if ((original == "interno") == (sentido == "interno")) mensaje.IdRespuestaA = idOriginal;
        }

        if (mensaje.Sentido != sentido || mensaje.IdMensaje == 0)
        {
            // Los triggers de los destinatarios miran el sentido ya guardado
            mensaje.Sentido = sentido;
            await bd.SaveChangesAsync(ct);
        }
        foreach (var d in para)
            mensaje.MensajeDestinatario.Add(new MensajeDestinatario { IdUsuario = d.IdUsuario, IdContactoExterno = d.IdContacto });
    }

    private async Task<Mensaje> BorradorAsync(int yo, int id, CancellationToken ct) =>
        await bd.Mensaje.Include(m => m.MensajeDestinatario).Include(m => m.Adjunto)
            .FirstOrDefaultAsync(m => m.IdMensaje == id && m.IdRemitente == yo && m.Borrador, ct)
        ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese borrador.");

    /// <summary>Igual que fn_es_cuenta_amason_activa: empleado activo con cuenta usuario@amason.com.</summary>
    private Task<Usuario?> CuentaAmasonAsync(int yo, CancellationToken ct) =>
        bd.Usuario.AsNoTracking().FirstOrDefaultAsync(u => u.IdUsuario == yo && u.Empleado != null && u.Activo != false && u.TipoEmail == "corporativo", ct);

    private async Task<Usuario> CuentaActivaAsync(int yo, CancellationToken ct) =>
        await CuentaAmasonAsync(yo, ct)
        ?? throw new ExcepcionNegocio(403, "No tienes una cuenta de amaSón activa. Si la necesitas, pídesela a administración.");

    private async Task<Usuario> PuedeEscribirAsync(int yo, CancellationToken ct)
    {
        var cuenta = await CuentaActivaAsync(yo, ct);
        if (!await permisos.TieneAsync(yo, "correo", NivelPermiso.Editar, ct))
            throw new ExcepcionNegocio(403, "Puedes leer tu correo, pero no tienes permiso para escribir.");
        return cuenta;
    }

    private IQueryable<Mensaje> Mensajes() => bd.Mensaje.AsNoTracking().AsSplitQuery()
        .Include(m => m.IdRemitenteNavigation)
        .Include(m => m.IdContactoExternoNavigation)
        .Include(m => m.MensajeDestinatario).ThenInclude(d => d.IdUsuarioNavigation)
        .Include(m => m.MensajeDestinatario).ThenInclude(d => d.IdContactoExternoNavigation)
        .Include(m => m.Adjunto);

    private static PersonaCorreo Persona(ContactoExterno c) => new(c.Nombre ?? c.Email, c.Email, true);

    private static PersonaCorreo Persona(Usuario u, string? direccion) =>
        new($"{u.Nombre} {u.Apellidos}".Trim(), direccion ?? u.Email ?? "", false);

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
