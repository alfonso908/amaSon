using System.Net;
using System.Net.Http.Json;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Aplicacion.Marketplace;
using AmaSon.Aplicacion.Registro;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

/// <summary>Alta de vendedores y su panel, con la base de datos en memoria.</summary>
public sealed class MarketplaceTests : IDisposable
{
    private const int Vendedora = 50, OtraVendedora = 51, Oficina = ApiEnMemoria.UsuarioEmpleado;
    private static readonly byte[] Png = FotosProductoTests.Foto((x, y) => x is > 0.3 and < 0.7 && y is > 0.2 and < 0.8);
    private readonly ApiEnMemoria api = new ApiEnMemoria().Sembrar();
    private readonly AmasonContext bd;

    public MarketplaceTests()
    {
        bd = api.Bd();
        foreach (var (id, cif) in new[] { (Vendedora, "B28000016"), (OtraVendedora, "A46000006") })
        {
            bd.Usuario.Add(new Usuario { IdUsuario = id, Nombre = "Empresa " + id, PasswordHash = "x", IdRol = 7, Activo = true });
            bd.Cliente.Add(new Cliente
            {
                IdCliente = id, IdUsuario = id, Tipo = "empresa", Nombre = "Empresa " + id, NifCif = cif, Email = $"e{id}@example.com",
                Direccion = "Calle Mayor 1", Ciudad = "Madrid", CodigoPostal = "28013", ModalidadPago = "inmediato", Activo = true,
            });
        }
        bd.Empleado.Add(new Empleado { IdUsuario = Oficina, IdDepartamento = 2 });
        bd.SaveChanges();
    }

    public void Dispose() => api.Dispose();

    private T Servicio<T>() where T : notnull => api.Services.CreateScope().ServiceProvider.GetRequiredService<T>();
    private ServicioVendedores Vendedores => Servicio<ServicioVendedores>();
    private ServicioProductosVendedor Productos => Servicio<ServicioProductosVendedor>();

    private static PeticionVenta Peticion(string? cp = "28013") => new("Ropa de trabajo", "Calle del Almacén 5", "Madrid", cp);
    private static DatosProductoVendedor Chaleco(int stock = 10, int? visto = null, string origen = "vendedor", decimal? precio = 20) =>
        new(null, "Chaleco", "Reflectante", null, precio, 21, stock, visto, 0.5m, origen, 30, 20, 2);

    private async Task AprobarAsync(int vendedora = Vendedora)
    {
        await Vendedores.SolicitarAsync(vendedora, Peticion());
        await Vendedores.AprobarAsync(vendedora, Oficina);
    }

    private static async Task<int> Estado(Func<Task> hacer) => (await Assert.ThrowsAsync<ExcepcionNegocio>(hacer)).Estado;

    [Fact]
    public async Task Quien_puede_aprobar_recibe_el_aviso_y_una_empresa_que_no_vende_tambien_se_aprueba()
    {
        const int Ventas = 60, SoloLee = 61, DeBaja = 62;
        var permiso = new Permiso { Codigo = "empresas", Modulo = "ventas", Descripcion = "Empresas" };
        foreach (var (id, nivel, activo) in new[] { (Ventas, "editar", true), (SoloLee, "leer", true), (DeBaja, "total", false) })
        {
            bd.Usuario.Add(new Usuario { IdUsuario = id, Nombre = "Trabajador " + id, PasswordHash = "x", IdRol = 7, Activo = activo });
            bd.UsuarioPermiso.Add(new UsuarioPermiso { IdUsuario = id, IdPermisoNavigation = permiso, Nivel = nivel });
        }
        bd.SaveChanges();
        Assert.Equal(2, (await Servicio<ServicioPanel>().PanelAsync(Ventas)).EmpresasPorAprobar);   // las dos cuentas, sin pedir nada todavía

        await Vendedores.SolicitarAsync(Vendedora, Peticion());
        var aviso = await bd.Alerta.AsNoTracking().SingleAsync(a => a.ClaveTexto == "alerta.empresa_vender");
        Assert.Equal((Ventas, "Empresa 50 pide vender en la tienda y espera tu aprobación."), (aviso.IdUsuario, aviso.Mensaje));

        var pendientes = await Vendedores.ListarAsync("pendiente");
        Assert.Null(pendientes.Single(v => v.Id == OtraVendedora).Descripcion);
        Assert.Equal("Ropa de trabajo", pendientes.Single(v => v.Id == Vendedora).Descripcion);
        await Vendedores.AprobarAsync(OtraVendedora, Oficina);
        Assert.Equal(1, await bd.Empresa.CountAsync(e => e.IdCliente == OtraVendedora));
        Assert.Equal(403, await Estado(() => Productos.ListarAsync(OtraVendedora)));   // ve sus paquetes, pero no vende
        Assert.DoesNotContain(await Vendedores.ListarAsync("pendiente"), v => v.Id == OtraVendedora);
        Assert.Equal(1, (await Servicio<ServicioPanel>().PanelAsync(Ventas)).EmpresasPorAprobar);
    }

