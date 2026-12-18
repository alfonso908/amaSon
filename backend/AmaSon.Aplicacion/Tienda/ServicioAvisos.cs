using System.Text.Json;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Tienda;

/// <summary>
/// Los avisos de un cliente o una empresa en su cuenta. Son las mismas alertas que las de la oficina, pero solo las suyas:
/// las de sus envíos (las crea la base de datos al cambiar el estado de un paquete) y las de sus productos y su solicitud para vender.
/// </summary>
public sealed class ServicioAvisos(AmasonContext bd)
{
    public const int PorPagina = 20;

    public async Task<PaginaDe<AlertaVista>> ListarAsync(int idUsuario, bool soloSinLeer, int pagina, CancellationToken ct = default)
    {
        var q = Mias(idUsuario);
        if (soloSinLeer) q = q.Where(a => !a.Leida);
        var total = await q.CountAsync(ct);
        var paginas = Math.Max(1, (int)Math.Ceiling(total / (double)PorPagina));
        pagina = Math.Clamp(pagina, 1, paginas);
        var elementos = await q.OrderByDescending(a => a.Fecha).ThenByDescending(a => a.IdAlerta)
            .Skip((pagina - 1) * PorPagina).Take(PorPagina)
            .Select(a => new AlertaVista(a.IdAlerta, a.Tipo, a.Mensaje, a.ClaveTexto, a.Parametros, a.Fecha, a.Leida, null,
                a.IdPaqueteNavigation == null ? null : a.IdPaqueteNavigation.NumeroSeguimiento))
            .ToListAsync(ct);
        return new PaginaDe<AlertaVista>(elementos, total, pagina, paginas);
    }

    public Task<int> SinLeerAsync(int idUsuario, CancellationToken ct = default) =>
        Mias(idUsuario).CountAsync(a => !a.Leida, ct);

