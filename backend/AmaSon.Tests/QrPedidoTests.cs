using System.Net;
using System.Net.Http.Json;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Colaboradores;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Aplicacion.Seguimiento;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Dominio.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

/// <summary>El QR nace con el pedido, se guarda y es el mismo para el cliente, la oficina y el seguimiento.</summary>
public sealed class QrPedidoTests : IDisposable
{
    private readonly ApiEnMemoria api = new ApiEnMemoria().Sembrar();

    public void Dispose() => api.Dispose();

    private T Servicio<T>() where T : notnull => api.Services.CreateScope().ServiceProvider.GetRequiredService<T>();

    private async Task<int> PedirAsync()
    {
        var cliente = api.ClienteDe(ApiEnMemoria.UsuarioCliente);
        (await cliente.PutAsJsonAsync("/api/tienda/carrito/1", new { cantidad = 2, seleccionado = true })).EnsureSuccessStatusCode();
        var respuesta = await cliente.PostAsJsonAsync("/api/tienda/pedidos", new PeticionPedido(
            "domicilio", null, new DireccionNueva("Calle Mayor 1", "Madrid", "28013", null), null, "Lucía", null, "efectivo", null, null));
        Assert.True(respuesta.IsSuccessStatusCode, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<PedidoCreado>())!.IdPedido;
    }

    [Fact]
    public async Task Cada_pedido_guarda_su_qr_y_todos_ven_el_mismo()
    {
        var primero = await PedirAsync();
        var segundo = await PedirAsync();

        using var bd = api.Bd();
        var qr = (await bd.Paquete.SingleAsync(p => p.IdPedido == primero)).CodigoQr;
        Assert.True(Guid.TryParse(qr, out _));
        Assert.NotEqual(qr, (await bd.Paquete.SingleAsync(p => p.IdPedido == segundo)).CodigoQr);

        var cliente = api.ClienteDe(ApiEnMemoria.UsuarioCliente);
        Assert.Equal(qr, Assert.Single((await cliente.GetFromJsonAsync<PedidoDetalle>($"/api/tienda/pedidos/{primero}"))!.Paquetes).CodigoQr);
        Assert.Equal(qr, Assert.Single((await Servicio<ServicioPedidosAdmin>().DetalleAsync(primero)).Paquetes).CodigoQr);
    }

    [Fact]
    public async Task Con_el_qr_se_sigue_el_pedido_igual_que_con_su_numero()
    {
        var id = await PedirAsync();
        using var bd = api.Bd();
        var paquete = await bd.Paquete.SingleAsync(p => p.IdPedido == id);

        var publico = await api.CreateClient().GetFromJsonAsync<SeguimientoVista>($"/api/seguimiento/{paquete.CodigoQr}");
        Assert.Equal((paquete.NumeroSeguimiento, "publico", null, null), (publico!.NumeroSeguimiento, publico.Acceso, publico.DireccionDestino, publico.CodigoRecogida));
        var suyo = await api.ClienteDe(ApiEnMemoria.UsuarioCliente).GetFromJsonAsync<SeguimientoVista>($"/api/seguimiento/{paquete.CodigoQr}");
        Assert.Equal("cliente", suyo!.Acceso);
        Assert.Equal(HttpStatusCode.NotFound, (await api.CreateClient().GetAsync($"/api/seguimiento/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task El_mismo_qr_vale_desde_la_carga_hasta_la_devolucion()
    {
        var id = await PedirAsync();
        string qr;
        using (var bd = api.Bd())
        {
            var paquete = await bd.Paquete.SingleAsync(p => p.IdPedido == id);
            qr = paquete.CodigoQr;
            bd.Ruta.Add(new Ruta { IdRuta = 1, IdRepartidor = 7, IdVehiculo = 1, Fecha = DateOnly.FromDateTime(DateTime.Now), Estado = "planificada" });
            paquete.IdRuta = 1;
            await bd.SaveChangesAsync();
        }

        // Al cargarlo en la furgoneta
        Assert.Equal("enviado", (await Servicio<ServicioReparto>().EscanearAsync(new PeticionEscaneo(qr), 7)).Estado);
        using (var bd = api.Bd())
        {
            Assert.Contains(await bd.EventoSeguimiento.ToListAsync(), e => e.Estado == "enviado" && e.Origen == "escaneo_qr");
            // En memoria no hay triggers: se pone a mano el final de la entrega
            var paquete = await bd.Paquete.SingleAsync(p => p.IdPedido == id);
            (paquete.Estado, paquete.EntregadoEn) = ("entregado", "domicilio");
            await bd.SaveChangesAsync();
        }

        // Y al devolverlo en un punto
        await Servicio<ServicioPunto>().RecibirDevolucionAsync(ApiEnMemoria.UsuarioPunto, new PeticionDevolucionPunto(qr, "No me queda bien"));
        Assert.Equal("pendiente", Assert.Single((await api.ClienteDe(ApiEnMemoria.UsuarioCliente).GetFromJsonAsync<PedidoDetalle>($"/api/tienda/pedidos/{id}"))!.Paquetes).Devolucion!.Estado);
    }
}