    [Fact]
    public async Task Solo_vende_la_empresa_que_lo_pide_y_se_aprueba()
    {
        Assert.Equal(403, await Estado(() => Vendedores.SolicitarAsync(ApiEnMemoria.UsuarioCliente, Peticion())));   // un particular no
        Assert.Equal("Calle Mayor 1", (await Vendedores.MiaAsync(Vendedora)).Direccion);   // propone la de su cuenta
        Assert.Equal(400, await Estado(() => Vendedores.SolicitarAsync(Vendedora, Peticion("99999"))));

        await Vendedores.SolicitarAsync(Vendedora, Peticion());
        Assert.Equal(409, await Estado(() => Vendedores.SolicitarAsync(Vendedora, Peticion())));
        Assert.Equal(403, await Estado(() => Productos.ListarAsync(Vendedora)));   // pendiente: todavía no

        Assert.Equal(400, await Estado(() => Vendedores.RechazarAsync(Vendedora, new(" "), Oficina)));
        await Vendedores.RechazarAsync(Vendedora, new("Falta detallar los productos"), Oficina);
        Assert.Equal("Falta detallar los productos", (await Vendedores.MiaAsync(Vendedora)).MotivoRechazo);
        Assert.Equal(403, await Estado(() => Productos.ListarAsync(Vendedora)));

        await AprobarAsync();   // la corrige y la vuelve a enviar
        Assert.Empty(await Productos.ListarAsync(Vendedora));
        Assert.Equal(1, await bd.Empresa.CountAsync(e => e.IdCliente == Vendedora && e.Tipo == "colaboradora"));
        Assert.Equal(409, await Estado(() => Vendedores.RechazarAsync(Vendedora, new("x"), Oficina)));
    }

    [Fact]
    public async Task La_empresa_recibe_en_su_cuenta_el_aviso_de_su_solicitud_y_solo_ve_los_suyos()
    {
        var avisos = Servicio<ServicioAvisos>();
        await Vendedores.SolicitarAsync(Vendedora, Peticion());
        await Vendedores.RechazarAsync(Vendedora, new("Falta detallar los productos"), Oficina);
        await AprobarAsync();

        var mios = await avisos.ListarAsync(Vendedora, soloSinLeer: false, pagina: 1);
        Assert.Equal(["alerta.empresa.vender_aprobada", "alerta.empresa.vender_rechazada"], mios.Elementos.Select(a => a.ClaveTexto).ToArray());
        Assert.Contains("Falta detallar los productos", mios.Elementos[1].Parametros);
        Assert.Equal(2, await avisos.SinLeerAsync(Vendedora));
        Assert.Equal(0, await avisos.SinLeerAsync(OtraVendedora));

        // Otra empresa no puede tocar los avisos de esta
        Assert.Equal(404, await Estado(() => avisos.MarcarLeidaAsync(OtraVendedora, mios.Elementos[0].Id, true)));
        await avisos.MarcarLeidaAsync(Vendedora, mios.Elementos[0].Id, true);
        Assert.Single((await Servicio<ServicioAvisos>().ListarAsync(Vendedora, soloSinLeer: true, pagina: 1)).Elementos);
        await Servicio<ServicioAvisos>().MarcarTodasLeidasAsync(Vendedora);
        Assert.Equal(0, await Servicio<ServicioAvisos>().SinLeerAsync(Vendedora));
    }

