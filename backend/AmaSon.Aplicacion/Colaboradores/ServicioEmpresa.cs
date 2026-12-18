using AmaSon.Aplicacion.Comun;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Colaboradores;

public sealed record FacturaEmpresa(
    int Id, string Numero, DateOnly Fecha, decimal Total, decimal Pagado, string FormaPago, DateOnly? Vencimiento, string Estado);

/// <param name="Modalidad">inmediato (cada factura se paga sola) o acumulado (las pendientes se cobran juntas el día de cobro).</param>
/// <param name="Pendiente">Lo que queda por pagar de las facturas y de los envíos cargados a su cuenta, que no llevan factura.</param>
/// <param name="ProximoCobro">Con cobro acumulado, la próxima fecha en la que se cobrará todo lo pendiente.</param>
public sealed record FacturasEmpresa(string Modalidad, int? DiaCobro, DateOnly? ProximoCobro, decimal Pendiente, List<FacturaEmpresa> Facturas,
    Domiciliacion? Domiciliacion);

/// <summary>La cuenta donde se cobra a la empresa. El IBAN sale siempre tapado.</summary>
public sealed record Domiciliacion(string Iban, DateOnly Desde);

/// <param name="Autorizo">La empresa autoriza a amaSón a cobrarle en esa cuenta (es el mandato SEPA).</param>
public sealed record PeticionDomiciliacion(string? Iban, bool Autorizo);

/// <summary>Un cambio para el programa de una empresa: un pedido nuevo de sus productos o un paso del envío de un paquete.</summary>
/// <param name="Tipo">pedido (alguien ha comprado) o envio (el paquete ha cambiado de estado).</param>
public sealed record Novedad(string Tipo, DateTime Fecha, string Estado, string? NumeroSeguimiento, int? IdPedido = null,
    int? IdProducto = null, string? Producto = null, int? Cantidad = null, string? Ciudad = null);

/// <param name="Hasta">La fecha del último cambio: se pasa como «desde» en la siguiente consulta para no repetir ninguno.</param>
public sealed record Novedades(DateTime Hasta, List<Novedad> Cambios)
{
    /// <summary>Máximo de cambios por consulta; si llegan tantos, se vuelve a preguntar desde «Hasta».</summary>
    public const int Maximo = 500;

    /// <summary>Sin fecha, lo del último día; nunca más de 30 días atrás.</summary>
    public static DateTime Desde(DateTime? desde)
    {
        var limite = DateTime.Now.AddDays(-30);
        var d = desde ?? DateTime.Now.AddDays(-1);
        return d < limite ? limite : d;
    }

    /// <param name="fuentes">Cada lista viene ordenada por fecha y cortada en <see cref="Maximo"/>. Si una llegó al máximo,
    /// todo se corta en su última fecha: lo que quede después sale en la siguiente consulta.</param>
    // shortcut: dos cambios con la misma fecha justo en el corte pueden perderse; con más de 500 cambios por consulta, paginar por id
    public static Novedades De(DateTime desde, params List<Novedad>[] fuentes)
    {
        var tope = fuentes.Where(f => f.Count >= Maximo).Select(f => f[^1].Fecha).DefaultIfEmpty(DateTime.MaxValue).Min();
        var lista = fuentes.SelectMany(f => f).Where(c => c.Fecha <= tope).OrderBy(c => c.Fecha).ToList();
        return new Novedades(lista.Count > 0 ? lista[^1].Fecha : desde, lista);
    }
}

