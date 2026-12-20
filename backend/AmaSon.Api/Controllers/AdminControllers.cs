using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Oficina;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Infraestructura.Historicos;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

public sealed record PeticionObservaciones(string? Observaciones);
public sealed record PeticionLeida(bool Leida = true);
public sealed record Creado(int Id);

/// <summary>Panel del día, buscador y alertas. Cada parte se filtra con los permisos del usuario en el servicio.</summary>
[ApiController]
[Route("api/admin")]
public sealed class AdminController(ServicioPanel panel) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet("panel")]
    [Permiso("panel")]
    public Task<PanelDia> Panel(CancellationToken ct) => panel.PanelAsync(Yo, ct);

    [HttpGet("buscar")]
    [Permiso("panel")]
    public Task<List<ResultadoBusqueda>> Buscar([FromQuery] string? q, CancellationToken ct) => panel.BuscarAsync(Yo, q, ct);

    /// <summary>Las alertas del usuario y de su departamento; con todas=true, las de todos (permiso de alertas).</summary>
    [HttpGet("alertas")]
    [Permiso("panel")]
    public Task<PaginaDe<AlertaVista>> Alertas([FromQuery] bool todas, [FromQuery] bool sinLeer, [FromQuery] int pagina, CancellationToken ct) =>
        panel.AlertasAsync(Yo, todas, sinLeer, pagina, ct);

    [HttpPut("alertas/{id:int}/leida")]
    [Permiso("panel")]
    [Accion("marcar_alerta", "alerta")]
    public async Task<IActionResult> Leida(int id, PeticionLeida p, CancellationToken ct)
    {
        await panel.MarcarLeidaAsync(Yo, id, p.Leida, ct);
        return NoContent();
    }
}