    [Fact]
    public async Task Avisa_a_la_empresa_cuando_quedan_pocos_y_cuando_se_agota_una_sola_vez()
    {
        await AprobarAsync();
        var id = await Productos.CrearAsync(Vendedora, Chaleco(stock: 5));

        async Task Vender(int quedan)
        {
            using var ambito = api.Services.CreateScope();
            var b = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
            var producto = await b.Producto.SingleAsync(p => p.IdProducto == id);
            var antes = new Dictionary<int, int?> { [id] = producto.Stock };
            producto.Stock = quedan;
            await b.SaveChangesAsync();
            await AvisosEmpresa.StockAsync(b, antes, default);
            await b.SaveChangesAsync();
        }

        await Vender(4);   // aún quedan bastantes
        await Vender(2);   // baja de 3: aviso
        await Vender(1);   // sigue bajo: no repite
        await Vender(0);   // agotado: aviso
        var claves = (await Servicio<ServicioAvisos>().ListarAsync(Vendedora, soloSinLeer: false, pagina: 1)).Elementos
            .Where(a => a.Tipo == "stock_bajo").Select(a => a.ClaveTexto).ToArray();
        Assert.Equal(["alerta.empresa.agotado", "alerta.empresa.stock_bajo"], claves);
        Assert.Equal(0, (await Servicio<ServicioAvisos>().ListarAsync(OtraVendedora, soloSinLeer: false, pagina: 1)).Total);
    }

    [Fact]
    public async Task Cada_empresa_recibe_el_aviso_de_venta_solo_con_sus_productos()
    {
        await AprobarAsync();
        await AprobarAsync(OtraVendedora);
        var chaleco = await Productos.CrearAsync(Vendedora, Chaleco());
        var casco = await Productos.CrearAsync(Vendedora, Chaleco() with { Nombre = "Casco" });
        var guantes = await Productos.CrearAsync(OtraVendedora, Chaleco() with { Nombre = "Guantes" });
        bd.Pedido.Add(new Pedido { IdPedido = 90, IdCliente = ApiEnMemoria.UsuarioCliente, Tipo = "compra", Canal = "web", Estado = "pendiente", FormaPago = "tarjeta", Fecha = DateTime.Now });
        bd.LineaPedido.AddRange(
            new LineaPedido { IdPedido = 90, IdProducto = chaleco, Cantidad = 10, PrecioUnitario = 20 },
            new LineaPedido { IdPedido = 90, IdProducto = casco, Cantidad = 1, PrecioUnitario = 20 },
            new LineaPedido { IdPedido = 90, IdProducto = 1, Cantidad = 2, PrecioUnitario = 1 },   // de amaSón: no avisa a nadie
            new LineaPedido { IdPedido = 90, IdProducto = guantes, Cantidad = 3, PrecioUnitario = 20 });
        await bd.SaveChangesAsync();

        await AvisosEmpresa.VentaAsync(bd, 90, default);
        await bd.SaveChangesAsync();

        var mia = (await Servicio<ServicioAvisos>().ListarAsync(Vendedora, soloSinLeer: false, pagina: 1)).Elementos
            .Single(a => a.ClaveTexto == "alerta.empresa.venta");
        Assert.Equal("Nueva venta (pedido 90): 10 × Chaleco, 1 × Casco", mia.Mensaje);
        var otra = (await Servicio<ServicioAvisos>().ListarAsync(OtraVendedora, soloSinLeer: false, pagina: 1)).Elementos
            .Single(a => a.ClaveTexto == "alerta.empresa.venta");
        Assert.Equal("Nueva venta (pedido 90): 3 × Guantes", otra.Mensaje);
    }

