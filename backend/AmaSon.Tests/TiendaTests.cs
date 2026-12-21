using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Pagos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AmaSon.Tests;

/// <summary>REDSYS de mentira para las devoluciones: no sale nada a internet.</summary>
public sealed class RedsysFalso(IOptions<OpcionesRedsys> opciones) : ClienteRedsys(opciones, new HttpClient())
{
    public List<(string Orden, decimal Importe)> Devoluciones { get; } = [];
    public bool Fallar { get; set; }

    public override Task<RespuestaRedsys> DevolverAsync(string orden, decimal importe, CancellationToken ct = default)
    {
        Devoluciones.Add((orden, importe));
        return Task.FromResult(new RespuestaRedsys(orden, Fallar ? "0190" : "0900", Fallar ? null : "123456", "{}"));
    }
}

public class FirmaRedsysTests
{
    [Fact]
    public void Una_respuesta_con_la_firma_buena_se_acepta_y_si_la_cambian_no()
    {
        var redsys = new ClienteRedsys(Options.Create(new OpcionesRedsys { CodigoComercio = "999008881", Clave = TiendaTests.ClavePrueba }), new HttpClient());
        var (datos, firma) = TiendaTests.Firmar("26121400042", "0000");

        var buena = redsys.Comprobar("HMAC_SHA256_V1", datos, firma);
        var cambiada = redsys.Comprobar("HMAC_SHA256_V1", TiendaTests.Firmar("26121400042", "0190").Datos, firma);

        Assert.NotNull(buena);
        Assert.True(buena.Autorizada);
        Assert.Equal("26121400042", buena.Orden);
        Assert.Null(cambiada);
        Assert.Null(redsys.Comprobar("HMAC_SHA256_V1", datos, "firma-inventada"));
    }

    [Fact]
    public void El_formulario_lleva_el_importe_en_centimos_y_una_firma_que_se_puede_comprobar()
    {
        var redsys = new ClienteRedsys(Options.Create(new OpcionesRedsys { CodigoComercio = "999008881", Clave = TiendaTests.ClavePrueba }), new HttpClient());

        var f = redsys.FormularioPago("26121400042", 35.57m, "Pedido 1", "http://localhost:4200/pedido/resultado");
        var json = JsonSerializer.Deserialize<Dictionary<string, string>>(Convert.FromBase64String(f.Ds_MerchantParameters))!;

        Assert.Equal("3557", json["DS_MERCHANT_AMOUNT"]);
        Assert.Equal("26121400042", json["DS_MERCHANT_ORDER"]);
        Assert.Equal(TiendaTests.Hmac("26121400042", f.Ds_MerchantParameters), f.Ds_Signature);
    }

    [Fact]
    public void Sin_claves_se_paga_en_la_pasarela_simulada_y_su_respuesta_se_comprueba_igual()
    {
        var redsys = new ClienteRedsys(Options.Create(new OpcionesRedsys()), new HttpClient());

        var f = redsys.FormularioPago("26121400042", 10m, "Pedido 1", "http://localhost:4200/pedido/resultado");
        var peticion = redsys.LeerPeticion(f.Ds_SignatureVersion, f.Ds_MerchantParameters, f.Ds_Signature);
        var (datos, firma) = redsys.RespuestaSimulada(peticion!, "0000", "123456");
        var respuesta = redsys.Comprobar("HMAC_SHA256_V1", datos, firma);

        Assert.True(redsys.Simulado);
        Assert.Equal("/api/tienda/redsys/simulador", f.Url);
        Assert.Null(redsys.LeerPeticion(f.Ds_SignatureVersion, f.Ds_MerchantParameters, "firma-inventada"));
        Assert.True(respuesta!.Autorizada);
        Assert.False(redsys.Comprobar("HMAC_SHA256_V1", redsys.RespuestaSimulada(peticion!, "0190", null).Datos, firma) is not null);
    }

