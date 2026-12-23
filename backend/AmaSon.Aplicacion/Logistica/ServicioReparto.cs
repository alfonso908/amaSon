using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Correo;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Geo;
using AmaSon.Infraestructura.Historicos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AmaSon.Aplicacion.Logistica;

/// <param name="Tipo">paquete (entregar), devolucion (recoger) o recogida (un paquete que está en el almacén de un vendedor o en casa de quien lo envía: se recoge escaneando su QR).</param>
/// <param name="Franja">De una recogida a domicilio: manana o tarde.</param>
/// <param name="Punto">Nombre del punto de recogida donde se deja o se recoge, si lo hay.</param>
public sealed record ParadaReparto(
    string Tipo, int Id, int Orden, string Numero, string Estado, string TipoEntrega, string Destinatario, string Direccion,
    string? Telefono, string? Punto, TimeOnly? HoraEstimada, double? Latitud, double? Longitud, string? Franja = null);

public sealed record AvisoReparto(int Id, string? ClaveTexto, string? Parametros, string Mensaje, string? Numero, DateTime Fecha);

public sealed record RutaReparto(
    int Id, DateOnly Fecha, string Estado, bool Revisada, string Matricula, TimeOnly? HoraInicio, TimeOnly? HoraFin,
    double? DistanciaKm, double[][] Recorrido, List<ParadaReparto> Paradas);

/// <summary>Lo que ve el repartidor al abrir la aplicación: su ruta de hoy y los avisos de paquetes cancelados.</summary>
public sealed record RepartoHoy(RutaReparto? Ruta, List<AvisoReparto> Avisos);

public sealed record PeticionEscaneo(string? Codigo);
public sealed record ResultadoEscaneo(int Id, string Numero, string EstadoAnterior, string Estado);

/// <param name="Firma">Imagen PNG de la firma en pantalla, como data URL (data:image/png;base64,...).</param>
public sealed record PeticionEntrega(string? Codigo, string? Dni, string? Firma);

/// <param name="Foto">Justificante opcional, PNG o JPG como data URL.</param>
public sealed record PeticionIncidencia(string? Tipo, string? Descripcion, string? Foto = null);

/// <param name="Avisada">Si el correo a Logística ha salido. La incidencia queda registrada igual.</param>
public sealed record ResultadoIncidencia(int Id, bool Avisada);

/// <param name="SinCargar">Paquetes que siguen en el almacén porque no se han escaneado al cargar.</param>
public sealed record ResultadoInicio(List<string> SinCargar);

/// <param name="SinEntregar">Paquetes que vuelven al almacén sin entregar.</param>
public sealed record ResultadoFin(List<string> SinEntregar, int DevolucionesRecibidas);

