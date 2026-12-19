using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Colaboradores;

/// <param name="CodigoQr">Lo que lleva el QR de la etiqueta (el del paquete).</param>
public sealed record PaqueteEnEspera(int Id, string Numero, string CodigoQr, string Destinatario, string Empresa, DateTime? Llegada, int Dias, bool FueraDePlazo);

public sealed record DevolucionPunto(int Id, string Numero, string CodigoQr, string Destinatario, string Empresa, string? Motivo, string Estado, DateTime Fecha);

public sealed record ComisionPunto(int Id, DateOnly Fecha, string Numero, decimal Importe, bool Pagada);

/// <summary>Todo lo que ve un punto de recogida en su pantalla.</summary>
public sealed record ResumenPunto(
    string Nombre, decimal? PorcentajeComision, int DiasPlazo, List<PaqueteEnEspera> EnEspera, List<DevolucionPunto> Devoluciones,
    List<ComisionPunto> Comisiones, decimal ComisionPendiente, decimal ComisionPagada);

/// <param name="Codigo">El QR escaneado o el número de seguimiento.</param>
/// <param name="CodigoRecogida">Las 4 cifras que tiene el destinatario.</param>
/// <param name="Firma">PNG de la firma en pantalla, como data URL.</param>
public sealed record PeticionEntregaPunto(string? Codigo, string? CodigoRecogida, string? Dni, string? Firma);

/// <param name="Motivo">Solo si el cliente no la había pedido por la web.</param>
public sealed record PeticionDevolucionPunto(string? Codigo, string? Motivo);

/// <param name="CodigoRecogida">Las 4 cifras que el cliente ve en Mis pedidos.</param>
/// <param name="Pagar">Sin esto solo dice cuánto es, para preparar el dinero.</param>
public sealed record PeticionReembolsoPunto(string? Codigo, string? CodigoRecogida, bool Pagar = false);

public sealed record ReembolsoPunto(string Numero, string Cliente, decimal Importe);

/// <summary>
/// El punto de recogida: entrega los paquetes que esperan en su tienda y recibe devoluciones.
/// Solo un punto aprobado y activo, y solo con lo suyo. Cada entrega y cada devolución recibida le dan su comisión
/// (porcentaje de la tarifa del paquete), igual que en los datos de prueba.
/// </summary>
public sealed class ServicioPunto(AmasonContext bd, AlmacenAdjuntos almacen)
{
    public async Task<ResumenPunto> ResumenAsync(int yo, CancellationToken ct = default)
    {
        var punto = await PuntoAsync(yo, ct);
        var plazo = await DiasPlazoAsync(ct);
        var ahora = DateTime.Now;

        var espera = await bd.Paquete.AsNoTracking()
            .Where(p => p.IdPunto == yo && p.Estado == "en_punto_recogida")
            .Select(p => new
            {
                p.IdPaquete, p.NumeroSeguimiento, p.CodigoQr, p.NombreDestinatario, Empresa = p.IdEmpresaNavigation.Nombre,
                Llegada = p.EventoSeguimiento.Where(e => e.Estado == "en_punto_recogida").Max(e => (DateTime?)e.Fecha),
            })
            .ToListAsync(ct);
        var devoluciones = await bd.Devolucion.AsNoTracking()
            .Where(d => d.IdPunto == yo)
            .OrderBy(d => d.Estado == "pendiente" ? 0 : 1).ThenByDescending(d => d.FechaSolicitud).Take(50)
            .Select(d => new DevolucionPunto(d.IdDevolucion, d.IdPaqueteNavigation.NumeroSeguimiento, d.IdPaqueteNavigation.CodigoQr,
                d.IdPaqueteNavigation.NombreDestinatario, d.IdPaqueteNavigation.IdEmpresaNavigation.Nombre, d.Motivo, d.Estado, d.FechaSolicitud))
            .ToListAsync(ct);
        var comisiones = await bd.Comision.AsNoTracking().Where(c => c.IdPunto == yo)
            .OrderByDescending(c => c.Fecha).ThenByDescending(c => c.IdComision)
            .Select(c => new ComisionPunto(c.IdComision, c.Fecha, c.IdPaqueteNavigation.NumeroSeguimiento, c.Importe, c.Pagada))
            .ToListAsync(ct);

        return new ResumenPunto(punto.NombreComercial, punto.PorcentajeComision, plazo,
            espera.OrderBy(p => p.Llegada).Select(p =>
            {
                var dias = p.Llegada is { } l ? (int)(ahora - l).TotalDays : 0;
                return new PaqueteEnEspera(p.IdPaquete, p.NumeroSeguimiento, p.CodigoQr, p.NombreDestinatario, p.Empresa, p.Llegada, dias, dias > plazo);
            }).ToList(),
            devoluciones, comisiones,
            comisiones.Where(c => !c.Pagada).Sum(c => c.Importe), comisiones.Where(c => c.Pagada).Sum(c => c.Importe));
    }

