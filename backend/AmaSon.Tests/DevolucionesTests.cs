using System.Net;
using System.Net.Http.Json;
using AmaSon.Aplicacion.Colaboradores;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Dominio.Entidades;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

/// <summary>Solicitud de devolución del cliente, con la base de datos en memoria.</summary>
public sealed class DevolucionesTests : IDisposable
{
    private const int EnCasa = 50, EnPunto = 51, EnCamino = 52, Ajeno = 53, Envio = 54, Repartidor = 7;
    private readonly ApiEnMemoria api = new ApiEnMemoria().Sembrar();

    public DevolucionesTests()
    {
        using var bd = api.Bd();
        bd.Cliente.Add(new Cliente { IdCliente = 2, Tipo = "particular", Nombre = "Otro", NifCif = "23456789D", Email = "otro@example.com", ModalidadPago = "inmediato", Activo = true });
        void Nuevo(int id, int cliente, string tipo, string estado, string entrega)
        {
            bd.Pedido.Add(new Pedido { IdPedido = id, IdCliente = cliente, Tipo = tipo, Canal = "web", Estado = "entregado", FormaPago = "tarjeta", Fecha = DateTime.Now });
            bd.Paquete.Add(new Paquete
            {
                IdPaquete = id, NumeroSeguimiento = Numero(id), CodigoQr = $"QR-{id}", CodigoRecogida = "1234", IdEmpresa = 1, IdPedido = id, IdTarifa = 3,
                TipoEntrega = entrega, IdPunto = entrega == "domicilio" ? null : ApiEnMemoria.UsuarioPunto, NombreDestinatario = "Lucía",
                DireccionDestino = "Calle 1", CpDestino = "28001", PesoKg = 1, Estado = estado, EntregadoEn = estado == "entregado" ? entrega : null
            });
        }
        Nuevo(EnCasa, 1, "compra", "entregado", "domicilio");
        Nuevo(EnPunto, 1, "compra", "entregado", "punto_recogida");
        Nuevo(EnCamino, 1, "compra", "en_reparto", "domicilio");
        Nuevo(Ajeno, 2, "compra", "entregado", "domicilio");
        Nuevo(Envio, 1, "envio", "entregado", "domicilio");
        bd.Ruta.Add(new Ruta { IdRuta = 1, IdRepartidor = Repartidor, IdVehiculo = 1, Fecha = DateOnly.FromDateTime(DateTime.Now), Estado = "en_curso" });
        bd.SaveChanges();
    }

    public void Dispose() => api.Dispose();

    private static string Numero(int id) => $"AMS0000000{id}";

    private Task<HttpResponseMessage> PedirAsync(int pedido, string? motivo = "No es lo que esperaba", int? paquete = null) =>
        api.ClienteDe(ApiEnMemoria.UsuarioCliente).PostAsJsonAsync($"/api/tienda/pedidos/{pedido}/devolucion", new PeticionDevolucion(Numero(paquete ?? pedido), motivo));

    private async Task<PaqueteVista> PaqueteAsync(int pedido) =>
        Assert.Single((await api.ClienteDe(ApiEnMemoria.UsuarioCliente).GetFromJsonAsync<PedidoDetalle>($"/api/tienda/pedidos/{pedido}"))!.Paquetes);

    private T Servicio<T>() where T : notnull => api.Services.CreateScope().ServiceProvider.GetRequiredService<T>();

    [Fact]
    public async Task Lo_recibido_en_casa_se_pide_y_el_repartidor_lo_recoge_con_el_mismo_qr()
    {
        Assert.Equal(("domicilio", "QR-50"), ((await PaqueteAsync(EnCasa)).Devolver, (await PaqueteAsync(EnCasa)).CodigoQr));

        Assert.Equal(HttpStatusCode.Created, (await PedirAsync(EnCasa)).StatusCode);

        var visto = await PaqueteAsync(EnCasa);
        Assert.Equal(("pendiente", "No es lo que esperaba", null), (visto.Devolucion!.Estado, visto.Devolucion.Motivo, visto.Devolver));
        Assert.Equal("QR-50", visto.CodigoQr);
        Assert.Equal(HttpStatusCode.Conflict, (await PedirAsync(EnCasa)).StatusCode);   // una por paquete

        // Logística la pone en la ruta y el repartidor escanea el QR del paquete
        using (var bd = api.Bd())
        {
            var d = await bd.Devolucion.SingleAsync();
            Assert.Equal((EnCasa, null), (d.IdPaquete, d.IdPunto));
            d.IdRuta = 1;
            await bd.SaveChangesAsync();
        }
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => Servicio<ServicioPunto>().RecibirDevolucionAsync(ApiEnMemoria.UsuarioPunto, new("QR-50", "x")));   // ya está en una ruta
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => Servicio<ServicioReparto>().EscanearAsync(new PeticionEscaneo("QR-50"), Repartidor + 1));
        Assert.Equal("recogida", (await Servicio<ServicioReparto>().EscanearAsync(new PeticionEscaneo("QR-50"), Repartidor)).Estado);
        Assert.Equal("recogida", (await PaqueteAsync(EnCasa)).Devolucion!.Estado);
    }

    [Fact]
    public async Task Lo_recogido_en_un_punto_se_lleva_a_un_punto()
    {
        Assert.Equal(("punto_recogida", "QR-51"), ((await PaqueteAsync(EnPunto)).Devolver, (await PaqueteAsync(EnPunto)).CodigoQr));
        Assert.Equal(HttpStatusCode.Conflict, (await PedirAsync(EnPunto)).StatusCode);

        await Servicio<ServicioPunto>().RecibirDevolucionAsync(ApiEnMemoria.UsuarioPunto, new("QR-51", "Roto"));

        Assert.Equal(("pendiente", "Punto"), ((await PaqueteAsync(EnPunto)).Devolucion!.Estado, (await PaqueteAsync(EnPunto)).Devolucion!.Punto));
    }

    [Fact]
    public async Task Si_la_pidio_en_casa_y_la_lleva_a_un_punto_es_la_misma_devolucion()
    {
        await PedirAsync(EnCasa);
        await Servicio<ServicioPunto>().RecibirDevolucionAsync(ApiEnMemoria.UsuarioPunto, new("QR-50", "La trae el cliente"));

        using var bd = api.Bd();
        var d = await bd.Devolucion.SingleAsync();
        Assert.Equal((ApiEnMemoria.UsuarioPunto, "No es lo que esperaba"), (d.IdPunto!.Value, d.Motivo));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => Servicio<ServicioPunto>().RecibirDevolucionAsync(ApiEnMemoria.UsuarioPunto, new("QR-50", "Otra vez")));
    }

    [Theory]
    [InlineData(EnCamino, null, "motivo", 409)]   // sin entregar
    [InlineData(Envio, null, "motivo", 409)]      // lo recibió otra persona
    [InlineData(Ajeno, null, "motivo", 404)]      // de otro cliente
    [InlineData(EnCasa, Ajeno, "motivo", 404)]    // paquete de otro pedido
    [InlineData(EnCasa, null, "  ", 400)]
    public async Task Lo_que_no_se_puede_devolver_no_guarda_nada(int pedido, int? paquete, string motivo, int estado)
    {
        var respuesta = await PedirAsync(pedido, motivo, paquete);

        Assert.Equal(estado, (int)respuesta.StatusCode);
        Assert.NotEmpty((await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Title!);
        using var bd = api.Bd();
        Assert.False(await bd.Devolucion.AnyAsync());
    }
}