/// <summary>Las facturas de una empresa colaboradora. Solo las suyas: se buscan por el cliente de su usuario.</summary>
public sealed class ServicioEmpresa(AmasonContext bd)
{
    public async Task<FacturasEmpresa> FacturasAsync(int yo, CancellationToken ct = default)
    {
        var cliente = await bd.Cliente.AsNoTracking().FirstOrDefaultAsync(c => c.IdUsuario == yo && c.Tipo == "empresa", ct)
                      ?? throw new ExcepcionNegocio(403, "Esta pantalla es solo para las empresas colaboradoras.");
        var facturas = await bd.Factura.AsNoTracking().Where(f => f.IdCliente == cliente.IdCliente)
            .OrderByDescending(f => f.FechaEmision).ThenByDescending(f => f.IdFactura)
            .Select(f => new FacturaEmpresa(f.IdFactura, f.Numero, f.FechaEmision, f.Total,
                f.Pago.Where(p => p.Estado == "pagado").Sum(p => (decimal?)p.Importe) ?? 0, f.FormaPago, f.FechaVencimiento, f.Estado))
            .ToListAsync(ct);
        var pendiente = facturas.Where(f => f.Estado is "pendiente" or "vencida").Sum(f => Math.Max(0, f.Total - f.Pagado));
        pendiente += await bd.Pago.Where(p => p.Estado == "pendiente" && p.Metodo == "transferencia" && p.IdPedidoNavigation!.Tipo == "envio"
            && p.IdPedidoNavigation.IdCliente == cliente.IdCliente && p.IdPedidoNavigation.Estado != "cancelado").SumAsync(p => (decimal?)p.Importe, ct) ?? 0;
        var acumulado = cliente.ModalidadPago == "acumulado" && cliente.DiaCobro is not null;
        return new FacturasEmpresa(cliente.ModalidadPago, cliente.DiaCobro,
            acumulado ? ProximoCobro(DateOnly.FromDateTime(DateTime.Now), cliente.DiaCobro!.Value) : null, pendiente, facturas,
            cliente is { Iban: { } iban, FechaMandato: { } desde } ? new Domiciliacion(Iban.Oculto(iban), desde) : null);
    }

    /// <summary>Guarda la cuenta y la fecha de la autorización; sin petición, la quita.</summary>
    public async Task DomiciliarAsync(int yo, PeticionDomiciliacion? p, CancellationToken ct = default)
    {
        var cliente = await bd.Cliente.FirstOrDefaultAsync(c => c.IdUsuario == yo && c.Tipo == "empresa", ct)
                      ?? throw new ExcepcionNegocio(403, "Esto es solo para las empresas colaboradoras.");
        if (p is not null && !Iban.EsValido(p.Iban)) throw new ExcepcionNegocio(400, "Revisa el IBAN: alguna cifra no cuadra.");
        if (p is { Autorizo: false }) throw new ExcepcionNegocio(400, "Para cobrarte en esa cuenta tienes que autorizarlo.");
        cliente.Iban = Iban.Limpio(p?.Iban);
        cliente.FechaMandato = p is null ? null : DateOnly.FromDateTime(DateTime.Today);
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Lo que ha pasado con los paquetes de la empresa desde una fecha (logística → empresa): cada paso del seguimiento, también
    /// de los envíos que contrata ella misma (/api/tienda/envios), que son paquetes de amaSón.
    /// Para que su programa lo consulte cada poco, sin que amaSón tenga que llamarle.
    /// </summary>
    public async Task<Novedades> NovedadesAsync(int yo, DateTime? desde, CancellationToken ct = default)
    {
        var cliente = await bd.Cliente.AsNoTracking().FirstOrDefaultAsync(c => c.IdUsuario == yo && c.Tipo == "empresa", ct)
                      ?? throw new ExcepcionNegocio(403, "Esto es solo para las empresas colaboradoras.");
        var d = Novedades.Desde(desde);
        var cambios = await bd.EventoSeguimiento.AsNoTracking()
            .Where(e => e.Fecha > d && (e.IdPaqueteNavigation.IdEmpresaNavigation.IdCliente == cliente.IdCliente
                || (e.IdPaqueteNavigation.IdPedidoNavigation!.Tipo == "envio" && e.IdPaqueteNavigation.IdPedidoNavigation.IdCliente == cliente.IdCliente)))
            .OrderBy(e => e.Fecha).Take(Novedades.Maximo)
            .Select(e => new Novedad("envio", e.Fecha, e.Estado, e.IdPaqueteNavigation.NumeroSeguimiento, e.IdPaqueteNavigation.IdPedido,
                null, null, null, e.Ciudad))
            .ToListAsync(ct);
        return Novedades.De(d, cambios);
    }

    /// <summary>El próximo día de cobro desde hoy (incluido). Si el mes no tiene ese día, el último del mes.</summary>
    public static DateOnly ProximoCobro(DateOnly hoy, int dia)
    {
        DateOnly En(int anio, int mes) => new(anio, mes, Math.Min(dia, DateTime.DaysInMonth(anio, mes)));
        var este = En(hoy.Year, hoy.Month);
        if (este >= hoy) return este;
        var siguiente = hoy.AddMonths(1);
        return En(siguiente.Year, siguiente.Month);
    }
}
