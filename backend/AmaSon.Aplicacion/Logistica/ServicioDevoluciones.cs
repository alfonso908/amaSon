using System.Globalization;
using System.Text.Json;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Pagos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AmaSon.Aplicacion.Logistica;

/// <param name="FechaRecogida">Cuándo se recoge en casa del cliente. Sin fecha ni punto, la lleva él y todavía no la ha entregado.</param>
/// <param name="Efectivo">Lo que el cliente tiene todavía por recoger en un punto.</param>
public sealed record DevolucionAdmin(
    int Id, string Numero, int? IdPedido, string Cliente, List<string> Productos, string? Motivo, string Estado, DateTime Fecha,
    DateOnly? FechaRecogida, string? FranjaRecogida, string? Punto, bool Verificada, decimal? Reembolso, decimal? Efectivo, DateTime? FechaReembolso);

/// <param name="Tarjeta">Vuelve a la tarjeta con la que se pagó.</param>
/// <param name="Efectivo">Lo recoge el cliente en un punto de recogida.</param>
/// <param name="DejaDeDeberse">Pagos pendientes del pedido que ya no se cobran.</param>
public sealed record Reembolso(decimal Tarjeta, decimal Efectivo, decimal DejaDeDeberse);

/// <summary>Dónde recoge el cliente su dinero y con qué código.</summary>
public sealed record EfectivoPorRecoger(decimal Importe, string? Punto, string Codigo);

