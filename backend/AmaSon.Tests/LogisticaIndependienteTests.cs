using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Aplicacion.Marketplace;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

/// <summary>La aplicación de logística y la API del marketplace para amaSón. Todo va en una transacción que no se confirma.</summary>
public class LogisticaIndependienteTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    private const int Elena = 6, Pedro = 7, Luis = 8, Lucia = 11, ModaSur = 14, Laura = 2;
    private const string FirmaPng = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";
    private static DateOnly Hoy => DateOnly.FromDateTime(DateTime.Now);

    private async Task ConAsync(Func<IServiceProvider, AmasonContext, Task> hacer)
    {
        using var ambito = api.Services.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        await hacer(ambito.ServiceProvider, bd);
    }

    private static async Task<int> CompraAsync(IServiceProvider s, AmasonContext bd, string forma)
    {
        await bd.LineaCarrito.Where(l => l.IdCarritoNavigation.IdClienteNavigation.IdUsuario == Lucia).ExecuteDeleteAsync();
        await s.GetRequiredService<ServicioCarrito>().CambiarAsync(Lucia, new(3, 2), "domicilio");
        var pedido = (await s.GetRequiredService<ServicioPedidos>().CrearAsync(Lucia, new("domicilio", 1, null, null, "Lucía", "600111222", forma, null, null))).IdPedido;
        bd.ChangeTracker.Clear();
        return await bd.Paquete.Where(p => p.IdPedido == pedido).Select(p => p.IdPaquete).SingleAsync();
    }

    [FactBd]
    public Task Logistica_lleva_un_pedido_de_principio_a_fin_con_una_sola_sesion() => ConAsync(async (s, bd) =>
    {
        var envios = s.GetRequiredService<ServicioEnviosLogistica>();
        var rutas = s.GetRequiredService<ServicioRutas>();
        var reparto = s.GetRequiredService<ServicioReparto>();
        // Un repartidor y una furgoneta libres, sin nada a medias
        await bd.Ruta.Where(r => r.Estado != "finalizada").ExecuteUpdateAsync(r => r.SetProperty(x => x.Estado, "finalizada").SetProperty(x => x.Fecha, Hoy.AddDays(-1)));
        await bd.Vehiculo.Where(v => v.Estado == "en_ruta").ExecuteUpdateAsync(v => v.SetProperty(x => x.Estado, "disponible"));
        var id = await CompraAsync(s, bd, "efectivo");
        var paquete = await bd.Paquete.AsNoTracking().SingleAsync(p => p.IdPaquete == id);
        async Task<EnvioDetalle> Ver() { bd.ChangeTracker.Clear(); return await envios.DetalleAsync(paquete.NumeroSeguimiento); }

        Assert.Equal((Situacion.PorConfirmar, "confirmar"), ((await Ver()).Envio.Situacion, (await Ver()).Siguiente));
        Assert.Contains((await envios.ListarAsync(Situacion.PorConfirmar, paquete.NumeroSeguimiento, 1)).Lista.Elementos, e => e.Id == id);
        await envios.ConfirmarAsync(Elena, id);
        Assert.Equal("ruta", (await Ver()).Siguiente);
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => envios.ConfirmarAsync(Elena, id))).Estado);

        // Ruta hecha a mano: con quién y con qué
        var ruta = await rutas.CrearAsync(new(null, Luis, 2, [id]));
        var preparado = await Ver();
        Assert.Equal((Situacion.Preparado, "cargar", ruta, Luis), (preparado.Envio.Situacion, preparado.Siguiente, preparado.Envio.Ruta!.Id, preparado.Envio.Ruta.IdRepartidor));
        Assert.False(string.IsNullOrEmpty(preparado.Envio.Ruta.Telefono));
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => rutas.CrearAsync(new(null, Luis, 3, [id])))).Estado);   // ya tiene ruta

        Assert.Equal(1, await envios.CargarRutaAsync(Elena, ruta));
        Assert.Equal("salir", (await Ver()).Siguiente);
        await envios.SalirAsync(Elena, ruta);   // sin revisar antes: la revisa quien la saca
        Assert.Equal((Situacion.EnCalle, "entregar"), ((await Ver()).Envio.Situacion, (await Ver()).Siguiente));

        // Las mismas pruebas que al repartidor, y nadie que no sea logística o el suyo
        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => reparto.EntregarAsync(id, new("no", "12345678Z", FirmaPng), Elena, oficina: true))).Estado);
        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => reparto.EntregarAsync(id, new(paquete.CodigoRecogida, "12345678Z", null), Elena, oficina: true))).Estado);
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => reparto.EntregarAsync(id, new(paquete.CodigoRecogida, "12345678Z", FirmaPng), Pedro))).Estado);
        await reparto.EntregarAsync(id, new(paquete.CodigoRecogida, "12345678Z", FirmaPng), Elena, oficina: true);
        var entregado = await Ver();
        Assert.Equal((Situacion.Entregado, "terminar"), (entregado.Envio.Situacion, entregado.Siguiente));
        Assert.StartsWith("Elena", entregado.Eventos[^1].Quien);   // queda quién lo hizo de verdad

        await reparto.TerminarAsync(ruta, Elena, oficina: true);
        Assert.Null((await Ver()).Siguiente);
        // Quien ha terminado puede hacer otra ruta el mismo día
        Assert.Null((await rutas.PlanificacionAsync(Hoy)).Repartidores.Single(r => r.Id == Luis).IdRuta);
    });

    [FactBd]
    public Task Lo_que_no_se_carga_vuelve_a_quedar_sin_ruta_al_terminarla() => ConAsync(async (s, bd) =>
    {
        var envios = s.GetRequiredService<ServicioEnviosLogistica>();
        await bd.Ruta.Where(r => r.Estado != "finalizada").ExecuteUpdateAsync(r => r.SetProperty(x => x.Estado, "finalizada").SetProperty(x => x.Fecha, Hoy.AddDays(-1)));
        await bd.Vehiculo.Where(v => v.Estado == "en_ruta").ExecuteUpdateAsync(v => v.SetProperty(x => x.Estado, "disponible"));
        var id = await CompraAsync(s, bd, "efectivo");
        await envios.ConfirmarAsync(Elena, id);
        var ruta = await s.GetRequiredService<ServicioRutas>().CrearAsync(new(null, Luis, 2, [id]));
        bd.ChangeTracker.Clear();
        Assert.Single((await envios.SalirAsync(Elena, ruta)).SinCargar);
        await s.GetRequiredService<ServicioReparto>().TerminarAsync(ruta, Elena, oficina: true);
        bd.ChangeTracker.Clear();
        Assert.Null(await bd.Paquete.Where(p => p.IdPaquete == id).Select(p => p.IdRuta).SingleAsync());
    });

    [FactBd]
    public Task Una_compra_con_tarjeta_sin_pagar_no_se_confirma() => ConAsync(async (s, bd) =>
    {
        var id = await CompraAsync(s, bd, "tarjeta");
        var envios = s.GetRequiredService<ServicioEnviosLogistica>();
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => envios.ConfirmarAsync(Elena, id))).Estado);
        var numero = await bd.Paquete.Where(p => p.IdPaquete == id).Select(p => p.NumeroSeguimiento).SingleAsync();
        var d = await envios.DetalleAsync(numero);
        Assert.Equal((Situacion.SinPagar, (string?)null), (d.Envio.Situacion, d.Siguiente));
    });

    [FactBd]
    public Task Logistica_da_de_alta_repartidores_y_les_manda_avisos_pero_no_toca_a_otros_trabajadores() => ConAsync(async (s, bd) =>
    {
        var repartidores = s.GetRequiredService<ServicioRepartidores>();
        var nuevo = new PeticionRepartidor("Nuria", "Vega", null, "600 555 444", "nuria.prueba.reparto", null, "Provisional1");
        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => repartidores.CrearAsync(Elena, nuevo with { Telefono = null }))).Estado);
        var id = await repartidores.CrearAsync(Elena, nuevo);
        bd.ChangeTracker.Clear();
        var r = (await repartidores.ListarAsync()).Single(x => x.Id == id);
        Assert.Equal(("disponible", true, true), (r.Disponibilidad, r.Activo, r.DebeCambiarPassword));
        Assert.Equal(["reparto"], await bd.UsuarioPermiso.Where(p => p.IdUsuario == id).Select(p => p.IdPermisoNavigation.Codigo).ToListAsync());

        await repartidores.AvisarAsync(id, new("Vuelve al almacén"));
        Assert.Equal("Logística: Vuelve al almacén", Assert.Single((await s.GetRequiredService<ServicioReparto>().HoyAsync(id)).Avisos).Mensaje);
        Assert.Equal(1, (await repartidores.ListarAsync()).Single(x => x.Id == id).AvisosSinLeer);

        foreach (var intento in new Func<Task>[]
                 {
                     () => repartidores.EditarAsync(Laura, nuevo), () => repartidores.ActivarAsync(Elena, Laura, false), () => repartidores.AvisarAsync(Laura, new("hola")),
                 })
            Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(intento)).Estado);
    });

    [FactBd]
    public Task El_mapa_lleva_el_telefono_del_repartidor() => ConAsync(async (s, bd) =>
    {
        await bd.Ruta.Where(r => r.IdRuta == 1).ExecuteUpdateAsync(r => r.SetProperty(x => x.Fecha, Hoy));
        var ruta = (await s.GetRequiredService<ServicioMapa>().DelDiaAsync(Hoy)).Rutas.Single(r => r.Id == 1);
        Assert.Equal((Pedro, "600000007"), (ruta.IdRepartidor, ruta.Telefono));
    });

    [FactBd]
    public Task AmaSon_lleva_por_api_a_cualquier_vendedor_y_cada_uno_solo_lo_suyo() => ConAsync(async (s, bd) =>
    {
        var vendedores = s.GetRequiredService<ServicioVendedores>();
        var productos = s.GetRequiredService<ServicioProductosVendedor>();
        var marketplace = s.GetRequiredService<ServicioMarketplace>();
        var idCliente = await bd.Cliente.Where(c => c.IdUsuario == ModaSur).Select(c => c.IdCliente).SingleAsync();
        if ((await vendedores.MiaAsync(ModaSur)).Estado is null) await vendedores.SolicitarAsync(ModaSur, new("Ropa", "Calle del Almacén 5", "Madrid", "28045"));
        if ((await vendedores.MiaAsync(ModaSur)).Estado != "aprobada") await vendedores.AprobarAsync(idCliente, Laura);
        bd.ChangeTracker.Clear();

        var id = await productos.CrearAsync(Laura, new("LI-1", "Chaleco de prueba", null, null, 20, 21, 10, null, 0.5m, "amason", 1, 1, 1), vendedor: idCliente);
        bd.ChangeTracker.Clear();
        await productos.CambiarAsync(Laura, id, new(null, null, null, null, 25, null, null, null, null, null), vendedor: idCliente);   // solo el precio
        await productos.CambiarAsync(Laura, id, new(null, null, null, null, null, null, 4, null, null, null), vendedor: idCliente);    // solo el stock
        bd.ChangeTracker.Clear();
        var p = await productos.UnoAsync(ModaSur, id);
        Assert.Equal(("Chaleco de prueba", 25m, 4), (p.Nombre, p.Precio, p.Stock));
        Assert.Equal(Laura, await bd.MovimientoStock.Where(m => m.IdProducto == id).OrderByDescending(m => m.IdMovimientoStock).Select(m => m.IdUsuario).FirstAsync());

        // El producto 1 es de amaSón: ni en nombre del vendedor ni con su sesión
        Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => productos.UnoAsync(Laura, 1, vendedor: idCliente))).Estado);
        Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => productos.CambiarAsync(ModaSur, 1, new(null, null, null, null, 1, null, null, null, null, null)))).Estado);

        Assert.Contains((await marketplace.ProductosAsync(new(Vendedor: idCliente, Q: "Chaleco de prueba"))).Elementos, x => x.Id == id && x.EnVenta);
        Assert.Contains((await marketplace.ResumenAsync()).PorVendedor, v => v.IdVendedor == idCliente && v.Productos > 0);
        await marketplace.ActivarVendedorAsync(idCliente, false);
        bd.ChangeTracker.Clear();
        Assert.False((await marketplace.ProductosAsync(new(Vendedor: idCliente))).Elementos.Single(x => x.Id == id).EnVenta);
        Assert.Equal(403, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => productos.ListarAsync(ModaSur))).Estado);
        Assert.NotNull((await marketplace.VentasAsync(new(Desde: Hoy.AddDays(-30)))).Elementos);
    });
}