/// <summary>Pedidos, albaranes, facturas, pagos y comisiones de los puntos.</summary>
[ApiController]
[Route("api/admin")]
public sealed class AdminVentasController(ServicioPedidosAdmin pedidos, ServicioFacturas facturas, ServicioComisiones comisiones, AmaSon.Aplicacion.Reclamaciones.ServicioReclamaciones reclamaciones, ServicioArchivado archivado) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet("pedidos")]
    [Permiso("pedidos")]
    public Task<PaginaDe<PedidoAdmin>> Pedidos([FromQuery] FiltroPedidosAdmin f, CancellationToken ct) => pedidos.ListaAsync(f, ct);

    [HttpGet("pedidos/{id:int}")]
    [Permiso("pedidos")]
    public Task<PedidoAdminDetalle> Pedido(int id, CancellationToken ct) => pedidos.DetalleAsync(id, ct);

    [HttpPost("pedidos")]
    [Permiso("pedidos", NivelPermiso.Editar)]
    [Accion("crear_pedido_telefono", "pedido")]
    public async Task<Creado> CrearPedido(PeticionPedidoTelefono p, CancellationToken ct)
    {
        var id = await pedidos.CrearPorTelefonoAsync(Yo, p, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)id;
        return new Creado(id);
    }

    [HttpPost("pedidos/{id:int}/confirmar")]
    [Permiso("pedidos", NivelPermiso.Editar)]
    [Accion("confirmar_pedido", "pedido")]
    public async Task<IActionResult> Confirmar(int id, CancellationToken ct)
    {
        await pedidos.ConfirmarAsync(Yo, id, ct);
        return NoContent();
    }

    [HttpPost("pedidos/{id:int}/cancelar")]
    [Permiso("pedidos", NivelPermiso.Editar)]
    [Accion("cancelar_pedido", "pedido")]
    public async Task<IActionResult> Cancelar(int id, CancellationToken ct)
    {
        await pedidos.CancelarAsync(Yo, id, ct);
        return NoContent();
    }

    [HttpPost("pedidos/{id:int}/enlace-pago")]
    [Permiso("pagos", NivelPermiso.Editar)]
    [Accion("enviar_enlace_pago", "pedido")]
    public async Task<IActionResult> EnlacePago(int id, CancellationToken ct)
    {
        await pedidos.EnviarEnlacePagoAsync(id, ct);
        return NoContent();
    }

    [HttpPost("pedidos/{id:int}/albaran")]
    [Permiso("albaranes", NivelPermiso.Editar)]
    [Accion("crear_albaran", "albaran")]
    public async Task<Creado> CrearAlbaran(int id, PeticionObservaciones p, CancellationToken ct)
    {
        var idAlbaran = await pedidos.CrearAlbaranAsync(id, p.Observaciones, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)idAlbaran;
        return new Creado(idAlbaran);
    }

    [HttpGet("albaranes")]
    [Permiso("albaranes")]
    public Task<PaginaDe<AlbaranAdmin>> Albaranes([FromQuery] string? q, [FromQuery] string? pendientes, [FromQuery] int pagina, CancellationToken ct) =>
        pedidos.AlbaranesAsync(q, pendientes, pagina, ct);

    [HttpGet("albaranes/{id:int}")]
    [Permiso("albaranes")]
    public Task<AlbaranDetalle> Albaran(int id, CancellationToken ct) => pedidos.AlbaranAsync(id, ct);

    [HttpPost("albaranes/{id:int}/factura")]
    [Permiso("facturas", NivelPermiso.Editar)]
    [Accion("crear_factura", "factura")]
    public async Task<Creado> CrearFactura(int id, CancellationToken ct)
    {
        var idFactura = await facturas.CrearAsync(id, ct);
        await archivado.FacturaAsync(Yo, idFactura, ct: CancellationToken.None);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)idFactura;
        return new Creado(idFactura);
    }

    [HttpGet("facturas")]
    [Permiso("facturas")]
    public Task<PaginaDe<FacturaAdmin>> Facturas([FromQuery] string? estado, [FromQuery] string? q, [FromQuery] int pagina, CancellationToken ct) =>
        facturas.ListaAsync(estado, q, pagina, ct);

    [HttpGet("facturas/{id:int}")]
    [Permiso("facturas")]
    public async Task<FacturaDetalle> Factura(int id, CancellationToken ct)
    {
        var f = await facturas.DetalleAsync(id, ct);
        return f with { Archivo = await archivado.FacturaGuardadaAsync(f.Resumen.Numero, ct) };
    }

    /// <summary>Buscar el cliente de una factura manual (nombre, NIF/CIF, correo o teléfono; 10 como mucho).</summary>
    [HttpGet("facturas/clientes")]
    [Permiso("facturas", NivelPermiso.Editar)]
    public Task<List<AmaSon.Aplicacion.Reclamaciones.ClienteEncontrado>> ClientesFactura([FromQuery] string? buscar, CancellationToken ct) =>
        reclamaciones.BuscarClientesAsync(buscar, ct);

    /// <summary>Qué poner en una línea de la factura manual (productos, envíos y conceptos ya usados; 10 como mucho).</summary>
    [HttpGet("facturas/conceptos")]
    [Permiso("facturas", NivelPermiso.Editar)]
    public Task<List<ConceptoFactura>> ConceptosFactura([FromQuery] string? buscar, CancellationToken ct) => facturas.BuscarConceptosAsync(buscar, ct);

    /// <summary>Factura escrita a mano: crea por detrás un pedido entregado y su albarán.</summary>
    [HttpPost("facturas/manual")]
    [Permiso("facturas", NivelPermiso.Editar)]
    [Accion("crear_factura_manual", "factura")]
    public async Task<Creado> CrearFacturaManual(PeticionFacturaManual p, [FromServices] ServicioPermisos permisos, CancellationToken ct)
    {
        var idFactura = await facturas.CrearManualAsync(Yo, p, ct);
        // Elegir la carpeta pide poder editar archivos; guardarla en la de siempre, no
        var elegido = p.Archivo is not null && await permisos.TieneAsync(Yo, "documentos", NivelPermiso.Editar, ct) ? p.Archivo : null;
        await archivado.FacturaAsync(Yo, idFactura, elegido, CancellationToken.None);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)idFactura;
        return new Creado(idFactura);
    }

    [HttpGet("facturas/{id:int}/pdf")]
    [Permiso("facturas")]
    [Accion("descargar_factura", "factura")]
    public async Task<IActionResult> FacturaPdf(int id, CancellationToken ct)
    {
        var (pdf, nombre) = await facturas.PdfAsync(id, ct);
        Response.Headers[ClavesContexto.CabeceraGuardado] = await archivado.AlDescargarAsync(Yo, "factura", pdf, nombre, CancellationToken.None) ? "si" : "no";
        return File(pdf, "application/pdf", nombre);
    }

    /// <summary>Guarda el PDF de la factura solo en Archivos: en el departamento y la carpeta elegidos o, sin elegir, en la de las facturas.</summary>
    [HttpPost("facturas/{id:int}/archivar")]
    [Permiso("facturas")]
    [Permiso("documentos", NivelPermiso.Editar)]
    [Accion("archivar_factura", "documento")]
    public async Task<IActionResult> Archivar(int id, PeticionArchivar p, [FromServices] ServicioDocumentos documentos, CancellationToken ct)
    {
        var (pdf, nombre) = await facturas.PdfAsync(id, ct);
        if (p is { Departamento: null, Carpeta: null })
        {
            if (!await archivado.AlDescargarAsync(Yo, "factura", pdf, nombre, CancellationToken.None))
                throw new ExcepcionNegocio(502, "No se ha podido guardar en Archivos: el servidor de ficheros no responde. Inténtalo de nuevo en unos minutos.");
            return NoContent();
        }
        var idDocumento = await documentos.GuardarGeneradoAsync(User.IdUsuario()!.Value, Path.GetFileNameWithoutExtension(nombre), "factura",
            p.Departamento, p.Carpeta, pdf, nombre, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)idDocumento;
        return Ok(new Creado(idDocumento));
    }

    /// <summary>Anular no se deshace: hace falta el control total de facturas.</summary>
    [HttpPost("facturas/{id:int}/anular")]
    [Permiso("facturas", NivelPermiso.Total)]
    [Accion("anular_factura", "factura")]
    public async Task<IActionResult> Anular(int id, CancellationToken ct)
    {
        await facturas.AnularAsync(id, ct);
        await archivado.FacturaAsync(Yo, id, ct: CancellationToken.None);   // el PDF con el «ANULADA» es una versión nueva
        return NoContent();
    }

    [HttpPost("facturas/{id:int}/pagos")]
    [Permiso("pagos", NivelPermiso.Editar)]
    [Accion("registrar_pago", "pago")]
    public async Task<Creado> RegistrarPago(int id, PeticionPagoFactura p, CancellationToken ct) =>
        new(await facturas.RegistrarPagoAsync(id, p, ct));

    [HttpGet("pagos")]
    [Permiso("pagos")]
    public Task<PaginaDe<PagoAdmin>> Pagos([FromQuery] FiltroPagos f, CancellationToken ct) => facturas.PagosAsync(f, ct);

    [HttpPost("pagos/{id:int}/cobrado")]
    [Permiso("pagos", NivelPermiso.Editar)]
    [Accion("marcar_cobrado", "pago")]
    public async Task<IActionResult> Cobrado(int id, CancellationToken ct)
    {
        await facturas.MarcarCobradoAsync(id, ct);
        return NoContent();
    }

    /// <summary>Qué recibos saldrían en el fichero para el banco, sin cobrar nada todavía.</summary>
    [HttpGet("recibos")]
    [Permiso("pagos", NivelPermiso.Editar)]
    public Task<RecibosPrevios> Recibos([FromQuery] DateOnly fecha, [FromServices] ServicioRecibos recibos, CancellationToken ct) => recibos.PreverAsync(fecha, ct);

    [HttpPost("recibos")]
    [Permiso("pagos", NivelPermiso.Editar)]
    [Accion("preparar_recibos", "pago")]
    public async Task<FicheroRecibos> PrepararRecibos(PeticionRecibos p, [FromServices] ServicioRecibos recibos, [FromServices] HistoricoRemesas historico, CancellationToken ct)
    {
        var f = await recibos.GenerarAsync(p.Fecha, ct);
        await historico.GuardarAsync(f.Xml, CancellationToken.None);
        await archivado.GuardarAsync(Yo, "recibos", Path.GetFileNameWithoutExtension(f.Nombre), System.Text.Encoding.UTF8.GetBytes(f.Xml), f.Nombre, CancellationToken.None);
        return f;
    }

    /// <summary>Los ficheros ya preparados para el banco, buscando dentro de ellos.</summary>
    [HttpGet("recibos/historico")]
    [Permiso("pagos", NivelPermiso.Editar)]
    public async Task<RemesasGuardadas> Remesas([FromQuery] string? texto, [FromServices] HistoricoRemesas historico, CancellationToken ct) =>
        new(historico.Configurado, await historico.BuscarAsync(texto, ct));

    [HttpGet("recibos/historico/{id}")]
    [Permiso("pagos", NivelPermiso.Editar)]
    [Accion("descargar_recibos", "pago")]
    public async Task<FicheroRecibos> Remesa(string id, [FromServices] HistoricoRemesas historico, CancellationToken ct) =>
        new(id + ".xml", await historico.LeerAsync(id, ct) ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese fichero de recibos."));

    [HttpPost("pagos/{id:int}/devuelto")]
    [Permiso("pagos", NivelPermiso.Editar)]
    [Accion("devolver_recibo", "pago")]
    public async Task<IActionResult> Devuelto(int id, [FromServices] ServicioRecibos recibos, CancellationToken ct)
    {
        await recibos.DevolverAsync(id, ct);
        return NoContent();
    }

    // Comisiones de los puntos de recogida: las paga contabilidad, con el mismo permiso que los pagos
    [HttpGet("comisiones")]
    [Permiso("pagos")]
    public Task<ComisionesAdmin> Comisiones([FromQuery] FiltroComisiones f, CancellationToken ct) => comisiones.ListarAsync(f, ct);

    [HttpPost("comisiones/{id:int}/pagada")]
    [Permiso("pagos", NivelPermiso.Editar)]
    [Accion("pagar_comision", "comision")]
    public async Task<IActionResult> ComisionPagada(int id, CancellationToken ct)
    {
        await comisiones.MarcarPagadaAsync(id, ct);
        return NoContent();
    }

    [HttpPost("comisiones/puntos/{id:int}/pagar")]
    [Permiso("pagos", NivelPermiso.Editar)]
    [Accion("pagar_comisiones_punto", "punto_colaborador")]
    public Task<ComisionesPagadas> PagarPunto(int id, CancellationToken ct) => comisiones.PagarPuntoAsync(id, ct);
}