    [Fact]
    public async Task Publica_edita_y_retira_solo_lo_suyo()
    {
        await AprobarAsync();
        await AprobarAsync(OtraVendedora);
        Assert.Equal(400, await Estado(() => Productos.CrearAsync(Vendedora, Chaleco(precio: 0))));
        Assert.Equal(400, await Estado(() => Productos.CrearAsync(Vendedora, Chaleco(origen: "otro"))));
        var id = await Productos.CrearAsync(Vendedora, Chaleco());
        Assert.Equal(404, await Estado(() => Productos.ModificarAsync(OtraVendedora, id, Chaleco())));
        Assert.Equal(404, await Estado(() => Productos.ActivarAsync(OtraVendedora, id, false)));
        Assert.Equal(404, await Estado(() => Productos.ActivarAsync(Vendedora, 1, false)));   // uno de amaSón

        var catalogo = Servicio<ServicioCatalogo>();
        var deLaVendedora = (await catalogo.FichaAsync(id, null)).Producto;
        Assert.Equal("Empresa 50", deLaVendedora.Proveedor);
        Assert.Equal((1, "amaSón"), ((await catalogo.FichaAsync(1, null)).Producto.IdProveedor, (await catalogo.FichaAsync(1, null)).Producto.Proveedor));

        // Filtrando por un proveedor solo salen sus productos
        await Productos.CrearAsync(OtraVendedora, Chaleco());
        var suyos = await api.CreateClient().GetFromJsonAsync<PaginaProductos>($"/api/tienda/productos?proveedor={deLaVendedora.IdProveedor}");
        Assert.Equal(("Empresa 50", id), (suyos!.Proveedor, Assert.Single(suyos.Productos).Id));
        Assert.DoesNotContain((await catalogo.BuscarAsync(new(Proveedor: 1))).Productos, p => p.IdProveedor != 1);
        Assert.Null((await catalogo.BuscarAsync(new(Proveedor: 999))).Proveedor);

        await Productos.ActivarAsync(Vendedora, id, false);
        Assert.Equal(404, await Estado(() => catalogo.FichaAsync(id, null)));
        await Productos.ActivarAsync(Vendedora, id, true);

        // Si la oficina da de baja a la empresa, deja de vender
        (await bd.Empresa.SingleAsync(e => e.IdCliente == Vendedora)).Activa = false;
        await bd.SaveChangesAsync();
        Assert.Equal(404, await Estado(() => catalogo.FichaAsync(id, null)));
        Assert.Equal(403, await Estado(() => Productos.ListarAsync(Vendedora)));
        Assert.False((await Vendedores.MiaAsync(Vendedora)).Activa);
    }

