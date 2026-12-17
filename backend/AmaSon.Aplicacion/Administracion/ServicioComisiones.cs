using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Administracion;

public sealed record ComisionAdmin(int Id, DateOnly Fecha, int IdPunto, string Punto, string Paquete, decimal Importe, bool Pagada);

/// <summary>Lo que lleva cada punto: cuánto se le debe (y de cuántas comisiones) y cuánto se le ha pagado ya.</summary>
public sealed record ComisionesDePunto(int IdPunto, string Punto, decimal? Porcentaje, int Pendientes, decimal ImportePendiente, decimal ImportePagado);

public sealed record ComisionesAdmin(List<ComisionesDePunto> Puntos, decimal TotalPendiente, PaginaDe<ComisionAdmin> Lista);

public sealed record FiltroComisiones(int? Punto, string? Estado, int Pagina = 1);

public sealed record ComisionesPagadas(int Comisiones, decimal Importe);

/// <summary>
/// Comisiones de los puntos de recogida. Nacen solas (ServicioPunto) en cada entrega y cada devolución que pasa por un
/// punto que no es propio: el porcentaje del punto sobre la tarifa del paquete. Contabilidad las revisa y las paga.
/// </summary>
public sealed class ServicioComisiones(AmasonContext bd)
{
    public async Task<ComisionesAdmin> ListarAsync(FiltroComisiones f, CancellationToken ct = default)
    {
        var puntos = await bd.PuntoColaborador.AsNoTracking()
            .Where(p => p.Comision.Any())
            .Select(p => new ComisionesDePunto(p.IdUsuario, p.NombreComercial, p.PorcentajeComision,
                p.Comision.Count(c => !c.Pagada),
                p.Comision.Where(c => !c.Pagada).Sum(c => (decimal?)c.Importe) ?? 0,
                p.Comision.Where(c => c.Pagada).Sum(c => (decimal?)c.Importe) ?? 0))
            .ToListAsync(ct);
        puntos = puntos.OrderByDescending(p => p.ImportePendiente).ThenBy(p => p.Punto).ToList();

        var q = bd.Comision.AsNoTracking().Include(c => c.IdPuntoNavigation).Include(c => c.IdPaqueteNavigation).AsQueryable();
        if (f.Punto is { } punto) q = q.Where(c => c.IdPunto == punto);
        q = Validaciones.Limpio(f.Estado) switch
        {
            "pendiente" => q.Where(c => !c.Pagada),
            "pagada" => q.Where(c => c.Pagada),
            _ => q,
        };
        var lista = await ServicioPedidosAdmin.PaginarAsync(q.OrderByDescending(c => c.Fecha).ThenByDescending(c => c.IdComision), f.Pagina, Vista, ct);
        return new ComisionesAdmin(puntos, puntos.Sum(p => p.ImportePendiente), lista);
    }

    public async Task MarcarPagadaAsync(int id, CancellationToken ct = default)
    {
        var c = await bd.Comision.FirstOrDefaultAsync(x => x.IdComision == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa comisión.");
        if (c.Pagada) throw new ExcepcionNegocio(409, "Esa comisión ya está pagada.");
        c.Pagada = true;
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Paga de una vez todo lo que se le debe a un punto (la liquidación del mes, por ejemplo).</summary>
    public async Task<ComisionesPagadas> PagarPuntoAsync(int idPunto, CancellationToken ct = default)
    {
        if (!await bd.PuntoColaborador.AnyAsync(p => p.IdUsuario == idPunto, ct))
            throw new ExcepcionNegocio(404, "No existe ese punto de recogida.");
        var pendientes = await bd.Comision.Where(c => c.IdPunto == idPunto && !c.Pagada).ToListAsync(ct);
        if (pendientes.Count == 0) throw new ExcepcionNegocio(409, "Ese punto no tiene comisiones pendientes.");
        foreach (var c in pendientes) c.Pagada = true;
        await bd.SaveChangesAsync(ct);
        return new ComisionesPagadas(pendientes.Count, pendientes.Sum(c => c.Importe));
    }

    private static ComisionAdmin Vista(Comision c) =>
        new(c.IdComision, c.Fecha, c.IdPunto, c.IdPuntoNavigation.NombreComercial, c.IdPaqueteNavigation.NumeroSeguimiento, c.Importe, c.Pagada);
}