/// <summary>Fichas: clientes, empresas, productos (con categorías y stock), proveedores y compras.</summary>
[ApiController]
[Route("api/admin")]
public sealed class AdminFichasController(ServicioFichas fichas, ServicioProductosAdmin productos) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    // Clientes
    [HttpGet("clientes")]
    [Permiso("clientes")]
    public Task<PaginaDe<ClienteFicha>> Clientes([FromQuery] string? q, [FromQuery] string? estado, [FromQuery] int pagina, CancellationToken ct) =>
        fichas.ClientesAsync(q, estado, pagina, ct);

    [HttpGet("clientes/{id:int}")]
    [Permiso("clientes")]
    public Task<ClienteFicha> Cliente(int id, CancellationToken ct) => fichas.ClienteAsync(id, ct);

    [HttpPost("clientes")]
    [Permiso("clientes", NivelPermiso.Editar)]
    [Accion("crear_cliente", "cliente")]
    public async Task<Creado> CrearCliente(DatosCliente d, CancellationToken ct) => new(await fichas.CrearClienteAsync(d, ct));

    [HttpPut("clientes/{id:int}")]
    [Permiso("clientes", NivelPermiso.Editar)]
    [Accion("modificar_cliente", "cliente")]
    public async Task<IActionResult> ModificarCliente(int id, DatosCliente d, CancellationToken ct)
    {
        await fichas.ModificarClienteAsync(id, d, ct);
        return NoContent();
    }

    [HttpPut("clientes/{id:int}/activo")]
    [Permiso("clientes", NivelPermiso.Editar)]
    [Accion("baja_cliente", "cliente")]
    public async Task<IActionResult> ActivarCliente(int id, PeticionActivo p, CancellationToken ct)
    {
        await fichas.ActivarClienteAsync(id, p.Activo, ct);
        return NoContent();
    }

    [HttpPut("clientes/{id:int}/formas-pago")]
    [Permiso("clientes", NivelPermiso.Editar)]
    [Accion("autorizar_formas_pago", "cliente_forma_pago")]
    public async Task<IActionResult> FormasPago(int id, PeticionFormasPago p, CancellationToken ct)
    {
        await fichas.FormasPagoAsync(Yo, id, p.Formas ?? [], ct);
        return NoContent();
    }

    // Empresas
    [HttpGet("empresas")]
    [Permiso("empresas")]
    public Task<List<EmpresaFicha>> Empresas(CancellationToken ct) => fichas.EmpresasAsync(ct);

    [HttpPost("empresas")]
    [Permiso("empresas", NivelPermiso.Editar)]
    [Accion("crear_empresa", "empresa")]
    public async Task<Creado> CrearEmpresa(DatosEmpresa d, CancellationToken ct) => new(await fichas.CrearEmpresaAsync(d, ct));

    [HttpPut("empresas/{id:int}")]
    [Permiso("empresas", NivelPermiso.Editar)]
    [Accion("modificar_empresa", "empresa")]
    public async Task<IActionResult> ModificarEmpresa(int id, DatosEmpresa d, CancellationToken ct)
    {
        await fichas.ModificarEmpresaAsync(id, d, ct);
        return NoContent();
    }

    [HttpPut("empresas/{id:int}/activo")]
    [Permiso("empresas", NivelPermiso.Editar)]
    [Accion("baja_empresa", "empresa")]
    public async Task<IActionResult> ActivarEmpresa(int id, PeticionActivo p, CancellationToken ct)
    {
        await fichas.ActivarEmpresaAsync(id, p.Activo, ct);
        return NoContent();
    }

    // Categorías (con el permiso de productos)
    [HttpGet("categorias")]
    [Permiso("productos")]
    public Task<List<CategoriaFicha>> Categorias(CancellationToken ct) => fichas.CategoriasAsync(ct);

    [HttpPost("categorias")]
    [Permiso("productos", NivelPermiso.Editar)]
    [Accion("crear_categoria", "categoria")]
    public async Task<Creado> CrearCategoria(DatosCategoria d, CancellationToken ct) => new(await fichas.GuardarCategoriaAsync(null, d, ct));

    [HttpPut("categorias/{id:int}")]
    [Permiso("productos", NivelPermiso.Editar)]
    [Accion("modificar_categoria", "categoria")]
    public async Task<IActionResult> ModificarCategoria(int id, DatosCategoria d, CancellationToken ct)
    {
        await fichas.GuardarCategoriaAsync(id, d, ct);
        return NoContent();
    }

    [HttpDelete("categorias/{id:int}")]
    [Permiso("productos", NivelPermiso.Editar)]
    [Accion("borrar_categoria", "categoria")]
    public async Task<IActionResult> BorrarCategoria(int id, CancellationToken ct)
    {
        await fichas.BorrarCategoriaAsync(id, ct);
        return NoContent();
    }

    // Productos
    [HttpGet("productos")]
    [Permiso("productos")]
    public Task<PaginaDe<ProductoAdmin>> Productos([FromQuery] string? q, [FromQuery] int? categoria, [FromQuery] string? estado, [FromQuery] int pagina,
        [FromQuery] int? proveedor, CancellationToken ct) =>
        productos.ListaAsync(q, categoria, estado, pagina, ct, proveedor);

    [HttpGet("productos/{id:int}")]
    [Permiso("productos")]
    public Task<ProductoDetalle> Producto(int id, CancellationToken ct) => productos.DetalleAsync(id, ct);

    [HttpPost("productos")]
    [Permiso("productos", NivelPermiso.Editar)]
    [Accion("crear_producto", "producto")]
    public async Task<Creado> CrearProducto(DatosProducto d, CancellationToken ct) => new(await productos.CrearAsync(d, ct));

    [HttpPut("productos/{id:int}")]
    [Permiso("productos", NivelPermiso.Editar)]
    [Accion("modificar_producto", "producto")]
    public async Task<IActionResult> ModificarProducto(int id, DatosProducto d, CancellationToken ct)
    {
        await productos.ModificarAsync(id, d, ct);
        return NoContent();
    }

    [HttpPut("productos/{id:int}/activo")]
    [Permiso("productos", NivelPermiso.Editar)]
    [Accion("baja_producto", "producto")]
    public async Task<IActionResult> ActivarProducto(int id, PeticionActivo p, CancellationToken ct)
    {
        await productos.ActivarAsync(id, p.Activo, ct);
        return NoContent();
    }

    [HttpPost("productos/{id:int}/stock")]
    [Permiso("productos", NivelPermiso.Editar)]
    [Accion("mover_stock", "movimiento_stock")]
    public async Task<IActionResult> Stock(int id, PeticionStock p, CancellationToken ct)
    {
        await productos.MoverStockAsync(Yo, id, p, ct);
        return NoContent();
    }

    // Proveedores
    [HttpGet("proveedores")]
    [Permiso("proveedores")]
    public Task<List<ProveedorFicha>> Proveedores(CancellationToken ct) => fichas.ProveedoresAsync(ct);

    [HttpPost("proveedores")]
    [Permiso("proveedores", NivelPermiso.Editar)]
    [Accion("crear_proveedor", "proveedor")]
    public async Task<Creado> CrearProveedor(DatosProveedor d, CancellationToken ct) => new(await fichas.GuardarProveedorAsync(null, d, ct));

    [HttpPut("proveedores/{id:int}")]
    [Permiso("proveedores", NivelPermiso.Editar)]
    [Accion("modificar_proveedor", "proveedor")]
    public async Task<IActionResult> ModificarProveedor(int id, DatosProveedor d, CancellationToken ct)
    {
        await fichas.GuardarProveedorAsync(id, d, ct);
        return NoContent();
    }

    [HttpPut("proveedores/{id:int}/activo")]
    [Permiso("proveedores", NivelPermiso.Editar)]
    [Accion("baja_proveedor", "proveedor")]
    public async Task<IActionResult> ActivarProveedor(int id, PeticionActivo p, CancellationToken ct)
    {
        await fichas.ActivarProveedorAsync(id, p.Activo, ct);
        return NoContent();
    }

    // Compras a proveedores (con el permiso de proveedores)
    [HttpGet("compras")]
    [Permiso("proveedores")]
    public Task<PaginaDe<CompraAdmin>> Compras([FromQuery] string? estado, [FromQuery] int pagina, CancellationToken ct) =>
        productos.ComprasAsync(estado, pagina, ct);

    [HttpGet("compras/{id:int}")]
    [Permiso("proveedores")]
    public Task<CompraDetalle> Compra(int id, CancellationToken ct) => productos.CompraAsync(id, ct);

    [HttpPost("compras")]
    [Permiso("proveedores", NivelPermiso.Editar)]
    [Accion("crear_compra", "compra")]
    public async Task<Creado> CrearCompra(PeticionCompra p, CancellationToken ct) => new(await productos.CrearCompraAsync(Yo, p, ct));

    [HttpPut("compras/{id:int}/estado")]
    [Permiso("proveedores", NivelPermiso.Editar)]
    [Accion("estado_compra", "compra")]
    public async Task<IActionResult> EstadoCompra(int id, PeticionEstadoCompra p, CancellationToken ct)
    {
        await productos.CambiarEstadoCompraAsync(id, p.Estado, ct);
        return NoContent();
    }
}

/// <param name="Disponible">Si este servidor tiene configurado el histórico.</param>
public sealed record RemesasGuardadas(bool Disponible, List<Remesa> Remesas);
