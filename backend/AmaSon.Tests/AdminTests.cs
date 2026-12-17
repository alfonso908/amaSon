using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

public class CobrosTests
{
    [Theory]
    [InlineData("2026-12-14", 20, "2026-12-20")]   // aún no ha llegado este mes
    [InlineData("2026-12-20", 20, "2027-01-20")]   // hoy ya es el día: el mes que viene
    [InlineData("2027-01-31", 31, "2027-02-28")]   // febrero no tiene 31: el último día
    [InlineData("2027-02-10", 31, "2027-02-28")]
    public void El_proximo_dia_de_cobro(string hoy, int dia, string esperado) =>
        Assert.Equal(DateOnly.Parse(esperado), Cobros.ProximoDiaCobro(DateOnly.Parse(hoy), dia));
}

public class AdminTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    private const int Carlos = 3;   // ventas
    private const int Marta = 4;    // compras

    [FactBd]
    public async Task Pedido_por_telefono_confirmado_albaran_y_factura_que_se_cierra_al_cobrar()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        var pedidos = s.GetRequiredService<ServicioPedidosAdmin>();
        var facturas = s.GetRequiredService<ServicioFacturas>();
        await using var t = await bd.Database.BeginTransactionAsync();

        var idCliente = await bd.Cliente.Where(c => c.IdUsuario == 13).Select(c => c.IdCliente).SingleAsync();
        var stockAntes = await bd.Producto.Where(p => p.IdProducto == 3).Select(p => p.Stock).SingleAsync();
        var peticion = new PeticionPedido("domicilio", null, new DireccionNueva("Calle Mayor 1", "Madrid", "28013", null), null, null, null, "efectivo", null, null);
        var id = await pedidos.CrearPorTelefonoAsync(Carlos, new PeticionPedidoTelefono(idCliente, [new LineaNueva(3, 2)], peticion));

        var pedido = await bd.Pedido.AsNoTracking().SingleAsync(p => p.IdPedido == id);
        Assert.Equal(("telefono", "pendiente", Carlos), (pedido.Canal, pedido.Estado, pedido.RegistradoPor!.Value));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => pedidos.CrearAlbaranAsync(id, null));   // sin confirmar no hay albarán

        await pedidos.ConfirmarAsync(Carlos, id);
        Assert.Equal(stockAntes - 2, await bd.Producto.Where(p => p.IdProducto == 3).Select(p => p.Stock).SingleAsync());
        var idAlbaran = await pedidos.CrearAlbaranAsync(id, "Dejar en portería");
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => pedidos.CrearAlbaranAsync(id, null))).Estado);
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => facturas.CrearAsync(idAlbaran))).Estado);   // aún no entregado

        await bd.Pedido.Where(p => p.IdPedido == id).ExecuteUpdateAsync(x => x.SetProperty(p => p.Estado, "entregado"));
        bd.ChangeTracker.Clear();
        var idFactura = await facturas.CrearAsync(idAlbaran);
        var factura = await facturas.DetalleAsync(idFactura);
        Assert.Equal("pendiente", factura.Resumen.Estado);
        Assert.Equal(DateOnly.FromDateTime(DateTime.Today).AddDays(30), factura.Resumen.FechaVencimiento);
        Assert.Equal(pedido.Total, factura.BaseImponible + factura.Iva);
        Assert.Equal(factura.BaseImponible, factura.Lineas.Sum(l => l.Importe));
        Assert.Contains(factura.Lineas, l => l.Concepto.StartsWith("Envío"));

        // El efectivo del pedido se cobra al entregarlo: al marcarlo, la factura queda pagada
        var pago = factura.Pagos.Single(p => p.Origen == "pedido");
        Assert.True(pago.PuedeMarcarCobrado);
        await facturas.MarcarCobradoAsync(pago.Id);
        bd.ChangeTracker.Clear();
        Assert.Equal("pagada", (await facturas.DetalleAsync(idFactura)).Resumen.Estado);
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => facturas.AnularAsync(idFactura))).Estado);
    }

    [FactBd]
    public async Task Un_pago_en_la_oficina_no_puede_pasar_de_lo_pendiente()
    {
        using var ambito = api.Services.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
        var facturas = ambito.ServiceProvider.GetRequiredService<ServicioFacturas>();
        await using var t = await bd.Database.BeginTransactionAsync();
        var f = await bd.Factura.AsNoTracking().FirstAsync(x => x.Estado == "pendiente");
        var pendiente = (await facturas.DetalleAsync(f.IdFactura)).Pendiente;

        await Assert.ThrowsAsync<ExcepcionNegocio>(() => facturas.RegistrarPagoAsync(f.IdFactura, new PeticionPagoFactura(pendiente + 1, "transferencia")));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => facturas.RegistrarPagoAsync(f.IdFactura, new PeticionPagoFactura(1, "bizum")));
        await facturas.RegistrarPagoAsync(f.IdFactura, new PeticionPagoFactura(pendiente, "transferencia"));
        bd.ChangeTracker.Clear();
        Assert.Equal("pagada", (await facturas.DetalleAsync(f.IdFactura)).Resumen.Estado);
    }

    [FactBd]
    public async Task El_stock_cambia_con_entradas_ajustes_y_al_recibir_una_compra()
    {
        using var ambito = api.Services.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
        var productos = ambito.ServiceProvider.GetRequiredService<ServicioProductosAdmin>();
        await using var t = await bd.Database.BeginTransactionAsync();
        int Stock() => bd.Producto.AsNoTracking().Where(p => p.IdProducto == 1).Select(p => p.Stock!.Value).Single();
        var inicial = Stock();

        await productos.MoverStockAsync(Marta, 1, new PeticionStock("entrada", 5, null));
        Assert.Equal(inicial + 5, Stock());
        await productos.MoverStockAsync(Marta, 1, new PeticionStock("ajuste", 3, "Recuento de diciembre"));
        Assert.Equal(3, Stock());
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => productos.MoverStockAsync(Marta, 1, new PeticionStock("ajuste", 3, "Otra vez")));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => productos.MoverStockAsync(Marta, 1, new PeticionStock("ajuste", 1, null)));   // sin motivo

        var proveedor = await bd.Producto.Where(p => p.IdProducto == 1).Select(p => p.IdProveedor!.Value).SingleAsync();
        var id = await productos.CrearCompraAsync(Marta, new PeticionCompra(proveedor, null, null, [new LineaCompraNueva(1, 10, 1.50m)]));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => productos.CambiarEstadoCompraAsync(id, "recibida"));   // antes, enviada
        await productos.CambiarEstadoCompraAsync(id, "enviada");
        await productos.CambiarEstadoCompraAsync(id, "recibida");
        Assert.Equal(13, Stock());
        Assert.Equal(15m, (await productos.CompraAsync(id)).Subtotal);
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => productos.CambiarEstadoCompraAsync(id, "cancelada"));
    }

    [FactBd]
    public async Task Cada_perfil_de_la_oficina_solo_ve_su_parte()
    {
        var ventas = await api.ClienteDeAsync("carlos");
        var compras = await api.ClienteDeAsync("marta");
        var contable = await api.ClienteDeAsync("javier");

        Assert.Equal(HttpStatusCode.OK, (await ventas.GetAsync("/api/admin/pedidos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ventas.GetAsync("/api/admin/facturas")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ventas.GetAsync("/api/admin/compras")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await compras.GetAsync("/api/admin/clientes")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await compras.GetAsync("/api/admin/compras")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await contable.GetAsync("/api/admin/facturas")).StatusCode);
        // Contabilidad consulta los pedidos, pero no los confirma
        Assert.Equal(HttpStatusCode.Forbidden, (await contable.PostAsync("/api/admin/pedidos/1/confirmar", null)).StatusCode);

        var panel = await ventas.GetFromJsonAsync<JsonElement>("/api/admin/panel");
        Assert.Equal(JsonValueKind.Number, panel.GetProperty("pedidosPorRevisar").ValueKind);
        Assert.Equal(JsonValueKind.Null, panel.GetProperty("facturasSinPagar").ValueKind);

        // El buscador tampoco enseña lo que no le toca: contabilidad no ve dónde está un paquete
        var paquetes = await contable.GetFromJsonAsync<JsonElement>("/api/admin/buscar?q=AMS");
        Assert.All(paquetes.EnumerateArray().Where(r => r.GetProperty("tipo").GetString() == "paquete"),
            r => Assert.Contains(r.GetProperty("estado").GetString(), new[] { "entregado", "sin_entregar" }));
    }
}

/// <summary>Contabilidad ve lo que se debe a cada punto de recogida y lo paga, una a una o todo lo de un punto.</summary>
public class ComisionesTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    private const int KioscoSol = 16;
    private const int EstancoPlaza = 17;

    [FactBd]
    public async Task Contabilidad_ve_lo_que_se_debe_a_cada_punto_y_lo_paga()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        var comisiones = s.GetRequiredService<ServicioComisiones>();
        await using var t = await bd.Database.BeginTransactionAsync();

        // El resumen de cada punto cuadra con sus comisiones
        var debe = await bd.Comision.Where(c => c.IdPunto == KioscoSol && !c.Pagada).Select(c => c.Importe).ToListAsync();
        var lista = await comisiones.ListarAsync(new FiltroComisiones(null, null));
        var kiosco = Assert.Single(lista.Puntos, p => p.IdPunto == KioscoSol);
        Assert.Equal((debe.Count, debe.Sum()), (kiosco.Pendientes, kiosco.ImportePendiente));
        Assert.Equal(lista.Puntos.Sum(p => p.ImportePendiente), lista.TotalPendiente);

        // Los filtros: solo las pendientes del kiosco
        var suyas = await comisiones.ListarAsync(new FiltroComisiones(KioscoSol, "pendiente"));
        Assert.Equal(debe.Count, suyas.Lista.Total);
        Assert.All(suyas.Lista.Elementos, c => Assert.Equal((KioscoSol, false), (c.IdPunto, c.Pagada)));

        // Una a una: no se paga dos veces
        var una = suyas.Lista.Elementos[0];
        await comisiones.MarcarPagadaAsync(una.Id);
        Assert.True(await bd.Comision.Where(c => c.IdComision == una.Id).Select(c => c.Pagada).SingleAsync());
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => comisiones.MarcarPagadaAsync(una.Id))).Estado);
        Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => comisiones.MarcarPagadaAsync(999_999))).Estado);

        // Todo lo de un punto de una vez
        var debeEstanco = await bd.Comision.Where(c => c.IdPunto == EstancoPlaza && !c.Pagada).Select(c => c.Importe).ToListAsync();
        Assert.NotEmpty(debeEstanco);
        var pagadas = await comisiones.PagarPuntoAsync(EstancoPlaza);
        Assert.Equal((debeEstanco.Count, debeEstanco.Sum()), (pagadas.Comisiones, pagadas.Importe));
        Assert.False(await bd.Comision.AnyAsync(c => c.IdPunto == EstancoPlaza && !c.Pagada));
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => comisiones.PagarPuntoAsync(EstancoPlaza))).Estado);
        Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => comisiones.PagarPuntoAsync(999_999))).Estado);
    }

    [FactBd]
    public async Task Solo_quien_lleva_los_pagos_ve_y_paga_las_comisiones()
    {
        var contable = await api.ClienteDeAsync("javier");
        var ventas = await api.ClienteDeAsync("carlos");
        var punto = await api.ClienteDeAsync("kiosco.sol@gmail.com");

        Assert.Equal(HttpStatusCode.OK, (await contable.GetAsync("/api/admin/comisiones?estado=pendiente")).StatusCode);
        foreach (var cliente in new[] { ventas, punto })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync("/api/admin/comisiones")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PostAsync("/api/admin/comisiones/1/pagada", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PostAsync($"/api/admin/comisiones/puntos/{KioscoSol}/pagar", null)).StatusCode);
        }
    }
}