    /// <summary>Entrega en el punto: el código de 4 cifras del destinatario, el DNI de quien lo recoge y su firma.</summary>
    public async Task<string> EntregarAsync(int yo, PeticionEntregaPunto p, CancellationToken ct = default)
    {
        var punto = await PuntoAsync(yo, ct);
        var paquete = await PaqueteAsync(p.Codigo, ct);
        if (paquete.IdPunto != yo) throw new ExcepcionNegocio(409, "Este paquete no se recoge en tu punto.");
        if (paquete.Estado == "cancelado") throw new ExcepcionNegocio(409, "Este paquete está CANCELADO: no lo entregues.");
        if (paquete.Estado != "en_punto_recogida") throw new ExcepcionNegocio(409, "Este paquete todavía no ha llegado a tu punto o ya se ha entregado.");
        if (p.CodigoRecogida?.Trim() != paquete.CodigoRecogida)
            throw new ExcepcionNegocio(400, "El código de recogida no coincide. Pídeselo al destinatario: lo tiene en su seguimiento.");
        var dni = p.Dni?.Trim().ToUpperInvariant();
        if (!Validaciones.EsDniONie(dni)) throw new ExcepcionNegocio(400, "El DNI o NIE no es válido.");
        var firma = ServicioReparto.LeerFirma(p.Firma);

        var ruta = await almacen.GuardarAsync(new MemoryStream(firma), $"firma-{paquete.NumeroSeguimiento}.png", ct, "firmas");
        try
        {
            await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
            await bd.Paquete.Where(x => x.IdPaquete == paquete.IdPaquete)
                .ExecuteUpdateAsync(x => x.SetProperty(y => y.DniReceptor, dni).SetProperty(y => y.FirmaUrl, ruta), ct);
            bd.EventoSeguimiento.Add(new EventoSeguimiento
            {
                IdPaquete = paquete.IdPaquete, Estado = "entregado", Fecha = DateTime.Now, IdUsuario = yo, Origen = "escaneo_qr",
                Ciudad = punto.Ciudad, Latitud = punto.Latitud, Longitud = punto.Longitud,
            });
            await bd.SaveChangesAsync(ct);
            await ComisionAsync(punto, paquete, ct);
            if (transaccion is not null) await transaccion.CommitAsync(ct);
        }
        catch
        {
            await almacen.BorrarAsync(ruta, CancellationToken.None);
            throw;
        }
        return paquete.NumeroSeguimiento;
    }

