using AmaSon.Aplicacion.Comun;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Colaboradores;

public sealed record FacturaEmpresa(
    int Id, string Numero, DateOnly Fecha, decimal Total, decimal Pagado, string FormaPago, DateOnly? Vencimiento, string Estado);

/// <param name="Modalidad">inmediato (cada factura se paga sola) o acumulado (las pendientes se cobran juntas el día de cobro).</param>
/// <param name="ProximoCobro">Con cobro acumulado, la próxima fecha en la que se cobrará todo lo pendiente.</param>
public sealed record FacturasEmpresa(string Modalidad, int? DiaCobro, DateOnly? ProximoCobro, decimal Pendiente, List<FacturaEmpresa> Facturas);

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
        var acumulado = cliente.ModalidadPago == "acumulado" && cliente.DiaCobro is not null;
        return new FacturasEmpresa(cliente.ModalidadPago, cliente.DiaCobro,
            acumulado ? ProximoCobro(DateOnly.FromDateTime(DateTime.Now), cliente.DiaCobro!.Value) : null, pendiente, facturas);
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