    public async Task MarcarLeidaAsync(int idUsuario, int id, bool leida, CancellationToken ct = default)
    {
        var a = await Mias(idUsuario).FirstOrDefaultAsync(x => x.IdAlerta == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese aviso.");
        a.Leida = leida;
        await bd.SaveChangesAsync(ct);
    }

    public async Task MarcarTodasLeidasAsync(int idUsuario, CancellationToken ct = default)
    {
        foreach (var a in await Mias(idUsuario).Where(a => !a.Leida).ToListAsync(ct)) a.Leida = true;
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Solo los avisos a esa persona; los de un departamento son de la oficina.</summary>
    private IQueryable<Alerta> Mias(int idUsuario) => bd.Alerta.Where(a => a.IdUsuario == idUsuario);
}

/// <summary>Avisos a las empresas sobre sus productos y su solicitud para vender. No guardan: lo hace quien llama.</summary>
public static class AvisosEmpresa
{
    /// <summary>Por debajo de esto (o igual) se avisa de que queda poco. Las empresas no tienen stock mínimo propio.</summary>
    public const int StockBajo = 3;

    /// <summary>El stock de los productos de empresas que hay en un pedido, para compararlo después de que cambie.</summary>
    public static Task<Dictionary<int, int?>> StockDePedidoAsync(AmasonContext bd, int idPedido, CancellationToken ct) =>
        bd.LineaPedido.Where(l => l.IdPedido == idPedido && l.IdProductoNavigation.IdEmpresaNavigation.IdCliente != null)
            .Select(l => new { l.IdProducto, l.IdProductoNavigation.Stock })
            .Distinct().ToDictionaryAsync(x => x.IdProducto, x => x.Stock, ct);

    /// <summary>Avisa a la empresa de cada producto que acaba de quedarse sin stock o de bajar a <see cref="StockBajo"/> o menos.</summary>
    public static async Task StockAsync(AmasonContext bd, Dictionary<int, int?> antes, CancellationToken ct)
    {
        if (antes.Count == 0) return;
        var ids = antes.Keys.ToList();
        var ahora = await bd.Producto.AsNoTracking().Where(p => ids.Contains(p.IdProducto))
            .Select(p => new { p.IdProducto, p.Nombre, p.Stock, IdUsuario = p.IdEmpresaNavigation.IdClienteNavigation!.IdUsuario })
            .ToListAsync(ct);
        foreach (var p in ahora)
        {
            if (p.IdUsuario is null || p.Stock is not { } stock || antes[p.IdProducto] is not { } previo || stock >= previo) continue;
            if (stock <= 0 && previo > 0)
                Anadir(bd, p.IdUsuario.Value, "stock_bajo", "alerta.empresa.agotado", new { producto = p.Nombre },
                    $"{p.Nombre} se ha agotado: ya no se puede comprar en la tienda hasta que repongas stock.");
            else if (stock <= StockBajo && previo > StockBajo)
                Anadir(bd, p.IdUsuario.Value, "stock_bajo", "alerta.empresa.stock_bajo", new { producto = p.Nombre, stock },
                    $"Quedan {stock} de {p.Nombre}.");
        }
    }

    /// <summary>
    /// Aviso de venta nueva a cada empresa con productos en el pedido: qué y cuántos. Se llama cuando el pedido ya está pagado
    /// o no se paga con tarjeta en el momento, igual que el aviso a logística. El ENUM de alerta no tiene un tipo para esto y
    /// no se toca el esquema: va como cambio_datos (lo mismo que hace el registro con sus avisos).
    /// </summary>
    public static async Task VentaAsync(AmasonContext bd, int idPedido, CancellationToken ct)
    {
        var lineas = await bd.LineaPedido.AsNoTracking()
            .Where(l => l.IdPedido == idPedido && l.IdPedidoNavigation.Tipo == "compra"
                        && l.IdProductoNavigation.IdEmpresaNavigation.IdClienteNavigation!.IdUsuario != null)
            .OrderBy(l => l.IdProducto)
            .Select(l => new { l.Cantidad, l.IdProductoNavigation.Nombre, IdUsuario = l.IdProductoNavigation.IdEmpresaNavigation.IdClienteNavigation!.IdUsuario!.Value })
            .ToListAsync(ct);
        foreach (var empresa in lineas.GroupBy(l => l.IdUsuario))
        {
            var productos = string.Join(", ", empresa.Select(l => $"{l.Cantidad} × {l.Nombre}"));
            Anadir(bd, empresa.Key, "cambio_datos", "alerta.empresa.venta", new { pedido = idPedido, productos },
                $"Nueva venta (pedido {idPedido}): {productos}");
        }
    }

    /// <summary>Aviso a la cuenta de empresa de que su solicitud para vender se ha aprobado o rechazado.</summary>
    public static async Task SolicitudAsync(AmasonContext bd, int idCliente, bool aprobada, string? motivo, CancellationToken ct)
    {
        if (await bd.Cliente.Where(c => c.IdCliente == idCliente).Select(c => c.IdUsuario).FirstOrDefaultAsync(ct) is not { } idUsuario) return;
        if (aprobada)
            Anadir(bd, idUsuario, "respuesta_solicitud", "alerta.empresa.vender_aprobada", new { },
                "Tu solicitud para vender en amaSón está aprobada: ya puedes publicar productos.");
        else
            Anadir(bd, idUsuario, "respuesta_solicitud", "alerta.empresa.vender_rechazada", new { motivo },
                $"Tu solicitud para vender en amaSón no se ha aprobado. Motivo: {motivo}");
    }

    private static void Anadir(AmasonContext bd, int idUsuario, string tipo, string clave, object parametros, string mensaje) =>
        bd.Alerta.Add(new Alerta
        {
            IdUsuario = idUsuario, Tipo = tipo, ClaveTexto = clave, Parametros = JsonSerializer.Serialize(parametros),
            Mensaje = mensaje.Length > 255 ? mensaje[..255] : mensaje, Fecha = DateTime.Now,
        });
}
