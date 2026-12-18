using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Marketplace;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Administracion;

public sealed record Recuento(string Clave, int N);

/// <summary>Lo importante del día. Cada cifra solo sale si el usuario tiene el permiso de esa parte (null si no).</summary>
public sealed record PanelDia(
    int? PedidosPorRevisar, int? PedidosSinAlbaran, int? AlbaranesPorFacturar, int? CorreosSinLeer, int? FacturasSinPagar, int? FacturasVencidas,
    int? ReclamacionesAbiertas, List<Recuento>? Solicitudes, int? ContactosPendientes, int? ProductosStockBajo, int AlertasSinLeer,
    List<AlertaVista> UltimasAlertas, int? EmpresasPorAprobar = null);

public sealed record ResultadoBusqueda(string Tipo, int? Id, string Titulo, string? Detalle, string? Estado);

public sealed record AlertaVista(int Id, string Tipo, string Mensaje, string? ClaveTexto, string? Parametros, DateTime Fecha, bool Leida,
    string? Departamento, string? Paquete);

/// <summary>Panel del día, buscador general y alertas de la oficina.</summary>
public sealed class ServicioPanel(AmasonContext bd, ServicioPermisos permisos)
{
    public async Task<PanelDia> PanelAsync(int idUsuario, CancellationToken ct = default)
    {
        var mios = (await permisos.DeUsuarioAsync(idUsuario, ct)).Select(p => p.Codigo).ToHashSet();
        async Task<T?> Si<T>(string permiso, Func<Task<T>> valor) where T : struct => mios.Contains(permiso) ? await valor() : null;

        var alertas = Alertas(idUsuario, todas: false);
        return new PanelDia(
            await Si("pedidos", () => bd.Pedido.CountAsync(p => p.Estado == "pendiente", ct)),
            await Si("albaranes", () => bd.Pedido.CountAsync(p => p.Tipo == "compra" && (p.Estado == "en_curso" || p.Estado == "entregado") && !p.Albaran.Any(), ct)),
            await Si("facturas", () => bd.Albaran.CountAsync(a => a.Factura == null && a.IdPedidoNavigation.Estado == "entregado", ct)),
            await Si("correo", () => bd.MensajeDestinatario.CountAsync(d => d.IdUsuario == idUsuario && !d.Leido && d.Carpeta == "entrada" && !d.IdMensajeNavigation.Borrador, ct)),
            await Si("facturas", () => bd.Factura.CountAsync(f => f.Estado == "pendiente" || f.Estado == "vencida", ct)),
            await Si("facturas", () => bd.Factura.CountAsync(f => f.Estado == "vencida", ct)),
            await Si("reclamaciones", () => bd.Reclamacion.CountAsync(r => r.Estado == "abierta" || r.Estado == "en_curso", ct)),
            mios.Contains("solicitudes")
                ? await bd.Solicitud.Where(s => s.Estado != "respondida").GroupBy(s => s.Etiqueta)
                    .Select(g => new Recuento(g.Key, g.Count())).ToListAsync(ct)
                : null,
            await Si("lista_confianza", () => bd.ContactoExterno.CountAsync(c => c.Estado == "pendiente", ct)),
            await Si("productos", () => bd.Producto.CountAsync(p => p.StockMinimo != null && p.Stock < p.StockMinimo && p.Activo != false, ct)),
            await alertas.CountAsync(a => !a.Leida, ct),
            await Vista(alertas.Where(a => !a.Leida).OrderByDescending(a => a.Fecha).Take(5)).ToListAsync(ct),
            await Si("empresas", async () => await bd.Vendedor.CountAsync(v => v.Estado == "pendiente", ct) + await ServicioVendedores.CuentasPorAprobar(bd).CountAsync(ct)));
    }