/// <summary>
/// El repartidor trabaja con su ruta de hoy, y antes con las atrasadas: las de otro día en las que queda algo por hacer. Cada escaneo del QR registra un evento de seguimiento
/// (los triggers cambian el estado del paquete y comprueban que el cambio es posible).
/// </summary>
public sealed class ServicioReparto(AmasonContext bd, ServicioMapa mapa, AlmacenAdjuntos almacen, AvisoPuntoRecogida aviso, TrazadoCalles calles, HistoricoRutas historico,
    ServicioCorreo correo, DireccionWeb web, ILogger<ServicioReparto> log)
{
    public const int MaxBytesFirma = 300 * 1024;
    public const int MaxBytesFoto = 8 * 1024 * 1024;
    private static readonly string[] TiposIncidencia = ["ausente", "direccion_incorrecta", "rechazado", "danado", "perdido", "otro"];
    private static readonly byte[] CabeceraPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public async Task<RepartoHoy> HoyAsync(int yo, CancellationToken ct = default)
    {
        var hoy = Hoy;
        var ruta = await bd.Ruta.AsNoTracking().AsSplitQuery()
            .Include(r => r.IdVehiculoNavigation)
            .Include(r => r.Paquete).ThenInclude(p => p.IdPuntoNavigation)
            .Include(r => r.Paquete).ThenInclude(p => p.IdPuntoOrigenNavigation)
            .Include(r => r.Paquete).ThenInclude(p => p.IdEmpresaNavigation)
            .Include(r => r.Devolucion).ThenInclude(d => d.IdPaqueteNavigation)
            .Include(r => r.Devolucion).ThenInclude(d => d.IdPuntoNavigation)
            .Where(r => r.IdRepartidor == yo && (r.Fecha == hoy || (r.Fecha < hoy && r.Estado != "finalizada"
                && (r.Paquete.Any(p => p.Estado == "en_preparacion" || p.Estado == "enviado" || p.Estado == "en_reparto")
                    || r.Devolucion.Any(d => d.Estado == "pendiente" || d.Estado == "recogida") || r.Estado == "en_curso"))))
            // La que ya está en la calle hoy, las atrasadas (antes las que ya salieron) y la de hoy
            .OrderBy(r => r.Estado == "finalizada" ? 4 : r.Fecha == hoy ? (r.Estado == "en_curso" ? 0 : 3) : r.Estado == "en_curso" ? 1 : 2).ThenBy(r => r.Fecha).ThenBy(r => r.IdRuta)
            .FirstOrDefaultAsync(ct);

        var avisos = await bd.Alerta.AsNoTracking()
            .Where(a => a.IdUsuario == yo && !a.Leida && (a.Tipo == "pedido_cancelado" || a.ClaveTexto == ServicioRepartidores.ClaveAviso))
            .OrderByDescending(a => a.Fecha)
            .Select(a => new AvisoReparto(a.IdAlerta, a.ClaveTexto, a.Parametros, a.Mensaje,
                a.IdPaqueteNavigation != null ? a.IdPaqueteNavigation.NumeroSeguimiento : null, a.Fecha))
            .ToListAsync(ct);
        if (ruta is null) return new RepartoHoy(null, avisos);

        var rec = Recorrido.DesdeJson(ruta.RecorridoPrevisto);
        (double, double)? Punto(short? orden) => rec is not null && orden is > 0 && orden < rec.Paradas ? rec.Puntos[orden.Value] : null;
        var paradas = ruta.Paquete.Select(p => (p.OrdenRuta, P: Punto(p.OrdenRuta), Parada: new ParadaReparto(TipoParada.Paquete, p.IdPaquete,
                p.OrdenRuta ?? 0, p.NumeroSeguimiento, p.Estado, p.TipoEntrega, p.NombreDestinatario,
                p.TipoEntrega == "punto_recogida" && p.IdPuntoNavigation is { } pt ? $"{pt.Direccion}, {pt.CodigoPostal}" : $"{p.DireccionDestino}, {p.CpDestino}",
                p.TelefonoDestino, p.TipoEntrega == "punto_recogida" ? p.IdPuntoNavigation?.NombreComercial : null, p.HoraEstimada, null, null)))
            .Concat(ruta.Devolucion.Select(d => (d.OrdenRuta, P: Punto(d.OrdenRuta), Parada: new ParadaReparto(TipoParada.Devolucion, d.IdDevolucion,
                d.OrdenRuta ?? 0, d.IdPaqueteNavigation.NumeroSeguimiento, d.Estado, "recogida", d.IdPaqueteNavigation.NombreDestinatario,
                d.IdPuntoNavigation is { } pd ? $"{pd.Direccion}, {pd.CodigoPostal}" : $"{d.IdPaqueteNavigation.DireccionDestino}, {d.IdPaqueteNavigation.CpDestino}",
                d.IdPaqueteNavigation.TelefonoDestino, d.IdPuntoNavigation?.NombreComercial, null, null, null))))
            .Concat(ruta.Paquete.Where(p => p.OrdenRecogida is not null).Select(p => (OrdenRuta: p.OrdenRecogida, P: Punto(p.OrdenRecogida), Parada: new ParadaReparto(
                TipoParada.Recogida, p.IdPaquete, p.OrdenRecogida!.Value, p.NumeroSeguimiento, ServicioRutas.EstadoRecogida(p), "recogida",
                ServicioRutas.QuienLoDa(p), $"{p.DireccionOrigen}, {p.CpOrigen}", p.NombreOrigen is null ? p.IdEmpresaNavigation.Telefono : p.TelefonoOrigen,
                p.IdPuntoOrigenNavigation?.NombreComercial, null, null, null, p.FranjaRecogida))))
            .OrderBy(x => x.OrdenRuta ?? short.MaxValue)
            .Select(x => x.Parada with { Latitud = x.P?.Item1, Longitud = x.P?.Item2 })
            .ToList();

        return new RepartoHoy(new RutaReparto(ruta.IdRuta, ruta.Fecha, ruta.Estado, ruta.RevisadaPor is not null, ruta.IdVehiculoNavigation.Matricula,
            ruta.HoraInicio, ruta.HoraFin, (double?)ruta.DistanciaKm,
            await calles.PorCallesAsync(rec?.Puntos.Select(x => new[] { x.Lat, x.Lng }).ToArray() ?? [], ct), paradas), avisos);
    }

    /// <summary>Sale la ruta: los paquetes ya cargados (escaneados) pasan a "en reparto".</summary>
    public async Task<ResultadoInicio> EmpezarAsync(int idRuta, int yo, CancellationToken ct = default, bool oficina = false)
    {
        var ruta = await MiRutaAsync(idRuta, yo, ct, oficina);
        if (ruta.Estado != "planificada") throw new ExcepcionNegocio(409, "Esta ruta ya ha salido o está terminada.");
        if (ruta.RevisadaPor is null) throw new ExcepcionNegocio(409, "Logística todavía no ha revisado esta ruta. Espera a que la revise.");

        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        await mapa.IniciarRutaAsync(idRuta, ct);
        await bd.SaveChangesAsync(ct);
        var paquetes = await bd.Paquete.AsNoTracking().Where(p => p.IdRuta == idRuta && (p.Estado == "enviado" || p.Estado == "en_preparacion"))
            .OrderBy(p => p.OrdenRuta).ToListAsync(ct);
        foreach (var p in paquetes.Where(p => p.Estado == "enviado"))
            await EventoAsync(p.IdPaquete, "en_reparto", yo, idRuta, "sistema", ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
        // Lo que hay que pasar a recoger no se queda atrás: se carga por el camino
        return new ResultadoInicio(paquetes.Where(p => p.Estado == "en_preparacion" && p.OrdenRecogida is null).Select(p => p.NumeroSeguimiento).ToList());
    }

    /// <summary>
    /// Escanea el QR (o escribe el número de seguimiento) de un paquete de su ruta de hoy y lo hace avanzar:
    /// al cargarlo sale del almacén; con la ruta en marcha pasa a reparto; si va a un punto, queda en el punto.
    /// La entrega en un domicilio no se hace con el escaneo: necesita el código, el DNI y la firma.
    /// </summary>
    public async Task<ResultadoEscaneo> EscanearAsync(PeticionEscaneo p, int yo, CancellationToken ct = default, bool oficina = false)
    {
        var codigo = p.Codigo?.Trim() ?? "";
        if (codigo.Length is 0 or > 64) throw new ExcepcionNegocio(400, "Escanea el código QR o escribe el número de seguimiento.");
        var numero = codigo.ToUpperInvariant();
        var hoy = Hoy;
        var paquete = await bd.Paquete.AsNoTracking().Include(x => x.IdRutaNavigation)
                          .FirstOrDefaultAsync(x => x.CodigoQr == codigo || x.NumeroSeguimiento == numero, ct)
                      ?? throw new ExcepcionNegocio(404, "Ese código no es de ningún paquete.");
        // El QR de un paquete ya entregado es el de su devolución: escanearlo es recogerla
        if (paquete.Estado == "entregado" && await bd.Devolucion.AsNoTracking()
                .Where(d => d.IdPaquete == paquete.IdPaquete && d.Estado == "pendiente" && d.IdRuta != null)
                .Select(d => (int?)d.IdDevolucion).FirstOrDefaultAsync(ct) is { } idDevolucion)
        {
            await RecogerAsync(idDevolucion, yo, ct, oficina);
            return new ResultadoEscaneo(paquete.IdPaquete, paquete.NumeroSeguimiento, "pendiente", "recogida");
        }
        if (paquete.IdRutaNavigation is not { } ruta || (!oficina && ruta.IdRepartidor != yo) || ruta.Fecha > hoy)
            throw new ExcepcionNegocio(409, $"El paquete {paquete.NumeroSeguimiento} no está en tu ruta de hoy.");
        if (paquete.Estado == "cancelado")
            throw new ExcepcionNegocio(409, $"El paquete {paquete.NumeroSeguimiento} está CANCELADO. No lo entregues: devuélvelo al almacén.");

        var anterior = paquete.Estado;
        var enMarcha = ruta.Estado == "en_curso";
        var pasos = (paquete.Estado, paquete.TipoEntrega) switch
        {
            ("en_preparacion", _) => enMarcha ? ["enviado", "en_reparto"] : new[] { "enviado" },
            ("enviado", _) when enMarcha => ["en_reparto"],
            ("enviado", _) => throw new ExcepcionNegocio(409, "Ya está cargado. Pasará a reparto al empezar la ruta."),
            ("en_reparto", "punto_recogida") => ["en_punto_recogida"],
            ("en_reparto", _) => throw new ExcepcionNegocio(409, "Para entregarlo en el domicilio usa Entregar: hacen falta el código, el DNI y la firma."),
            _ => throw new ExcepcionNegocio(409, $"El paquete {paquete.NumeroSeguimiento} ya no se puede mover desde la ruta."),
        };
        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        foreach (var estado in pasos)
            await EventoAsync(paquete.IdPaquete, estado, yo, ruta.IdRuta, "escaneo_qr", ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
        if (pasos[^1] == "en_punto_recogida") await aviso.EnviarAsync(paquete.IdPaquete);
        return new ResultadoEscaneo(paquete.IdPaquete, paquete.NumeroSeguimiento, anterior, pasos[^1]);
    }

    /// <summary>Entrega en el domicilio: el código de 4 cifras del destinatario, el DNI de quien lo recoge y su firma.</summary>
    public async Task EntregarAsync(int idPaquete, PeticionEntrega p, int yo, CancellationToken ct = default, bool oficina = false)
    {
        var paquete = await MiPaqueteEnCursoAsync(idPaquete, yo, ct, oficina);
        if (paquete.Estado == "cancelado")
            throw new ExcepcionNegocio(409, "Este paquete está CANCELADO. No lo entregues: devuélvelo al almacén.");
        if (paquete.Estado != "en_reparto" || paquete.TipoEntrega != "domicilio")
            throw new ExcepcionNegocio(409, "Este paquete no se puede entregar ahora en el domicilio.");
        if (p.Codigo?.Trim() != paquete.CodigoRecogida)
            throw new ExcepcionNegocio(400, "El código de entrega no coincide. Pídeselo al destinatario: lo tiene en su seguimiento.");
        var dni = p.Dni?.Trim().ToUpperInvariant();
        if (!Validaciones.EsDniONie(dni)) throw new ExcepcionNegocio(400, "El DNI o NIE no es válido.");
        var firma = LeerFirma(p.Firma);

        var ruta = await almacen.GuardarAsync(new MemoryStream(firma), $"firma-{paquete.NumeroSeguimiento}.png", ct, "firmas");
        try
        {
            await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
            await bd.Paquete.Where(x => x.IdPaquete == idPaquete)
                .ExecuteUpdateAsync(x => x.SetProperty(y => y.DniReceptor, dni).SetProperty(y => y.FirmaUrl, ruta), ct);
            await EventoAsync(idPaquete, "entregado", yo, paquete.IdRuta, "escaneo_qr", ct);
            if (transaccion is not null) await transaccion.CommitAsync(ct);
        }
        catch
        {
            await almacen.BorrarAsync(ruta, CancellationToken.None);
            throw;
        }
    }

    /// <summary>No se ha podido entregar (ausente, dirección mal...): avisa a logística. El paquete sigue en la ruta.</summary>
    public async Task<ResultadoIncidencia> IncidenciaAsync(int idPaquete, PeticionIncidencia p, int yo, CancellationToken ct = default, bool oficina = false)
    {
        var paquete = await MiPaqueteEnCursoAsync(idPaquete, yo, ct, oficina);
        if (p.Tipo is null || !TiposIncidencia.Contains(p.Tipo)) throw new ExcepcionNegocio(400, "Elige qué ha pasado.");
        var descripcion = Validaciones.Limpio(p.Descripcion);
        if (descripcion?.Length > 255) throw new ExcepcionNegocio(400, "La descripción puede tener como mucho 255 caracteres.");
        var foto = string.IsNullOrEmpty(p.Foto) ? ((byte[] Contenido, string Extension)?)null : LeerFoto(p.Foto);
        var posicion = await UltimaPosicionAsync(paquete.IdRuta, ct);
        var numero = paquete.NumeroSeguimiento;
        var incidencia = new IncidenciaPaquete
        {
            IdPaquete = idPaquete, Tipo = p.Tipo, Descripcion = descripcion, Fecha = DateTime.Now, IdUsuario = yo,
            Latitud = posicion?.Latitud, Longitud = posicion?.Longitud,
            FotoUrl = foto is { } f ? await almacen.GuardarAsync(new MemoryStream(f.Contenido), numero + f.Extension, ct, "incidencias") : null,
        };
        bd.IncidenciaPaquete.Add(incidencia);
        try { await bd.SaveChangesAsync(ct); }
        catch when (incidencia.FotoUrl is not null)
        {
            await almacen.BorrarAsync(incidencia.FotoUrl, CancellationToken.None);
            throw;
        }
        return new ResultadoIncidencia(incidencia.IdIncidenciaPaquete, await AvisarLogisticaAsync(numero, incidencia, yo, ct));
    }

    /// <summary>Correo interno a las cuentas de Logística, con el enlace a la foto. Si falla, la incidencia ya está guardada y su alerta también.</summary>
    private async Task<bool> AvisarLogisticaAsync(string numero, IncidenciaPaquete i, int yo, CancellationToken ct)
    {
        try
        {
            var quienes = await bd.Empleado.Where(e => e.IdUsuario != yo && e.IdUsuarioNavigation.Activo != false && e.IdUsuarioNavigation.TipoEmail == "corporativo"
                    && bd.Configuracion.Any(c => c.Clave == "departamento_alertas_reparto" && c.Valor == e.IdDepartamentoNavigation.Nombre))
                .Select(e => e.IdUsuario).ToListAsync(ct);
            if (quienes.Count == 0) return false;
            await correo.AvisarDentroAsync(yo, quienes, $"Entrega fallida: {numero}",
                $"El paquete {numero} no se ha podido entregar.\n\nMotivo: {i.Tipo.Replace('_', ' ')}\nNota: {i.Descripcion ?? "sin nota"}\nFecha: {i.Fecha:dd/MM/yyyy HH:mm}\n\n"
                + (i.FotoUrl is null ? "Sin foto. Detalle del paquete:" : "Foto del justificante:")
                + $"\n{web.Base}/logistica/pruebas-entrega?numero={numero}", ct);
            return true;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning(e, "La incidencia {Id} está guardada, pero no se ha podido avisar por correo", i.IdIncidenciaPaquete);
            return false;
        }
    }

    /// <summary>Por el contenido, no por lo que diga: un JPG o un PNG de verdad.</summary>
    public static (byte[] Contenido, string Extension) LeerFoto(string dataUrl)
    {
        var coma = dataUrl.IndexOf(";base64,", StringComparison.Ordinal);
        var bytes = new byte[dataUrl.Length];
        if (coma < 0 || !dataUrl.StartsWith("data:image/", StringComparison.Ordinal) || !Convert.TryFromBase64String(dataUrl[(coma + 8)..], bytes, out var n))
            throw new ExcepcionNegocio(400, "La foto no se ha podido leer. Hazla otra vez.");
        if (n > MaxBytesFoto) throw new ExcepcionNegocio(400, "La foto puede tener como mucho 8 MB.");
        var foto = bytes[..n];
        foreach (var ext in new[] { ".jpg", ".png" })
            if (Ficheros.EsLoQueDice(ext, new MemoryStream(foto))) return (foto, ext);
        throw new ExcepcionNegocio(400, "La foto tiene que ser JPG o PNG.");
    }

    /// <summary>Recoge una devolución de su ruta en marcha. Llega al almacén al terminar la ruta.</summary>
    public async Task RecogerAsync(int idDevolucion, int yo, CancellationToken ct = default, bool oficina = false)
    {
        var hoy = Hoy;
        var d = await bd.Devolucion.Include(x => x.IdRutaNavigation).FirstOrDefaultAsync(x => x.IdDevolucion == idDevolucion, ct)
                ?? throw new ExcepcionNegocio(404, "No existe esa devolución.");
        if (d.IdRutaNavigation is not { } ruta || (!oficina && ruta.IdRepartidor != yo) || ruta.Fecha > hoy)
            throw new ExcepcionNegocio(409, "Esa devolución no está en tu ruta de hoy.");
        if (ruta.Estado != "en_curso") throw new ExcepcionNegocio(409, "Empieza la ruta antes de recoger.");
        if (d.Estado != "pendiente") throw new ExcepcionNegocio(409, "Esa devolución ya está recogida.");
        d.Estado = "recogida";
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Vuelve al almacén: la ruta termina, el vehículo queda libre (con los km de la ruta) y lo recogido se da por recibido.
    /// Lo que no se ha entregado se queda en la ruta para que logística lo reparta otro día.
    /// </summary>
    public async Task<ResultadoFin> TerminarAsync(int idRuta, int yo, CancellationToken ct = default, bool oficina = false)
    {
        var ruta = await MiRutaAsync(idRuta, yo, ct, oficina);
        if (ruta.Estado != "en_curso") throw new ExcepcionNegocio(409, "Esta ruta no está en marcha.");
        // Antes de tocar nada: lo que no se ha hecho sale ahora de la ruta
        var foto = historico.Configurado ? await FotoAsync(ruta, ct) : null;

        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        ruta.Estado = "finalizada";
        ruta.HoraFin = TimeOnly.FromDateTime(DateTime.Now);
        var vehiculo = await bd.Vehiculo.FirstAsync(v => v.IdVehiculo == ruta.IdVehiculo, ct);
        if (vehiculo.Estado == "en_ruta") vehiculo.Estado = "disponible";
        vehiculo.Kilometros += (int)Math.Round(ruta.DistanciaKm ?? 0);
        var recogidas = await bd.Devolucion.Include(d => d.IdPaqueteNavigation)
            .Where(d => d.IdRuta == idRuta && d.Estado == "recogida").ToListAsync(ct);
        foreach (var d in recogidas) d.Estado = "recibida";
        await bd.SaveChangesAsync(ct);
        foreach (var d in recogidas.Where(d => d.IdPaqueteNavigation.Estado is "entregado" or "en_punto_recogida"))
            await EventoAsync(d.IdPaquete, "devuelto", yo, idRuta, "sistema", ct);
        var sinEntregar = await bd.Paquete.AsNoTracking().Where(p => p.IdRuta == idRuta && p.Estado == "en_reparto")
            .OrderBy(p => p.OrdenRuta).Select(p => p.NumeroSeguimiento).ToListAsync(ct);
        // Lo que no se ha podido recoger, o no llegó a cargarse, vuelve a quedar sin ruta para llevarlo otro día
        await bd.Paquete.Where(p => p.IdRuta == idRuta && p.Estado == "en_preparacion").ExecuteUpdateAsync(p => p
            .SetProperty(x => x.IdRuta, (int?)null).SetProperty(x => x.OrdenRuta, (short?)null).SetProperty(x => x.OrdenRecogida, (short?)null)
            .SetProperty(x => x.HoraEstimada, (TimeOnly?)null), ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
        if (foto is not null) await historico.GuardarAsync(foto with { HoraFin = ruta.HoraFin }, CancellationToken.None);
        return new ResultadoFin(sinEntregar, recogidas.Count);
    }

    /// <summary>La ruta con sus paradas, para el histórico. Sin nombres ni direcciones: basta con el número y el código postal.</summary>
    private async Task<RutaTerminada> FotoAsync(Ruta ruta, CancellationToken ct)
    {
        var rec = Recorrido.DesdeJson(ruta.RecorridoPrevisto);
        PuntoRuta? Sitio(short? orden) => rec is not null && orden is > 0 && orden < rec.Paradas ? new(rec.Puntos[orden.Value].Lat, rec.Puntos[orden.Value].Lng) : null;
        var paquetes = await bd.Paquete.AsNoTracking().Include(p => p.IdPuntoNavigation).Where(p => p.IdRuta == ruta.IdRuta).ToListAsync(ct);
        var devoluciones = await bd.Devolucion.AsNoTracking().Include(d => d.IdPaqueteNavigation).Include(d => d.IdPuntoNavigation)
            .Where(d => d.IdRuta == ruta.IdRuta).ToListAsync(ct);
        var paradas = paquetes.Select(p => new ParadaRuta(p.OrdenRuta ?? 0, TipoParada.Paquete, p.NumeroSeguimiento, p.Estado,
                p.TipoEntrega == "punto_recogida" && p.IdPuntoNavigation is { } punto ? punto.CodigoPostal : p.CpDestino, Sitio(p.OrdenRuta)))
            .Concat(paquetes.Where(p => p.OrdenRecogida is not null).Select(p => new ParadaRuta(p.OrdenRecogida!.Value, TipoParada.Recogida,
                p.NumeroSeguimiento, ServicioRutas.EstadoRecogida(p), p.CpOrigen, Sitio(p.OrdenRecogida))))
            .Concat(devoluciones.Select(d => new ParadaRuta(d.OrdenRuta ?? 0, TipoParada.Devolucion, d.IdPaqueteNavigation.NumeroSeguimiento, d.Estado,
                d.IdPuntoNavigation?.CodigoPostal ?? d.IdPaqueteNavigation.CpDestino, Sitio(d.OrdenRuta))))
            .OrderBy(p => p.Orden).ToArray();
        var repartidor = await bd.Usuario.Where(u => u.IdUsuario == ruta.IdRepartidor).Select(u => u.Nombre + " " + u.Apellidos).FirstAsync(ct);
        var matricula = await bd.Vehiculo.Where(v => v.IdVehiculo == ruta.IdVehiculo).Select(v => v.Matricula).FirstAsync(ct);
        return new RutaTerminada(ruta.IdRuta, ruta.Fecha, repartidor.Trim(), matricula, ruta.HoraInicio, ruta.HoraFin, (double?)ruta.DistanciaKm, paradas,
            rec?.Puntos.Select(p => new PuntoRuta(p.Lat, p.Lng)).ToArray() ?? []);
    }

    public async Task LeerAvisoAsync(int idAlerta, int yo, CancellationToken ct = default)
    {
        if (await bd.Alerta.Where(a => a.IdAlerta == idAlerta && a.IdUsuario == yo).ExecuteUpdateAsync(a => a.SetProperty(x => x.Leida, true), ct) == 0)
            throw new ExcepcionNegocio(404, "No se ha encontrado ese aviso.");
    }

    // ---------------------------------------------------------------------

    private static DateOnly Hoy => DateOnly.FromDateTime(DateTime.Now);

    /// <param name="oficina">Quien lo hace es logística desde su aplicación: vale cualquier ruta, y en el historial queda que ha sido esa persona.</param>
    private async Task<Ruta> MiRutaAsync(int idRuta, int yo, CancellationToken ct, bool oficina)
    {
        var ruta = await bd.Ruta.FirstOrDefaultAsync(r => r.IdRuta == idRuta && (oficina || r.IdRepartidor == yo), ct)
                   ?? throw new ExcepcionNegocio(404, "Esa ruta no es tuya.");
        if (ruta.Fecha > Hoy) throw new ExcepcionNegocio(409, "Esa ruta es de otro día.");
        return ruta;
    }

    private async Task<Paquete> MiPaqueteEnCursoAsync(int idPaquete, int yo, CancellationToken ct, bool oficina)
    {
        var hoy = Hoy;
        var paquete = await bd.Paquete.AsNoTracking().Include(p => p.IdRutaNavigation).FirstOrDefaultAsync(p => p.IdPaquete == idPaquete, ct)
                      ?? throw new ExcepcionNegocio(404, "No existe ese paquete.");
        if (paquete.IdRutaNavigation is not { } ruta || (!oficina && ruta.IdRepartidor != yo) || ruta.Fecha > hoy)
            throw new ExcepcionNegocio(409, "Ese paquete no está en tu ruta de hoy.");
        if (ruta.Estado != "en_curso") throw new ExcepcionNegocio(409, "Empieza la ruta antes de entregar.");
        return paquete;
    }

    /// <summary>Un evento con la última posición conocida de la furgoneta. El trigger valida el cambio y actualiza el paquete.</summary>
    private async Task EventoAsync(int idPaquete, string estado, int yo, int? idRuta, string origen, CancellationToken ct)
    {
        var posicion = await UltimaPosicionAsync(idRuta, ct);
        var ciudad = idRuta is null ? null
            : await bd.Ruta.Where(r => r.IdRuta == idRuta).Select(r => r.IdAlmacenNavigation != null ? r.IdAlmacenNavigation.Ciudad : null).FirstOrDefaultAsync(ct);
        bd.EventoSeguimiento.Add(new EventoSeguimiento
        {
            IdPaquete = idPaquete, Estado = estado, Fecha = DateTime.Now, IdUsuario = yo, Origen = origen, Ciudad = ciudad,
            Latitud = posicion?.Latitud, Longitud = posicion?.Longitud,
        });
        await bd.SaveChangesAsync(ct);
    }

    private Task<PosicionVehiculo?> UltimaPosicionAsync(int? idRuta, CancellationToken ct) => idRuta is null
        ? Task.FromResult<PosicionVehiculo?>(null)
        : bd.PosicionVehiculo.AsNoTracking().Where(p => p.IdRuta == idRuta).OrderByDescending(p => p.FechaHora).ThenByDescending(p => p.IdPosicion).FirstOrDefaultAsync(ct);

    /// <summary>La firma tiene que ser un PNG de verdad y no muy grande. Nunca se guarda lo que no lo es.</summary>
    public static byte[] LeerFirma(string? dataUrl)
    {
        const string prefijo = "data:image/png;base64,";
        if (dataUrl is null || !dataUrl.StartsWith(prefijo, StringComparison.Ordinal))
            throw new ExcepcionNegocio(400, "Falta la firma de quien recoge el paquete.");
        byte[] bytes;
        try { bytes = Convert.FromBase64String(dataUrl[prefijo.Length..]); }
        catch (FormatException) { throw new ExcepcionNegocio(400, "La firma no se ha podido leer. Vuelve a firmar."); }
        if (bytes.Length > MaxBytesFirma) throw new ExcepcionNegocio(400, "La firma ocupa demasiado. Borra y vuelve a firmar.");
        if (bytes.Length < CabeceraPng.Length || !bytes.AsSpan(0, CabeceraPng.Length).SequenceEqual(CabeceraPng))
            throw new ExcepcionNegocio(400, "La firma no se ha podido leer. Vuelve a firmar.");
        return bytes;
    }
}