/// <summary>
/// La vuelta de una compra al almacén: la etiqueta para el cliente, la comprobación de logística cuando llega y el reembolso.
/// Recogerla y traerla es cosa de las rutas, del repartidor y de los puntos, igual que en un envío.
/// </summary>
public sealed class ServicioDevoluciones(AmasonContext bd, ClienteRedsys redsys, ILogger<ServicioDevoluciones> log)
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    /// <summary>
    /// Para no pagar dos veces la misma devolución (dos clics, dos personas a la vez).
    /// shortcut: solo vale con una API en marcha; con varias, bloquear la fila de la devolución en la base.
    /// </summary>
    internal static readonly SemaphoreSlim Turno = new(1, 1);

    public async Task<List<DevolucionAdmin>> ListarAsync(string? estado, CancellationToken ct = default)
    {
        var q = bd.Devolucion.AsNoTracking();
        if (Validaciones.Limpio(estado) is { } e) q = q.Where(d => d.Estado == e);
        return await q.OrderBy(d => d.Estado == "recibida" && d.ReembolsadoPor == null ? 0 : d.Estado == "reembolsada" ? 2 : 1)
            .ThenByDescending(d => d.FechaSolicitud).Take(200)   // shortcut: las 200 primeras; si hay más, paginar
            .Select(d => new DevolucionAdmin(d.IdDevolucion, d.IdPaqueteNavigation.NumeroSeguimiento, d.IdPaqueteNavigation.IdPedido,
                d.IdPaqueteNavigation.NombreDestinatario,
                d.IdPaqueteNavigation.IdPedidoNavigation!.LineaPedido.Where(l => l.IdPaquete == null || l.IdPaquete == d.IdPaquete)
                    .Select(l => l.Cantidad + " x " + l.IdProductoNavigation.Nombre).ToList(),
                d.Motivo, d.Estado, d.FechaSolicitud, d.IdPaqueteNavigation.FechaRecogida, d.IdPaqueteNavigation.FranjaRecogida,
                d.IdPuntoNavigation!.NombreComercial, d.ReembolsadoPor != null, d.ImporteReembolso,
                d.Pago.Where(p => p.Metodo == "efectivo" && p.Estado == "pendiente").Sum(p => (decimal?)p.Importe), d.FechaReembolso))
            .ToListAsync(ct);
    }

    /// <summary>La etiqueta en PDF. Solo del que hizo el pedido y mientras el paquete no haya vuelto.</summary>
    public async Task<(byte[] Pdf, string Nombre)> EtiquetaAsync(int idUsuario, int idPedido, string numero, CancellationToken ct = default)
    {
        var d = await bd.Devolucion.AsNoTracking().Include(x => x.IdPaqueteNavigation)
                    .FirstOrDefaultAsync(x => x.IdPaqueteNavigation.NumeroSeguimiento == numero && x.IdPaqueteNavigation.IdPedido == idPedido
                        && x.IdPaqueteNavigation.IdPedidoNavigation!.IdClienteNavigation.IdUsuario == idUsuario, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa devolución.");
        if (d.Estado is not ("pendiente" or "recogida")) throw new ExcepcionNegocio(409, "Este paquete ya ha vuelto: no necesita etiqueta.");
        var almacen = await bd.Almacen.AsNoTracking().Where(a => a.Activo != false).OrderBy(a => a.IdAlmacen)
            .Select(a => $"{a.Direccion}, {a.CodigoPostal} {a.Ciudad}").FirstOrDefaultAsync(ct);
        return (EtiquetaDevolucionPdf.Generar(d, almacen ?? "Almacén de amaSón"), $"devolucion_{numero}.pdf");
    }

    /// <summary>Qué se va a devolver, para enseñarlo antes de confirmar. No cambia nada.</summary>
    public async Task<Reembolso> CalcularAsync(int id, CancellationToken ct = default) => (await CuentaAsync(await PorVerificarAsync(id, ct), ct)).Vista;

    /// <summary>
    /// Logística ha comprobado el paquete que ha vuelto y está bien: lo pagado con tarjeta se devuelve por REDSYS; el resto queda
    /// para que el cliente lo recoja en un punto. Si REDSYS no lo acepta, la devolución sigue sin verificar y se puede repetir.
    /// </summary>
    public async Task<Reembolso> VerificarAsync(int yo, int id, CancellationToken ct = default)
    {
        await Turno.WaitAsync(ct);
        try
        {
            var d = await PorVerificarAsync(id, ct);
            var pedido = d.IdPaqueteNavigation.IdPedidoNavigation;
            var c = await CuentaAsync(d, ct);
            foreach (var (pago, importe) in c.Tarjetas)
            {
                RespuestaRedsys r;
                try
                {
                    r = await redsys.DevolverAsync(pago.ReferenciaRedsys!, importe, ct);
                }
                catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException)
                {
                    log.LogError(e, "REDSYS no ha respondido al reembolso de la devolución {Devolucion}, pago {Pago}", id, pago.IdPago);
                    throw new ExcepcionNegocio(502, "No se ha podido devolver el dinero a la tarjeta. La devolución sigue sin verificar: inténtalo de nuevo en unos minutos.");
                }
                if (!r.Autorizada) throw new ExcepcionNegocio(502, "El banco no ha aceptado el reembolso en la tarjeta. La devolución sigue sin verificar.");
                // Se guarda al momento: si falla la siguiente tarjeta, al repetir no se devuelve otra vez esta
                pago.TransaccionRedsys.Add(new TransaccionRedsys
                {
                    IdPago = pago.IdPago, Tipo = "devolucion", Importe = importe, Estado = "autorizada", Fecha = DateTime.Now,
                    DsOrder = $"{Marca(id)}{pago.IdPago}", CodigoRespuesta = r.CodigoRespuesta, CodigoAutorizacion = r.CodigoAutorizacion, DatosRespuesta = r.Json,
                });
                if (Devuelto(pago) >= pago.Importe) pago.Estado = "reembolsado";
                await bd.SaveChangesAsync(CancellationToken.None);
            }

            var efectivo = c.Vista.Efectivo;
            foreach (var pago in c.CobradosAlEntregar)
            {
                pago.Estado = "pagado";
                pago.Fecha = DateTime.Now;
            }
            foreach (var (pago, importe) in c.Pendientes)
            {
                if (importe < pago.Importe) pago.Importe -= importe;
                else if (pago.TransaccionRedsys.Count == 0) bd.Pago.Remove(pago);
                else pago.Estado = "reembolsado";   // pasó por REDSYS y no se borra; "fallido" le dejaría volver a pagarlo
            }
            if (efectivo > 0) bd.Pago.Add(new Pago { IdDevolucion = id, Importe = efectivo, Metodo = "efectivo", Estado = "pendiente", Fecha = DateTime.Now });
            // Lo que un vendedor guarda en su propio almacén no ha vuelto allí: su stock lo corrige él
            foreach (var l in Lineas(d).Where(l => l.IdProductoNavigation.OrigenEnvio != "vendedor"))
                bd.MovimientoStock.Add(new MovimientoStock
                {
                    IdProducto = l.IdProducto, Tipo = "entrada", Cantidad = l.Cantidad, Motivo = $"Devolución del paquete {d.IdPaqueteNavigation.NumeroSeguimiento}",
                    IdPedido = l.IdPedido, IdUsuario = yo, Fecha = DateTime.Now,
                });
            d.ReembolsadoPor = yo;
            d.ImporteReembolso = YaEnTarjeta(d, c.Pagos) + efectivo;
            if (efectivo == 0)
            {
                d.Estado = "reembolsada";
                d.FechaReembolso = DateTime.Now;
            }
            if (pedido?.IdClienteNavigation.IdUsuario is { } cliente) await AvisarAsync(cliente, d, efectivo, ct);
            await bd.SaveChangesAsync(CancellationToken.None);
            if (pedido is not null && c.CobradosAlEntregar.Count > 0) await Cobros.CerrarFacturaSiPagadaAsync(bd, pedido.IdPedido, CancellationToken.None);
            return c.Vista with { Tarjeta = d.ImporteReembolso.Value - efectivo };
        }
        finally
        {
            Turno.Release();
        }
    }

    private async Task AvisarAsync(int cliente, Devolucion d, decimal efectivo, CancellationToken ct)
    {
        var numero = d.IdPaqueteNavigation.NumeroSeguimiento;
        var importe = (efectivo > 0 ? efectivo : d.ImporteReembolso!.Value).ToString("0.00", Es);
        var punto = efectivo > 0 ? await PuntoCercanoAsync(bd, d.IdPaqueteNavigation, ct) ?? "un punto de recogida amaSón" : "";
        bd.Alerta.Add(new Alerta
        {
            IdUsuario = cliente, Tipo = "cambio_estado_paquete", IdPaquete = d.IdPaquete, Fecha = DateTime.Now,
            ClaveTexto = efectivo > 0 ? "alerta.devolucion_efectivo" : "alerta.devolucion_reembolsada",
            Parametros = JsonSerializer.Serialize(new { numero, importe, punto }),
            Mensaje = efectivo > 0
                ? $"Tu devolución {numero} está comprobada. Recoge {importe} € en un punto de recogida. El código está en Mis pedidos."
                : $"Tu devolución {numero} está comprobada. Reembolso: {importe} €.",
        });
    }

    /// <summary>Lo que el cliente tiene por recoger de una devolución, con el punto más cercano a donde recibió el paquete.</summary>
    public static async Task<EfectivoPorRecoger?> PorRecogerAsync(AmasonContext bd, Paquete p, Devolucion d, CancellationToken ct)
    {
        var importe = await bd.Pago.Where(x => x.IdDevolucion == d.IdDevolucion && x.Metodo == "efectivo" && x.Estado == "pendiente").SumAsync(x => (decimal?)x.Importe, ct);
        return importe is > 0 ? new EfectivoPorRecoger(importe.Value, await PuntoCercanoAsync(bd, p, ct), p.CodigoRecogida) : null;
    }

    /// <summary>
    /// El punto activo más cercano: por el mapa si se sabe dónde se entregó el paquete, y si no por el código postal.
    /// </summary>
    private static async Task<string?> PuntoCercanoAsync(AmasonContext bd, Paquete p, CancellationToken ct)
    {
        var puntos = await bd.PuntoColaborador.AsNoTracking().Where(x => x.Estado == "aprobada" && x.Activo != false).ToListAsync(ct);
        var entrega = await bd.EventoSeguimiento.AsNoTracking().Where(e => e.IdPaquete == p.IdPaquete && e.Estado == "entregado" && e.Latitud != null && e.Longitud != null)
            .OrderByDescending(e => e.IdEvento).Select(e => new { e.Latitud, e.Longitud }).FirstOrDefaultAsync(ct);
        var cp = int.TryParse(p.CpDestino, out var n) ? n : 0;
        var cerca = puntos.OrderBy(x => entrega is null || x.Latitud is null || x.Longitud is null ? double.MaxValue
                : Geo.DistanciaKm((double)entrega.Latitud!, (double)entrega.Longitud!, (double)x.Latitud, (double)x.Longitud))
            .ThenBy(x => int.TryParse(x.CodigoPostal, out var suyo) ? Math.Abs(suyo - cp) : int.MaxValue).FirstOrDefault();
        return cerca is null ? null : $"{cerca.NombreComercial}, {cerca.Direccion}, {cerca.Ciudad}";
    }

    // ---------------------------------------------------------------------

    private async Task<Devolucion> PorVerificarAsync(int id, CancellationToken ct)
    {
        var d = await bd.Devolucion
                    .Include(x => x.IdPaqueteNavigation.IdPedidoNavigation!.IdClienteNavigation)
                    .Include(x => x.IdPaqueteNavigation.IdPedidoNavigation!.Paquete).ThenInclude(p => p.Devolucion)
                    .Include(x => x.IdPaqueteNavigation.IdPedidoNavigation!.LineaPedido).ThenInclude(l => l.IdProductoNavigation)
                    .AsSplitQuery().FirstOrDefaultAsync(x => x.IdDevolucion == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa devolución.");
        if (d.ReembolsadoPor is not null || d.Estado == "reembolsada") throw new ExcepcionNegocio(409, "Esta devolución ya está verificada.");
        if (d.Estado != "recibida") throw new ExcepcionNegocio(409, "El paquete todavía no ha llegado al almacén.");
        return d;
    }

    private sealed record Cuenta(Reembolso Vista, List<Pago> Pagos, List<(Pago Pago, decimal Importe)> Tarjetas,
        List<(Pago Pago, decimal Importe)> Pendientes, List<Pago> CobradosAlEntregar);

    /// <summary>
    /// El reparto del reembolso. Con todo el pedido devuelto, vuelve todo lo cobrado (también el envío); con una parte, los productos
    /// de ese paquete con su IVA. Primero se quita lo que aún se debía, luego va a las tarjetas y el resto, en efectivo.
    /// Nunca más de lo que el cliente ha pagado.
    /// </summary>
    private async Task<Cuenta> CuentaAsync(Devolucion d, CancellationToken ct)
    {
        if (d.IdPaqueteNavigation.IdPedidoNavigation is not { Tipo: "compra" } pedido) return new Cuenta(new Reembolso(0, 0, 0), [], [], [], []);
        var pagos = await bd.Pago.Include(p => p.TransaccionRedsys)
            .Where(p => p.IdPedido == pedido.IdPedido || (p.IdFactura != null && p.IdFacturaNavigation!.IdAlbaranNavigation.IdPedido == pedido.IdPedido))
            .OrderBy(p => p.IdPago).ToListAsync(ct);
        var otros = pedido.Paquete.Where(p => p.IdPaquete != d.IdPaquete && p.Estado != "cancelado").ToList();
        // Lo que se paga en efectivo se cobra al entregarlo, aunque la oficina aún no lo haya apuntado
        var alEntregar = otros.All(p => p.Estado is "entregado" or "devuelto")
            ? pagos.Where(p => p is { Metodo: "efectivo", Estado: "pendiente" }).ToList() : [];
        var cobrados = pagos.Where(p => p.Estado is "pagado" or "reembolsado").Concat(alEntregar).ToList();
        var ids = pedido.Paquete.SelectMany(p => p.Devolucion).Select(x => x.IdDevolucion).ToList();
        var enEfectivo = await bd.Pago.Where(p => p.IdDevolucion != null && ids.Contains(p.IdDevolucion.Value) && p.Metodo == "efectivo"
            && (p.Estado == "pendiente" || p.Estado == "reembolsado")).SumAsync(p => (decimal?)p.Importe, ct) ?? 0;
        var queda = Math.Max(0, cobrados.Sum(p => p.Estado == "reembolsado" ? 0 : p.Importe - Devuelto(p)) - enEfectivo);

        var todo = otros.All(p => p.Devolucion.Any(x => x.ReembolsadoPor != null));
        var valor = Lineas(d).Sum(l => ServicioCatalogo.ConIva(l.PrecioUnitario, l.IdProductoNavigation.IvaPorcentaje) * l.Cantidad) - YaEnTarjeta(d, pagos);
        var pendientes = new List<(Pago, decimal)>();
        foreach (var p in pagos.Where(p => p.Estado is "pendiente" or "fallido" && !alEntregar.Contains(p)).OrderByDescending(p => p.NumeroPlazo ?? 0).ThenByDescending(p => p.IdPago))
        {
            var quita = todo ? p.Importe : Math.Min(p.Importe, valor);
            if (quita <= 0) continue;
            pendientes.Add((p, quita));
            valor -= quita;
        }
        var resto = todo ? queda : Math.Clamp(valor, 0, queda);
        var tarjetas = new List<(Pago Pago, decimal Importe)>();
        foreach (var p in cobrados.Where(p => p is { Metodo: "tarjeta", Estado: "pagado", ReferenciaRedsys: not null }))
        {
            var importe = Math.Min(resto, p.Importe - Devuelto(p));
            if (importe <= 0) continue;
            tarjetas.Add((p, importe));
            resto -= importe;
        }
        return new Cuenta(new Reembolso(tarjetas.Sum(x => x.Importe), resto, pendientes.Sum(x => x.Item2)), pagos, tarjetas, pendientes, alEntregar);
    }

    private static List<LineaPedido> Lineas(Devolucion d) => d.IdPaqueteNavigation.IdPedidoNavigation is { Tipo: "compra" } pedido
        ? pedido.LineaPedido.Where(l => l.IdPaquete is null || l.IdPaquete == d.IdPaquete).ToList() : [];

    private static decimal Devuelto(Pago p) => p.TransaccionRedsys.Where(t => t is { Tipo: "devolucion", Estado: "autorizada" }).Sum(t => t.Importe);

    /// <summary>Lo que ya volvió a las tarjetas por esta devolución, si un intento anterior se quedó a medias.</summary>
    private static decimal YaEnTarjeta(Devolucion d, List<Pago> pagos) => pagos.SelectMany(p => p.TransaccionRedsys)
        .Where(t => t is { Tipo: "devolucion", Estado: "autorizada" } && t.DsOrder.StartsWith(Marca(d.IdDevolucion), StringComparison.Ordinal)).Sum(t => t.Importe);

    /// <summary>ds_order es único y de 12 caracteres: "D5P31" es la devolución 5 en el pago 31 (a REDSYS se le envía el número del pago).</summary>
    private static string Marca(int idDevolucion) => $"D{idDevolucion}P";
}