    /// <summary>
    /// Busca clientes, productos, pedidos y paquetes, solo en lo que el usuario puede ver. Sin el permiso de paquetes,
    /// del paquete solo se dice si está entregado (contabilidad no necesita saber dónde está).
    /// </summary>
    public async Task<List<ResultadoBusqueda>> BuscarAsync(int idUsuario, string? texto, CancellationToken ct = default)
    {
        var q = Validaciones.Limpio(texto);
        if (q is null || q.Length < 2) throw new ExcepcionNegocio(400, "Escribe al menos 2 letras o cifras.");
        var mios = (await permisos.DeUsuarioAsync(idUsuario, ct)).Select(p => p.Codigo).ToHashSet();
        var esNumero = int.TryParse(q, out var numero);
        var resultados = new List<ResultadoBusqueda>();

        if (mios.Contains("clientes"))
            resultados.AddRange(await bd.Cliente.AsNoTracking()
                .Where(c => c.Nombre.Contains(q) || c.NifCif == q.ToUpper() || c.Email.Contains(q) || c.Telefono == q)
                .OrderBy(c => c.Nombre).Take(8)
                .Select(c => new ResultadoBusqueda("cliente", c.IdCliente, c.Nombre, c.NifCif + " · " + c.Email, c.Activo == false ? "baja" : null))
                .ToListAsync(ct));
        if (mios.Contains("productos"))
            resultados.AddRange(await bd.Producto.AsNoTracking()
                .Where(p => p.IdEmpresaNavigation.Tipo == "propia" && (p.Nombre.Contains(q) || p.Sku.Contains(q)))
                .OrderBy(p => p.Nombre).Take(8)
                .Select(p => new ResultadoBusqueda("producto", p.IdProducto, p.Nombre, p.Sku, p.Activo == false ? "baja" : null))
                .ToListAsync(ct));
        if (mios.Contains("pedidos"))
            resultados.AddRange(await bd.Pedido.AsNoTracking()
                .Where(p => (esNumero && p.IdPedido == numero) || p.IdClienteNavigation.Nombre.Contains(q))
                .OrderByDescending(p => p.Fecha).Take(8)
                .Select(p => new ResultadoBusqueda("pedido", p.IdPedido, "Pedido " + p.IdPedido, p.IdClienteNavigation.Nombre, p.Estado))
                .ToListAsync(ct));
        if (mios.Contains("paquetes") || mios.Contains("pedidos"))
        {
            var completo = mios.Contains("paquetes");
            var paquetes = await bd.Paquete.AsNoTracking().Where(p => p.NumeroSeguimiento.Contains(q.ToUpper()))
                .OrderByDescending(p => p.IdPaquete).Take(8)
                .Select(p => new { p.NumeroSeguimiento, p.IdPedido, p.Estado, p.NombreDestinatario }).ToListAsync(ct);
            resultados.AddRange(paquetes.Select(p => new ResultadoBusqueda("paquete", p.IdPedido, p.NumeroSeguimiento,
                completo ? p.NombreDestinatario : null, completo ? p.Estado : p.Estado == "entregado" ? "entregado" : "sin_entregar")));
        }
        return resultados;
    }

    public async Task<PaginaDe<AlertaVista>> AlertasAsync(int idUsuario, bool todas, bool soloSinLeer, int pagina, CancellationToken ct = default)
    {
        if (todas && !await permisos.TieneAsync(idUsuario, "alertas", NivelPermiso.Leer, ct))
            throw new ExcepcionNegocio(403, "No tienes permiso para ver las alertas de todos los departamentos.");
        var q = Alertas(idUsuario, todas);
        if (soloSinLeer) q = q.Where(a => !a.Leida);
        var total = await q.CountAsync(ct);
        var paginas = Math.Max(1, (int)Math.Ceiling(total / (double)ServicioPedidosAdmin.PorPagina));
        pagina = Math.Clamp(pagina, 1, paginas);
        var elementos = await Vista(q.OrderByDescending(a => a.Fecha).ThenByDescending(a => a.IdAlerta)
            .Skip((pagina - 1) * ServicioPedidosAdmin.PorPagina).Take(ServicioPedidosAdmin.PorPagina)).ToListAsync(ct);
        return new PaginaDe<AlertaVista>(elementos, total, pagina, paginas);
    }

    /// <summary>Marca como leída una alerta que el usuario puede ver (suya, de su departamento o, con el permiso de alertas, cualquiera).</summary>
    public async Task MarcarLeidaAsync(int idUsuario, int id, bool leida, CancellationToken ct = default)
    {
        var todas = await permisos.TieneAsync(idUsuario, "alertas", NivelPermiso.Editar, ct);
        var a = await Alertas(idUsuario, todas).FirstOrDefaultAsync(x => x.IdAlerta == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa alerta.");
        a.Leida = leida;
        await bd.SaveChangesAsync(ct);
    }

    private IQueryable<Dominio.Entidades.Alerta> Alertas(int idUsuario, bool todas)
    {
        if (todas) return bd.Alerta;
        var departamento = bd.Empleado.Where(e => e.IdUsuario == idUsuario).Select(e => (int?)e.IdDepartamento);
        return bd.Alerta.Where(a => a.IdUsuario == idUsuario || (a.IdDepartamento != null && departamento.Contains(a.IdDepartamento)));
    }

    private static IQueryable<AlertaVista> Vista(IQueryable<Dominio.Entidades.Alerta> q) =>
        q.Select(a => new AlertaVista(a.IdAlerta, a.Tipo, a.Mensaje, a.ClaveTexto, a.Parametros, a.Fecha, a.Leida,
            a.IdDepartamentoNavigation == null ? null : a.IdDepartamentoNavigation.Nombre,
            a.IdPaqueteNavigation == null ? null : a.IdPaqueteNavigation.NumeroSeguimiento));
}