    /// <summary>
    /// El cliente deja en el punto un paquete que ya recibió para devolverlo: nace la devolución, pendiente de que
    /// la recoja un repartidor. Una devolución por paquete. Si ya la había pedido para que fueran a su casa y todavía
    /// no está en ninguna ruta, pasa a ser de este punto.
    /// </summary>
    public async Task<int> RecibirDevolucionAsync(int yo, PeticionDevolucionPunto p, CancellationToken ct = default)
    {
        var punto = await PuntoAsync(yo, ct);
        var paquete = await PaqueteAsync(p.Codigo, ct);
        if (paquete.Estado != "entregado") throw new ExcepcionNegocio(409, "Solo se pueden devolver paquetes ya entregados.");
        var devolucion = await bd.Devolucion.FirstOrDefaultAsync(d => d.IdPaquete == paquete.IdPaquete, ct);
        if (devolucion is { IdPunto: null, IdRuta: not null, Estado: "pendiente" })
            throw new ExcepcionNegocio(409, "Un repartidor ya tiene previsto recoger este paquete en casa del cliente.");
        if (devolucion is not (null or { IdPunto: null, Estado: "pendiente" }))
            throw new ExcepcionNegocio(409, "Este paquete ya tiene una devolución.");
        var motivo = devolucion?.Motivo ?? Validaciones.Limpio(p.Motivo) ?? throw new ExcepcionNegocio(400, "Escribe el motivo de la devolución.");
        if (motivo.Length > 255) throw new ExcepcionNegocio(400, "El motivo puede tener como mucho 255 caracteres.");

        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        if (devolucion is null)
            bd.Devolucion.Add(devolucion = new Devolucion { IdPaquete = paquete.IdPaquete, Motivo = motivo, Estado = "pendiente", FechaSolicitud = DateTime.Now });
        devolucion.IdPunto = yo;
        await bd.SaveChangesAsync(ct);
        await ComisionAsync(punto, paquete, ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
        return devolucion.IdDevolucion;
    }

    /// <summary>
    /// El cliente viene a por el dinero de una devolución ya comprobada que no se pagó con tarjeta. Vale cualquier punto.
    /// El número sale en la etiqueta: lo que demuestra que es él es el código de 4 cifras de sus pedidos.
    /// </summary>
    public async Task<ReembolsoPunto> ReembolsarAsync(int yo, PeticionReembolsoPunto p, CancellationToken ct = default)
    {
        await PuntoAsync(yo, ct);
        var paquete = await PaqueteAsync(p.Codigo, ct);
        if (p.CodigoRecogida?.Trim() != paquete.CodigoRecogida)
            throw new ExcepcionNegocio(400, "El código no coincide. Pídeselo al cliente: lo tiene en Mis pedidos, en su devolución.");
        await ServicioDevoluciones.Turno.WaitAsync(ct);
        try
        {
            var pago = await bd.Pago.Include(x => x.IdDevolucionNavigation)
                           .FirstOrDefaultAsync(x => x.IdDevolucionNavigation!.IdPaquete == paquete.IdPaquete && x.Metodo == "efectivo" && x.Estado == "pendiente", ct)
                       ?? throw new ExcepcionNegocio(409, "Este paquete no tiene dinero pendiente de recoger.");
            var vista = new ReembolsoPunto(paquete.NumeroSeguimiento, paquete.NombreDestinatario, pago.Importe);
            if (!p.Pagar) return vista;
            pago.Estado = "reembolsado";
            pago.Fecha = DateTime.Now;
            pago.IdDevolucionNavigation!.Estado = "reembolsada";
            pago.IdDevolucionNavigation.FechaReembolso = DateTime.Now;
            await bd.SaveChangesAsync(CancellationToken.None);
            return vista;
        }
        finally
        {
            ServicioDevoluciones.Turno.Release();
        }
    }

    // ---------------------------------------------------------------------

    /// <summary>Solo un punto aprobado y activo puede trabajar; el resto ve el estado de su solicitud en su cuenta.</summary>
    private async Task<PuntoColaborador> PuntoAsync(int yo, CancellationToken ct)
    {
        var punto = await bd.PuntoColaborador.AsNoTracking().FirstOrDefaultAsync(p => p.IdUsuario == yo, ct)
                    ?? throw new ExcepcionNegocio(403, "Esta pantalla es solo para los puntos de recogida.");
        if (punto.Estado != "aprobada" || punto.Activo == false)
            throw new ExcepcionNegocio(403, "Tu punto de recogida todavía no está aprobado o está de baja.");
        return punto;
    }

    private async Task<Paquete> PaqueteAsync(string? codigo, CancellationToken ct)
    {
        var texto = codigo?.Trim() ?? "";
        if (texto.Length is 0 or > 64) throw new ExcepcionNegocio(400, "Escanea el código QR o escribe el número de seguimiento.");
        var numero = texto.ToUpperInvariant();
        return await bd.Paquete.AsNoTracking().Include(x => x.IdTarifaNavigation)
                   .FirstOrDefaultAsync(x => x.CodigoQr == texto || x.NumeroSeguimiento == numero, ct)
               ?? throw new ExcepcionNegocio(404, "Ese código no es de ningún paquete.");
    }

    /// <summary>Comisión del punto: su porcentaje sobre la tarifa del paquete. Los puntos propios no cobran comisión.</summary>
    private async Task ComisionAsync(PuntoColaborador punto, Paquete paquete, CancellationToken ct)
    {
        if (punto.Propio || punto.PorcentajeComision is not > 0) return;
        bd.Comision.Add(new Comision
        {
            IdPunto = punto.IdUsuario, IdPaquete = paquete.IdPaquete, Fecha = DateOnly.FromDateTime(DateTime.Now),
            Importe = Math.Round(paquete.IdTarifaNavigation.Precio * punto.PorcentajeComision.Value / 100, 2, MidpointRounding.AwayFromZero),
        });
        await bd.SaveChangesAsync(ct);
    }

    private async Task<int> DiasPlazoAsync(CancellationToken ct) =>
        int.TryParse(await bd.Configuracion.Where(c => c.Clave == "dias_plazo_recogida").Select(c => c.Valor).FirstOrDefaultAsync(ct), out var d) ? d : 7;
}
