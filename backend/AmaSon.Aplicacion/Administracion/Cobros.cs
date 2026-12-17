using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Administracion;

/// <summary>Reglas pequeñas que comparten la tienda y la oficina: numeración y cierre de facturas.</summary>
public static class Cobros
{
    /// <summary>
    /// Si lo cobrado del pedido (pagos del pedido y de su factura) ya llega al total de la factura, la marca como pagada.
    /// El trigger de pago solo suma los pagos de la factura, y los de la tienda van al pedido.
    /// </summary>
    public static async Task CerrarFacturaSiPagadaAsync(AmasonContext bd, int idPedido, CancellationToken ct)
    {
        var factura = await bd.Factura.FirstOrDefaultAsync(f => f.IdAlbaranNavigation.IdPedido == idPedido && (f.Estado == "pendiente" || f.Estado == "vencida"), ct);
        if (factura is null) return;
        if (await CobradoAsync(bd, idPedido, factura.IdFactura, ct) >= factura.Total)
        {
            factura.Estado = "pagada";
            await bd.SaveChangesAsync(ct);
        }
    }

    public static async Task<decimal> CobradoAsync(AmasonContext bd, int idPedido, int? idFactura, CancellationToken ct) =>
        await bd.Pago.Where(p => p.Estado == "pagado" && (p.IdPedido == idPedido || (idFactura != null && p.IdFactura == idFactura)))
            .SumAsync(p => (decimal?)p.Importe, ct) ?? 0;

    /// <summary>
    /// Siguiente número del año: ALB-2026-0004. shortcut: dos altas a la vez pueden chocar (el índice único lo para con un 409);
    /// con mucho tráfico, usar una secuencia.
    /// </summary>
    public static async Task<string> SiguienteNumeroAsync(IQueryable<string> numeros, string prefijo, CancellationToken ct)
    {
        var inicio = $"{prefijo}-{DateTime.Today.Year}-";
        var ultimo = await numeros.Where(n => n.StartsWith(inicio)).OrderByDescending(n => n).FirstOrDefaultAsync(ct);
        var siguiente = ultimo is not null && int.TryParse(ultimo[inicio.Length..], out var v) ? v + 1 : 1;
        return $"{inicio}{siguiente:D4}";
    }

    /// <summary>El próximo día de cobro de un cliente con cobro acumulado (si el mes es corto, el último día del mes).</summary>
    public static DateOnly ProximoDiaCobro(DateOnly hoy, int dia)
    {
        DateOnly En(DateOnly mes) => new(mes.Year, mes.Month, Math.Min(dia, DateTime.DaysInMonth(mes.Year, mes.Month)));
        var esteMes = En(hoy);
        return esteMes > hoy ? esteMes : En(hoy.AddMonths(1));
    }
}