    [Theory]
    [InlineData("4111111111111111", "08/29", "123", null)]
    [InlineData("4111111111111112", "08/29", "123", "número")]
    [InlineData("4111111111111111", "13/29", "123", "MM/AA")]
    [InlineData("4111111111111111", "11/26", "123", "caducada")]
    [InlineData("4111111111111111", "12/26", "12", "CVV")]
    [InlineData("4111111111111111", "12/29", "1234", "CVV")]
    [InlineData("4111111111111111", "12/29", "1a3", "CVV")]
    [InlineData("4111111111111111", "8/29", "123", "MM/AA")]
    [InlineData("4111111111111111", "0829", "123", "MM/AA")]
    public void La_pasarela_simulada_comprueba_la_tarjeta(string tarjeta, string caducidad, string cvv, string? error)
    {
        var r = AmaSon.Api.Controllers.RedsysSimuladoController.ErrorTarjeta(tarjeta, caducidad, cvv, new DateTime(2026, 12, 16));
        if (error is null) Assert.Null(r); else Assert.Contains(error, r);
    }
}

public class TiendaTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    /// <summary>Clave de 24 bytes solo para las pruebas (la de verdad va en user-secrets).</summary>
    public const string ClavePrueba = "MDEyMzQ1Njc4OWFiY2RlZmdoaWprbG1u";

    /// <summary>Firma calculada aquí aparte, sin el código de la aplicación, como la calcularía REDSYS.</summary>
    public static string Hmac(string orden, string datos)
    {
        var bloque = new byte[(orden.Length + 7) / 8 * 8];
        Encoding.ASCII.GetBytes(orden, bloque);
        using var tdes = TripleDES.Create();
        tdes.Key = Convert.FromBase64String(ClavePrueba);
        var clave = tdes.EncryptCbc(bloque, new byte[8], PaddingMode.None);
        return Convert.ToBase64String(HMACSHA256.HashData(clave, Encoding.UTF8.GetBytes(datos)));
    }

    public static (string Datos, string Firma) Firmar(string orden, string respuesta)
    {
        var datos = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["Ds_Order"] = orden, ["Ds_Response"] = respuesta, ["Ds_AuthorisationCode"] = "654321", ["Ds_Amount"] = "100",
        })));
        // REDSYS firma sus respuestas en Base64 "URL"
        return (datos, Hmac(orden, datos).Replace('+', '-').Replace('/', '_'));
    }

    [FactBd]
    public async Task El_catalogo_solo_tiene_productos_propios_con_el_precio_con_iva()
    {
        var pagina = await api.CreateClient().GetFromJsonAsync<PaginaProductos>("/api/tienda/productos?orden=precio_asc");
        var ajenos = await api.CreateClient().GetAsync("/api/tienda/productos/8");
        var etiquetas = await api.CreateClient().GetFromJsonAsync<FichaProducto>("/api/tienda/productos/6");
        var categorias = await api.CreateClient().GetFromJsonAsync<List<CategoriaTienda>>("/api/tienda/categorias");

        Assert.NotNull(pagina);
        Assert.Equal(7, categorias!.Sum(c => c.Productos));
        Assert.All(categorias, c => Assert.StartsWith("/", c.ImagenUrl));   // la foto de uno de sus productos, para la portada
        Assert.All(pagina.Productos, p => Assert.InRange(p.Id, 1, 7));
        Assert.Equal(1.09m, pagina.Productos[0].PrecioConIva);   // sobre acolchado: 0,90 + 21 %
        Assert.Equal(HttpStatusCode.NotFound, ajenos.StatusCode);
        Assert.Equal("agotado", etiquetas!.Producto.Disponibilidad);
    }

    [FactBd]
    public async Task El_carrito_sin_sesion_lo_calcula_la_api()
    {
        var r = await api.CreateClient().PostAsJsonAsync("/api/tienda/carrito/calcular", new PeticionCarrito(
            [new LineaPedida(1, 2), new LineaPedida(6, 1), new LineaPedida(8, 1)], "punto_recogida"));
        var c = await r.Content.ReadFromJsonAsync<CarritoVista>();

        Assert.NotNull(c);
        Assert.Equal(2, c.Lineas.Count(l => l.Aviso is not null));   // agotado y no se vende
        Assert.False(c.SePuedeComprar);
        // Lo seleccionado que se puede comprar: 2 cajas (3,00 €) más 2,95 € de envío al punto, con su IVA
        Assert.Equal(new Importes(3.00m, 2.95m, 0.63m + 0.62m, 3.00m + 2.95m + 1.25m), c.Importes);
    }

    [FactBd]
    public async Task Un_pedido_con_tarjeta_guarda_la_entrega_y_queda_pagado_al_volver_de_redsys()
    {
        using var ambito = api.Services.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
        var carrito = ambito.ServiceProvider.GetRequiredService<ServicioCarrito>();
        var pedidos = ambito.ServiceProvider.GetRequiredService<ServicioPedidos>();
        await using var t = await bd.Database.BeginTransactionAsync();
        await bd.LineaCarrito.ExecuteDeleteAsync();   // los datos de prueba ya traen carritos
        const int lucia = 11;
        await carrito.CambiarAsync(lucia, new LineaPedida(5, 1), null);
        await carrito.CambiarAsync(lucia, new LineaPedida(4, 2, Seleccionado: false), null);

        var creado = await pedidos.CrearAsync(lucia, new PeticionPedido("punto_recogida", null, null, 16, null, null, "tarjeta", null, null));

        var pedido = await bd.Pedido.AsNoTracking().Include(p => p.Pago).ThenInclude(p => p.TransaccionRedsys).SingleAsync(p => p.IdPedido == creado.IdPedido);
        var paquete = await bd.Paquete.AsNoTracking().SingleAsync(p => p.IdPedido == creado.IdPedido);
        var queda = await carrito.VerAsync(lucia, null);
        Assert.Equal("pendiente", pedido.Estado);
        Assert.Equal(24.90m + 2.95m + 5.23m + 0.62m, pedido.Total);
        Assert.Equal(("punto_recogida", 16, "en_preparacion"), (paquete.TipoEntrega, paquete.IdPunto, paquete.Estado));
        Assert.Equal([4], queda.Lineas.Select(l => l.IdProducto));   // lo no seleccionado sigue en el carrito
        var orden = pedido.Pago.Single().TransaccionRedsys.Single().DsOrder;
        Assert.NotNull(creado.Pago);
        Assert.Matches("^[0-9]{11}$", orden);

        var (datos, firma) = Firmar(orden, "0000");
        var resultado = await pedidos.RegistrarRespuestaAsync("HMAC_SHA256_V1", datos, firma);
        var otraVez = await pedidos.RegistrarRespuestaAsync("HMAC_SHA256_V1", Firmar(orden, "0190").Datos, Firmar(orden, "0190").Firma);
        var falsa = await Assert.ThrowsAsync<ExcepcionNegocio>(() => pedidos.RegistrarRespuestaAsync("HMAC_SHA256_V1", datos, "inventada"));

        Assert.True(resultado.Autorizado);
        Assert.True(otraVez.Autorizado);   // la segunda respuesta no cambia lo ya registrado
        Assert.Equal(400, falsa.Estado);
        Assert.Equal("pagado", (await bd.Pago.AsNoTracking().SingleAsync(p => p.IdPedido == creado.IdPedido)).Estado);
    }

    [FactBd]
    public async Task Las_formas_especiales_solo_con_autorizacion_y_los_plazos_suman_el_total()
    {
        using var ambito = api.Services.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
        var carrito = ambito.ServiceProvider.GetRequiredService<ServicioCarrito>();
        var pedidos = ambito.ServiceProvider.GetRequiredService<ServicioPedidos>();
        await using var t = await bd.Database.BeginTransactionAsync();
        await bd.LineaCarrito.ExecuteDeleteAsync();   // los datos de prueba ya traen carritos
        const int lucia = 11, sofia = 13;
        await carrito.CambiarAsync(lucia, new LineaPedida(7, 1), null);
        await carrito.CambiarAsync(sofia, new LineaPedida(7, 1), null);
        var direccion = new DireccionNueva("Calle Mayor 1", "Madrid", "28013", null);

        var sinPermiso = await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
            pedidos.CrearAsync(lucia, new PeticionPedido("domicilio", null, direccion, null, null, null, "plazos", 3, null)));
        var creado = await pedidos.CrearAsync(sofia, new PeticionPedido("domicilio", null, direccion, null, null, null, "plazos", 3, null));

        var pedido = await bd.Pedido.AsNoTracking().Include(p => p.Pago).SingleAsync(p => p.IdPedido == creado.IdPedido);
        Assert.Equal(403, sinPermiso.Estado);
        Assert.Equal(3, pedido.Pago.Count);
        Assert.Equal(pedido.Total, pedido.Pago.Sum(p => p.Importe));
        Assert.Equal([1, 2, 3], pedido.Pago.OrderBy(p => p.NumeroPlazo).Select(p => (int)p.NumeroPlazo!.Value));
        Assert.NotNull(creado.Pago);   // el primer plazo se paga ahora
    }

    [FactBd]
    public async Task Al_cancelar_se_devuelve_lo_pagado_y_se_cancela_el_paquete()
    {
        using var ambito = api.Services.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
        var carrito = ambito.ServiceProvider.GetRequiredService<ServicioCarrito>();
        var pedidos = ambito.ServiceProvider.GetRequiredService<ServicioPedidos>();
        var redsys = (RedsysFalso)ambito.ServiceProvider.GetRequiredService<ClienteRedsys>();
        await using var t = await bd.Database.BeginTransactionAsync();
        await bd.LineaCarrito.ExecuteDeleteAsync();   // los datos de prueba ya traen carritos
        const int lucia = 11;
        await carrito.CambiarAsync(lucia, new LineaPedida(3, 4), null);
        var creado = await pedidos.CrearAsync(lucia, new PeticionPedido("punto_recogida", null, null, 17, null, null, "tarjeta", null, null));
        var orden = await bd.TransaccionRedsys.Where(x => x.IdPagoNavigation.IdPedido == creado.IdPedido).Select(x => x.DsOrder).SingleAsync();
        var (datos, firma) = Firmar(orden, "0000");
        await pedidos.RegistrarRespuestaAsync("HMAC_SHA256_V1", datos, firma);
        bd.ChangeTracker.Clear();

        await pedidos.CancelarAsync(lucia, creado.IdPedido);
        var yaPreparado = await Assert.ThrowsAsync<ExcepcionNegocio>(() => pedidos.CancelarAsync(lucia, 2));

        bd.ChangeTracker.Clear();
        var pedido = await bd.Pedido.Include(p => p.Pago).SingleAsync(p => p.IdPedido == creado.IdPedido);
        Assert.Equal("cancelado", pedido.Estado);
        Assert.Equal("reembolsado", pedido.Pago.Single().Estado);
        Assert.Equal("cancelado", (await bd.Paquete.SingleAsync(p => p.IdPedido == creado.IdPedido)).Estado);
        Assert.Contains((orden, pedido.Total), redsys.Devoluciones);
        Assert.Equal(404, yaPreparado.Estado);   // el pedido 2 es de otro cliente: ni se ve
    }

    [FactBd]
    public async Task Solo_valora_quien_ha_recibido_el_producto()
    {
        using var ambito = api.Services.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
        var catalogo = ambito.ServiceProvider.GetRequiredService<ServicioCatalogo>();
        await using var t = await bd.Database.BeginTransactionAsync();
        await bd.LineaCarrito.ExecuteDeleteAsync();   // los datos de prueba ya traen carritos

        var sinRecibir = await Assert.ThrowsAsync<ExcepcionNegocio>(() => catalogo.ValorarAsync(11, 7, new PeticionResena(5, "Muy bien")));
        await catalogo.ValorarAsync(11, 5, new PeticionResena(4, "Funciona bien."));

        Assert.Equal(403, sinRecibir.Estado);
        Assert.Equal(4, (await bd.Resena.SingleAsync(r => r.IdCliente == 1 && r.IdProducto == 5)).Puntuacion);
    }
}

public class TextosBdTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    /// <summary>La misma consulta que usa la API para pasar a texto la clave de un error de trigger (v10).</summary>
    [FactBd]
    public async Task La_clave_de_un_error_de_trigger_se_lee_en_espanol()
    {
        await using var bd = api.Bd();
        int? sinUsuario = null;
        var texto = await bd.Database
            .SqlQuery<string>($"SELECT fn_texto({"error.stock.insuficiente"}, fn_idioma_usuario({sinUsuario})) AS Value")
            .FirstAsync();

        Assert.Equal("No hay stock suficiente de este producto", texto);
    }
}