    [Fact]
    public async Task Las_fotos_se_comprueban_y_se_ven_en_la_tienda()
    {
        await AprobarAsync();
        var id = await Productos.CrearAsync(Vendedora, Chaleco());
        Assert.Equal(400, await Estado(() => Productos.SubirFotoAsync(Vendedora, id, "foto.png", 4, new MemoryStream("hola"u8.ToArray()))));
        Assert.Equal(400, await Estado(() => Productos.SubirFotoAsync(Vendedora, id, "foto.svg", 4, new MemoryStream("<svg"u8.ToArray()))));
        var una = await Productos.SubirFotoAsync(Vendedora, id, "foto.png", Png.Length, new MemoryStream(Png));
        var dos = await Productos.SubirFotoAsync(Vendedora, id, "otra.png", Png.Length, new MemoryStream(Png));
        Assert.Equal([una, dos], (await Productos.ListarAsync(Vendedora)).Single().Fotos);

        var web = api.CreateClient();
        var r = await web.GetAsync(una.Url);
        Assert.Equal((HttpStatusCode.OK, "image/png"), (r.StatusCode, r.Content.Headers.ContentType!.MediaType));
        // Se guarda sin el fondo: la esquina, transparente; el producto, igual
        using (var guardada = SkiaSharp.SKBitmap.Decode(await r.Content.ReadAsByteArrayAsync()))
            Assert.Equal((0, 255), (guardada.GetPixel(0, 0).Alpha, guardada.GetPixel(100, 100).Alpha));
        var conEscena = FotosProductoTests.Foto((x, y) => (int)(x * 20 + y * 7) % 3 == 0);
        Assert.Equal(400, await Estado(() => Productos.SubirFotoAsync(Vendedora, id, "escena.png", conEscena.Length, new MemoryStream(conEscena))));
        Assert.Equal(HttpStatusCode.NotFound, (await web.GetAsync("/api/tienda/fotos/..%2F..%2Fclaves.png")).StatusCode);

        await Productos.BorrarFotoAsync(Vendedora, id, una.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await web.GetAsync(una.Url)).StatusCode);
        Assert.Equal(dos.Url, (await Servicio<ServicioCatalogo>().FichaAsync(id, null)).Producto.ImagenUrl);
        await Productos.BorrarFotoAsync(Vendedora, id, dos.Id);
    }

    [Fact]
    public async Task Cada_lado_tiene_su_foto_y_la_de_delante_es_la_principal()
    {
        await AprobarAsync();
        Assert.Equal(400, await Estado(() => Productos.CrearAsync(Vendedora, Chaleco() with { LargoCm = null })));
        var id = await Productos.CrearAsync(Vendedora, Chaleco());
        var web = api.CreateClient();

        // Una foto más va detrás de las cuatro vistas; la de delante pasa a ser la principal
        var otra = await Productos.SubirFotoAsync(Vendedora, id, "otra.png", Png.Length, new MemoryStream(Png));
        var delante = await Productos.SubirFotoAsync(Vendedora, id, "d.png", Png.Length, new MemoryStream(Png), vista: "delante");
        var arriba = await Productos.SubirFotoAsync(Vendedora, id, "a.png", Png.Length, new MemoryStream(Png), vista: "arriba");
        Assert.Equal(400, await Estado(() => Productos.SubirFotoAsync(Vendedora, id, "x.png", Png.Length, new MemoryStream(Png), vista: "lado")));
        // Otra de arriba sustituye a la que había
        var arriba2 = await Productos.SubirFotoAsync(Vendedora, id, "a2.png", Png.Length, new MemoryStream(Png), vista: "arriba");
        var mio = (await Productos.ListarAsync(Vendedora)).Single();
        Assert.Equal([("delante", delante.Url), ("arriba", arriba2.Url), (null, otra.Url)], mio.Fotos.Select(f => (f.Vista, f.Url)));
        Assert.Equal((30m, 20m, 2m), (mio.AltoCm!.Value, mio.AnchoCm!.Value, mio.LargoCm!.Value));
        Assert.Equal(HttpStatusCode.NotFound, (await web.GetAsync(arriba.Url)).StatusCode);
        Assert.Equal(delante.Url, (await Servicio<ServicioCatalogo>().FichaAsync(id, null)).Producto.ImagenUrl);
    }

    [Fact]
    public async Task La_api_pide_sesion_y_el_permiso_de_empresas()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/vendedor/productos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.ClienteDe(Vendedora).GetAsync("/api/vendedor/productos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.ClienteDe(Vendedora).PostAsync($"/api/admin/vendedores/{Vendedora}/aprobar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await api.ClienteDe(Vendedora).PostAsJsonAsync("/api/vendedor/solicitud", Peticion())).StatusCode);
    }
}

/// <summary>De la venta a la entrega, con los triggers de verdad.</summary>
public class MarketplaceBdTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    private const int ModaSur = 14, Lucia = 11, Laura = 2, Carlos = 3, Pedro = 7;

    internal static DatosProductoVendedor Datos(string nombre, int stock, string origen, int? visto = null) =>
        new(null, nombre, null, null, 20, 21, stock, visto, 0.5m, origen, 30, 20, 2);

    [FactBd]
    public async Task Al_registrarse_como_proveedor_la_solicitud_para_vender_queda_enviada()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var registro = s.GetRequiredService<ServicioRegistro>();
        var vendedores = s.GetRequiredService<ServicioVendedores>();
        var productos = s.GetRequiredService<ServicioProductosVendedor>();
        var p = new PeticionRegistroCliente("proveedor", "Textil Sur SL", null, "B12345674", $"textil.{Guid.NewGuid():N}@example.com", "Provisional1",
            null, "Calle Feria 3", "Sevilla", "41003", null, true);

        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => registro.RegistrarClienteAsync(p))).Estado);   // falta qué vende
        var yo = await registro.RegistrarClienteAsync(p with { Descripcion = "Camisetas" });
        bd.ChangeTracker.Clear();
        var suya = await vendedores.MiaAsync(yo);
        Assert.Equal(("pendiente", "Camisetas", "Calle Feria 3"), (suya.Estado, suya.Descripcion, suya.Direccion));
        Assert.True(await bd.Alerta.AnyAsync(a => a.IdUsuario == Laura && a.Mensaje == "Textil Sur SL pide vender en la tienda y espera tu aprobación."));
        await registro.RegistrarClienteAsync(p with { Tipo = "empresa", Nombre = "Papel Sur SL", NifCif = "A46000006", Email = $"papel.{Guid.NewGuid():N}@example.com" });
        Assert.True(await bd.Alerta.AnyAsync(a => a.IdUsuario == Laura && a.Mensaje == "Papel Sur SL se ha registrado como empresa y espera tu aprobación."));
        await registro.SolicitarPuntoAsync(new("Librería Feria", "B12345674", $"punto.{Guid.NewGuid():N}@example.com", "Provisional1", "600111222", "Calle Feria 5", "Sevilla", "41003", "L-V 10:00-14:00", true));
        Assert.True(await bd.Alerta.AnyAsync(a => a.IdUsuario == Laura && a.Mensaje == "Librería Feria pide ser punto de recogida y espera tu aprobación."));
        Assert.Equal(403, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => productos.ListarAsync(yo))).Estado);   // hasta que se apruebe
        await vendedores.AprobarAsync(await bd.Cliente.Where(c => c.IdUsuario == yo).Select(c => c.IdCliente).SingleAsync(), Laura);
        Assert.Empty(await productos.ListarAsync(yo));
    }

    [FactBd]
    public async Task El_envio_sale_del_almacen_que_dice_el_producto()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var vendedores = s.GetRequiredService<ServicioVendedores>();
        var productos = s.GetRequiredService<ServicioProductosVendedor>();

        // Sin aprobar, ni la base de datos deja poner precio
        var empresa = await bd.Empresa.SingleAsync(e => e.IdClienteNavigation!.IdUsuario == ModaSur);
        bd.Producto.Add(new Producto { IdEmpresa = empresa.IdEmpresa, Sku = "X", Nombre = "X", Precio = 5, Stock = 1, PesoKg = 1, Activo = true });
        await Assert.ThrowsAsync<DbUpdateException>(() => bd.SaveChangesAsync());
        bd.ChangeTracker.Clear();

        await vendedores.SolicitarAsync(ModaSur, new("Ropa", "Calle del Almacén 5", "Madrid", "28045"));
        var solicitud = Assert.Single(await vendedores.ListarAsync("pendiente"));
        await vendedores.AprobarAsync(solicitud.Id, Laura);
        var enCasa = await productos.CrearAsync(ModaSur, Datos("Chaleco", 10, "vendedor"));
        var enAmason = await productos.CrearAsync(ModaSur, Datos("Guantes", 8, "amason"));
        bd.ChangeTracker.Clear();

        // Un producto de amaSón, uno suyo guardado en amaSón y otro en su almacén: dos paquetes
        var carrito = s.GetRequiredService<ServicioCarrito>();
        foreach (var l in await bd.LineaCarrito.Where(l => l.IdCarritoNavigation.IdClienteNavigation.IdUsuario == Lucia).ToListAsync()) bd.LineaCarrito.Remove(l);
        await bd.SaveChangesAsync();
        foreach (var id in new[] { 1, enCasa, enAmason }) await carrito.CambiarAsync(Lucia, new(id, 2), "domicilio");
        var pedidos = s.GetRequiredService<ServicioPedidos>();
        var antes = DateTime.Now.AddSeconds(-1);
        var idPedido = (await pedidos.CrearAsync(Lucia, new("domicilio", 1, null, null, "Lucía", "600111222", "efectivo", null, null))).IdPedido;
        bd.ChangeTracker.Clear();
        var paquetes = await bd.Paquete.AsNoTracking().Include(p => p.LineaPedido).Where(p => p.IdPedido == idPedido).OrderBy(p => p.IdPaquete).ToListAsync();
        Assert.Equal(2, paquetes.Count);

        // Logística se entera en su campana: un aviso por paquete, y el del almacén del vendedor dice dónde recogerlo
        var avisos = await bd.Alerta.AsNoTracking().Where(a => a.IdPaquete != null && paquetes.Select(p => p.IdPaquete).Contains(a.IdPaquete.Value)).ToListAsync();
        Assert.Equal(2, avisos.Count);
        Assert.All(avisos, a => Assert.NotNull(a.IdDepartamento));
        Assert.Contains("Calle del Almacén 5", avisos.Single(a => a.IdPaquete == paquetes[1].IdPaquete).Mensaje);
        Assert.Null(paquetes[0].DireccionOrigen);
        Assert.Equal([1, enAmason], paquetes[0].LineaPedido.Select(l => l.IdProducto).Order());
        Assert.Equal(("Calle del Almacén 5, Madrid", "28045", empresa.IdEmpresa), (paquetes[1].DireccionOrigen, paquetes[1].CpOrigen, paquetes[1].IdEmpresa));

        // Al confirmarlo sale el stock; si mientras tanto edita el producto, no pisa lo vendido
        await s.GetRequiredService<ServicioPedidosAdmin>().ConfirmarAsync(Carlos, idPedido);
        bd.ChangeTracker.Clear();
        Assert.Equal(8, (await productos.ListarAsync(ModaSur)).Single(p => p.Id == enCasa).Stock);
        bd.ChangeTracker.Clear();
        await productos.ModificarAsync(ModaSur, enCasa, Datos("Chaleco", 15, "vendedor", visto: 10));
        bd.ChangeTracker.Clear();
        Assert.Equal(13, (await productos.ListarAsync(ModaSur)).Single(p => p.Id == enCasa).Stock);

        // El vendedor ve sus dos ventas; la etiqueta, solo de lo que sale de su almacén
        var ventas = await productos.PedidosAsync(ModaSur);
        Assert.Equal(2, ventas.Count);
        Assert.Equal(("vendedor", "en_preparacion", paquetes[1].CodigoQr), Datos2(ventas.Single(v => v.IdProducto == enCasa)));
        Assert.Equal(("amason", "en_preparacion", null), Datos2(ventas.Single(v => v.IdProducto == enAmason)));
        static (string, string, string?) Datos2(LineaPedidoVendedor v) => (v.OrigenEnvio, v.EstadoEnvio, v.CodigoQr);

        // Logística: la ruta pasa por su almacén antes de entregar
        var rutas = s.GetRequiredService<ServicioRutas>();
        var hoy = DateOnly.FromDateTime(DateTime.Now);
        var manana = hoy.AddDays(1);
        var idCasa = paquetes[1].IdPaquete;
        Assert.Equal("Calle del Almacén 5, Madrid, 28045", (await rutas.PlanificacionAsync(manana)).SinRuta.Single(p => p.Tipo == "paquete" && p.Id == idCasa).Origen);
        await rutas.ProponerAsync(manana);
        bd.ChangeTracker.Clear();
        var plan = await rutas.PlanificacionAsync(manana);
        var ruta = plan.Rutas.Single(r => r.Paradas.Any(p => p.Tipo == TipoParada.Recogida));
        var recogida = ruta.Paradas.Single(p => p.Tipo == TipoParada.Recogida);
        Assert.Equal((idCasa, "pendiente"), (recogida.Id, recogida.Estado));
        Assert.True(recogida.Orden < ruta.Paradas.Single(p => p.Tipo == TipoParada.Paquete && p.Id == idCasa).Orden);
        Assert.Equal(Enumerable.Range(1, ruta.Paradas.Count), ruta.Paradas.Select(p => p.Orden));
        Assert.Equal(ruta.Paradas.Count + 2, ruta.Recorrido.Length);

        // Se quita con su paquete y vuelve con él
        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => rutas.QuitarParadaAsync(ruta.Id, new("recogida", idCasa)))).Estado);
        await rutas.QuitarParadaAsync(ruta.Id, new("paquete", idCasa));
        bd.ChangeTracker.Clear();
        Assert.DoesNotContain((await rutas.PlanificacionAsync(manana)).Rutas.SelectMany(r => r.Paradas), p => p.Id == idCasa && p.Tipo != TipoParada.Devolucion);
        await rutas.AnadirParadaAsync(ruta.Id, new("paquete", idCasa));
        bd.ChangeTracker.Clear();
        Assert.Equal(["recogida", "paquete"], (await rutas.PlanificacionAsync(manana)).Rutas.Single(r => r.Id == ruta.Id).Paradas.TakeLast(2).Select(p => p.Tipo));

        // El repartidor sale sin él, lo recoge escaneando y pasa a reparto
        await bd.Ruta.Where(r => r.Fecha == hoy).ExecuteUpdateAsync(r => r.SetProperty(x => x.Fecha, hoy.AddDays(-30)));
        await bd.Vehiculo.Where(v => v.Estado == "en_ruta").ExecuteUpdateAsync(v => v.SetProperty(x => x.Estado, "disponible"));
        await bd.Ruta.Where(r => r.IdRuta == ruta.Id).ExecuteUpdateAsync(r => r.SetProperty(x => x.Fecha, hoy).SetProperty(x => x.IdRepartidor, Pedro).SetProperty(x => x.RevisadaPor, 6));
        bd.ChangeTracker.Clear();
        var reparto = s.GetRequiredService<ServicioReparto>();
        Assert.DoesNotContain(paquetes[1].NumeroSeguimiento, (await reparto.EmpezarAsync(ruta.Id, Pedro)).SinCargar);
        bd.ChangeTracker.Clear();
        var parada = (await reparto.HoyAsync(Pedro)).Ruta!.Paradas.Single(p => p.Tipo == TipoParada.Recogida);
        Assert.Equal(("Moda Sur S.L.", "Calle del Almacén 5, Madrid, 28045", "pendiente"), (parada.Destinatario, parada.Direccion, parada.Estado));
        await reparto.EscanearAsync(new(paquetes[1].CodigoQr), Pedro);
        bd.ChangeTracker.Clear();
        Assert.Equal("recogida", (await reparto.HoyAsync(Pedro)).Ruta!.Paradas.Single(p => p.Tipo == TipoParada.Recogida).Estado);
        bd.ChangeTracker.Clear();
        Assert.Equal("en_reparto", (await productos.PedidosAsync(ModaSur)).Single(v => v.IdProducto == enCasa).EstadoEnvio);

        // El programa del vendedor pregunta qué hay de nuevo: sus dos ventas y el paso a reparto, en orden
        var novedades = await productos.NovedadesAsync(ModaSur, antes);
        Assert.Equal(new[] { enAmason, enCasa }.Order(), novedades.Cambios.Where(c => c.Tipo == "pedido").Select(c => c.IdProducto!.Value).Order());
        Assert.Contains(novedades.Cambios, c => c.Tipo == "envio" && c.Estado == "en_reparto" && c.NumeroSeguimiento == paquetes[1].NumeroSeguimiento);
        Assert.Equal(novedades.Cambios.Max(c => c.Fecha), novedades.Hasta);
        Assert.Empty((await productos.NovedadesAsync(ModaSur, novedades.Hasta)).Cambios);
    }

    [FactBd]
    public async Task Al_cancelar_un_pedido_vuelve_el_stock_del_vendedor_aunque_ya_no_venda()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var vendedores = s.GetRequiredService<ServicioVendedores>();
        var productos = s.GetRequiredService<ServicioProductosVendedor>();
        await vendedores.SolicitarAsync(ModaSur, new("Ropa", "Calle del Almacén 5", "Madrid", "28045"));
        await vendedores.AprobarAsync(4, Laura);
        var id = await productos.CrearAsync(ModaSur, Datos("Chaleco", 10, "vendedor"));
        var admin = s.GetRequiredService<ServicioPedidosAdmin>();
        var pedido = await s.GetRequiredService<ServicioPedidos>().CrearPorTelefonoAsync(Carlos, 1, [(id, 3)],
            new("domicilio", 1, null, null, null, null, "efectivo", null, null));
        bd.ChangeTracker.Clear();
        await admin.ConfirmarAsync(Carlos, pedido);
        await bd.Empresa.Where(e => e.IdCliente == 4).ExecuteUpdateAsync(e => e.SetProperty(x => x.Activa, false));
        bd.ChangeTracker.Clear();
        Assert.Equal(7, await bd.Producto.Where(p => p.IdProducto == id).Select(p => p.Stock).SingleAsync());
        await admin.CancelarAsync(Carlos, pedido);
        bd.ChangeTracker.Clear();
        Assert.Equal(10, await bd.Producto.Where(p => p.IdProducto == id).Select(p => p.Stock).SingleAsync());
    }
}
