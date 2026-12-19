using System.Net;
using System.Net.Http.Json;
using AmaSon.Aplicacion.Colaboradores;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Marketplace;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Pagos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text;
using System.Text.RegularExpressions;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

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

    private Task<HttpResponseMessage> PedirAsync(int pedido, string? motivo = "No es lo que esperaba", int? paquete = null, int? dentroDe = null, string? franja = null) =>
        api.ClienteDe(ApiEnMemoria.UsuarioCliente).PostAsJsonAsync($"/api/tienda/pedidos/{pedido}/devolucion", new PeticionDevolucion(Numero(paquete ?? pedido), motivo,
            dentroDe is { } dias ? DateOnly.FromDateTime(DateTime.Today).AddDays(dias) : null, franja));

    private async Task<PaqueteVista> PaqueteAsync(int pedido) =>
        Assert.Single((await api.ClienteDe(ApiEnMemoria.UsuarioCliente).GetFromJsonAsync<PedidoDetalle>($"/api/tienda/pedidos/{pedido}"))!.Paquetes);

    private T Servicio<T>() where T : notnull => api.Services.CreateScope().ServiceProvider.GetRequiredService<T>();

    [Fact]
    public async Task Lo_recibido_en_casa_se_pide_y_el_repartidor_lo_recoge_con_el_mismo_qr()
    {
        Assert.Equal(("domicilio", "QR-50"), ((await PaqueteAsync(EnCasa)).Devolver, (await PaqueteAsync(EnCasa)).CodigoQr));

        Assert.Equal(HttpStatusCode.Created, (await PedirAsync(EnCasa, dentroDe: 2, franja: "tarde")).StatusCode);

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
        Assert.Equal(HttpStatusCode.Conflict, (await PedirAsync(EnPunto, dentroDe: 2, franja: "tarde")).StatusCode);   // en casa no: el paquete no lleva su dirección
        Assert.Equal(HttpStatusCode.Created, (await PedirAsync(EnPunto)).StatusCode);

        // Ya dijo por qué al pedirla: el punto no tiene que volver a escribirlo
        await Servicio<ServicioPunto>().RecibirDevolucionAsync(ApiEnMemoria.UsuarioPunto, new("QR-51", null));

        Assert.Equal(("pendiente", "Punto"), ((await PaqueteAsync(EnPunto)).Devolucion!.Estado, (await PaqueteAsync(EnPunto)).Devolucion!.Punto));
    }

    [Theory]
    [InlineData(0, "tarde")]    // hoy ya no da tiempo
    [InlineData(15, "tarde")]
    [InlineData(2, null)]
    [InlineData(2, "noche")]
    public async Task La_recogida_en_casa_necesita_un_dia_y_una_franja_validos(int dentroDe, string? franja)
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await PedirAsync(EnCasa, dentroDe: dentroDe, franja: franja)).StatusCode);
        using var bd = api.Bd();
        Assert.False(await bd.Devolucion.AnyAsync());
    }

    [Fact]
    public async Task La_etiqueta_es_un_pdf_solo_para_quien_la_pidio_y_mientras_no_haya_vuelto()
    {
        await PedirAsync(EnCasa, dentroDe: 2, franja: "manana");
        var url = $"/api/tienda/pedidos/{EnCasa}/devolucion/{Numero(EnCasa)}/etiqueta";

        var suya = await api.ClienteDe(ApiEnMemoria.UsuarioCliente).GetAsync(url);
        Assert.Equal("application/pdf", suya.Content.Headers.ContentType!.MediaType);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(await suya.Content.ReadAsByteArrayAsync(), 0, 4));
        Assert.Equal(HttpStatusCode.NotFound, (await api.ClienteDe(ApiEnMemoria.UsuarioEmpleado).GetAsync(url)).StatusCode);

        using (var bd = api.Bd())
        {
            (await bd.Devolucion.SingleAsync()).Estado = "recibida";
            await bd.SaveChangesAsync();
        }
        Assert.Equal(HttpStatusCode.Conflict, (await api.ClienteDe(ApiEnMemoria.UsuarioCliente).GetAsync(url)).StatusCode);
    }

    [Fact]
    public void El_qr_de_la_etiqueta_se_lee_y_es_el_del_paquete()
    {
        var codigo = Guid.NewGuid().ToString();
        var svg = EtiquetaDevolucionPdf.QrSvg(codigo);
        // Se dibuja como lo vería una cámara: 8 puntos por cuadrado, con su margen blanco alrededor
        const int escala = 8, margen = 4;
        var lado = int.Parse(Regex.Match(svg, @"viewBox=""0 0 (\d+)").Groups[1].Value);
        var ancho = (lado + 2 * margen) * escala;
        var puntos = Enumerable.Repeat((byte)255, ancho * ancho).ToArray();
        foreach (Match m in Regex.Matches(svg, @"M(\d+) (\d+)h1v1h-1z"))
            for (var y = 0; y < escala; y++)
                for (var x = 0; x < escala; x++)
                    puntos[((int.Parse(m.Groups[2].Value) + margen) * escala + y) * ancho + (int.Parse(m.Groups[1].Value) + margen) * escala + x] = 0;

        var imagen = new BinaryBitmap(new HybridBinarizer(new RGBLuminanceSource(puntos, ancho, ancho, RGBLuminanceSource.BitmapFormat.Gray8)));
        Assert.Equal(codigo, new QRCodeReader().decode(imagen)?.Text);
    }

    [Fact]
    public async Task Solo_logistica_ve_las_devoluciones_y_las_reembolsa()
    {
        foreach (var quien in new[] { ApiEnMemoria.UsuarioCliente, ApiEnMemoria.UsuarioPunto })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await api.ClienteDe(quien).GetAsync("/api/logistica/devoluciones")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await api.ClienteDe(quien).PostAsync("/api/logistica/devoluciones/1/verificar", null)).StatusCode);
        }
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

/// <summary>El reembolso, con la base de datos de verdad (sus triggers también mandan) y un REDSYS falso.</summary>
public class ReembolsosTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    private const int Lucia = 11, Sofia = 13, ModaSur = 14, Laura = 2, Carlos = 3, Elena = 6, Punto = 17;

    /// <summary>Un pedido ya entregado en casa, pagado como se diga.</summary>
    private static async Task<int> EntregadoAsync(IServiceProvider s, int cliente, string pago, int? plazos, params (int Producto, int Cantidad)[] lineas)
    {
        var bd = s.GetRequiredService<AmasonContext>();
        var pedidos = s.GetRequiredService<ServicioPedidos>();
        await bd.LineaCarrito.ExecuteDeleteAsync();   // los datos de prueba ya traen carritos
        foreach (var (producto, cantidad) in lineas) await s.GetRequiredService<ServicioCarrito>().CambiarAsync(cliente, new(producto, cantidad), "domicilio");
        var id = (await pedidos.CrearAsync(cliente, new("domicilio", null, new("Calle Mayor 1", "Madrid", "28013", null), null, "Cliente", "600111222", pago, plazos, null))).IdPedido;
        if (await bd.TransaccionRedsys.Where(x => x.IdPagoNavigation.IdPedido == id).Select(x => x.DsOrder).FirstOrDefaultAsync() is { } orden)
        {
            var (datos, firma) = TiendaTests.Firmar(orden, "0000");
            await pedidos.RegistrarRespuestaAsync("HMAC_SHA256_V1", datos, firma);
        }
        bd.ChangeTracker.Clear();
        await s.GetRequiredService<ServicioPedidosAdmin>().ConfirmarAsync(Carlos, id);
        await bd.Paquete.Where(p => p.IdPedido == id).ExecuteUpdateAsync(p => p.SetProperty(x => x.DniReceptor, "12345678Z").SetProperty(x => x.FirmaUrl, "firmas/prueba.png"));
        foreach (var paquete in await bd.Paquete.Where(p => p.IdPedido == id).Select(p => p.IdPaquete).ToListAsync())
            foreach (var estado in new[] { "enviado", "en_reparto", "entregado" })
            {
                bd.EventoSeguimiento.Add(new EventoSeguimiento { IdPaquete = paquete, Fecha = DateTime.Now, Estado = estado, IdUsuario = Pedro, Origen = "manual" });
                await bd.SaveChangesAsync();
            }
        bd.ChangeTracker.Clear();
        return id;
    }

    private const int Pedro = 7;

    /// <summary>La pide el cliente, y ya ha vuelto al almacén.</summary>
    private static async Task<int> DevueltaAsync(IServiceProvider s, int cliente, int pedido, string numero)
    {
        var bd = s.GetRequiredService<AmasonContext>();
        var id = await s.GetRequiredService<ServicioPedidos>().SolicitarDevolucionAsync(cliente, pedido, new(numero, "No me vale", DateOnly.FromDateTime(DateTime.Today).AddDays(3), "tarde"));
        foreach (var estado in new[] { "recogida", "recibida" })
        {
            bd.ChangeTracker.Clear();
            (await bd.Devolucion.SingleAsync(d => d.IdDevolucion == id)).Estado = estado;
            await bd.SaveChangesAsync();
        }
        bd.ChangeTracker.Clear();
        return id;
    }

    private static Task<List<string>> NumerosAsync(AmasonContext bd, int pedido) =>
        bd.Paquete.Where(p => p.IdPedido == pedido).OrderBy(p => p.IdPaquete).Select(p => p.NumeroSeguimiento).ToListAsync();

    [FactBd]
    public async Task Pagado_con_tarjeta_vuelve_a_la_tarjeta_una_sola_vez()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        var redsys = (RedsysFalso)s.GetRequiredService<ClienteRedsys>();
        var devoluciones = s.GetRequiredService<ServicioDevoluciones>();
        await using var t = await bd.Database.BeginTransactionAsync();
        var pedido = await EntregadoAsync(s, Lucia, "tarjeta", null, (3, 2));
        var total = await bd.Pedido.Where(p => p.IdPedido == pedido).Select(p => p.Total).SingleAsync();
        var stock = await bd.Producto.Where(p => p.IdProducto == 3).Select(p => p.Stock).SingleAsync();
        var numero = Assert.Single(await NumerosAsync(bd, pedido));

        // Antes de su día no entra en ninguna ruta; ese día, con su franja
        var id = await s.GetRequiredService<ServicioPedidos>().SolicitarDevolucionAsync(Lucia, pedido, new(numero, "No me vale", DateOnly.FromDateTime(DateTime.Today).AddDays(3), "tarde"));
        bd.ChangeTracker.Clear();
        var rutas = s.GetRequiredService<ServicioRutas>();
        Assert.DoesNotContain((await rutas.PlanificacionAsync(DateOnly.FromDateTime(DateTime.Today).AddDays(2))).SinRuta, p => p.Numero == numero);
        Assert.Equal("tarde", (await rutas.PlanificacionAsync(DateOnly.FromDateTime(DateTime.Today).AddDays(3))).SinRuta.Single(p => p.Numero == numero).Franja);
        Assert.True(await bd.Alerta.AnyAsync(a => a.IdDepartamento != null && a.Mensaje!.Contains(numero) && a.Mensaje.StartsWith("Devolución")));

        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => devoluciones.VerificarAsync(Elena, id))).Estado);   // aún no ha llegado
        foreach (var estado in new[] { "recogida", "recibida" })
        {
            bd.ChangeTracker.Clear();
            (await bd.Devolucion.SingleAsync(d => d.IdDevolucion == id)).Estado = estado;
            await bd.SaveChangesAsync();
        }

        Assert.Equal(new Reembolso(total, 0, 0), await devoluciones.CalcularAsync(id));
        redsys.Fallar = true;
        bd.ChangeTracker.Clear();
        Assert.Equal(502, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => devoluciones.VerificarAsync(Elena, id))).Estado);
        redsys.Fallar = false;
        bd.ChangeTracker.Clear();
        Assert.Null((await bd.Devolucion.AsNoTracking().SingleAsync(d => d.IdDevolucion == id)).ReembolsadoPor);

        redsys.Devoluciones.Clear();
        Assert.Equal(new Reembolso(total, 0, 0), await devoluciones.VerificarAsync(Elena, id));
        bd.ChangeTracker.Clear();
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => devoluciones.VerificarAsync(Elena, id))).Estado);

        Assert.Equal(total, Assert.Single(redsys.Devoluciones).Importe);
        var d = await bd.Devolucion.AsNoTracking().SingleAsync(x => x.IdDevolucion == id);
        Assert.Equal(("reembolsada", total, Elena), (d.Estado, d.ImporteReembolso!.Value, d.ReembolsadoPor!.Value));
        Assert.Equal("reembolsado", (await bd.Pago.AsNoTracking().SingleAsync(p => p.IdPedido == pedido)).Estado);
        Assert.Equal(stock + 2, await bd.Producto.Where(p => p.IdProducto == 3).Select(p => p.Stock).SingleAsync());
        Assert.True(await bd.Alerta.AnyAsync(a => a.IdUsuario == Lucia && a.ClaveTexto == "alerta.devolucion_reembolsada"));
    }

    [FactBd]
    public async Task Pagado_en_efectivo_se_recoge_en_un_punto_con_el_codigo()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        var punto = s.GetRequiredService<ServicioPunto>();
        await using var t = await bd.Database.BeginTransactionAsync();
        var pedido = await EntregadoAsync(s, Lucia, "efectivo", null, (3, 1));
        var total = await bd.Pedido.Where(p => p.IdPedido == pedido).Select(p => p.Total).SingleAsync();
        var numero = Assert.Single(await NumerosAsync(bd, pedido));
        var id = await DevueltaAsync(s, Lucia, pedido, numero);

        Assert.Equal(new Reembolso(0, total, 0), await s.GetRequiredService<ServicioDevoluciones>().VerificarAsync(Elena, id));
        bd.ChangeTracker.Clear();
        var visto = Assert.Single((await s.GetRequiredService<ServicioPedidos>().DetalleAsync(Lucia, pedido)).Paquetes).Devolucion!;
        Assert.Equal(("recibida", total), (visto.Estado, visto.Efectivo!.Importe));
        Assert.NotNull(visto.Efectivo.Punto);

        var malo = visto.Efectivo.Codigo == "0000" ? "0001" : "0000";
        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => punto.ReembolsarAsync(Punto, new(numero, malo, true)))).Estado);
        Assert.Equal(total, (await punto.ReembolsarAsync(Punto, new(numero, visto.Efectivo.Codigo))).Importe);   // solo lo enseña
        bd.ChangeTracker.Clear();
        Assert.Equal("recibida", (await bd.Devolucion.AsNoTracking().SingleAsync(d => d.IdDevolucion == id)).Estado);
        await punto.ReembolsarAsync(Punto, new(numero, visto.Efectivo.Codigo, true));
        bd.ChangeTracker.Clear();
        Assert.Equal("reembolsada", (await bd.Devolucion.AsNoTracking().SingleAsync(d => d.IdDevolucion == id)).Estado);
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => punto.ReembolsarAsync(Punto, new(numero, visto.Efectivo.Codigo, true)))).Estado);
    }

    [FactBd]
    public async Task Con_dos_paquetes_cada_uno_devuelve_lo_suyo_y_el_ultimo_tambien_el_envio()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        var devoluciones = s.GetRequiredService<ServicioDevoluciones>();
        await using var t = await bd.Database.BeginTransactionAsync();
        var vendedores = s.GetRequiredService<ServicioVendedores>();
        await vendedores.SolicitarAsync(ModaSur, new("Ropa", "Calle del Almacén 5", "Madrid", "28045"));
        await vendedores.AprobarAsync(Assert.Single(await vendedores.ListarAsync("pendiente")).Id, Laura);
        var chaleco = await s.GetRequiredService<ServicioProductosVendedor>().CrearAsync(ModaSur, MarketplaceBdTests.Datos("Chaleco", 10, "vendedor"));
        bd.ChangeTracker.Clear();
        var pedido = await EntregadoAsync(s, Lucia, "tarjeta", null, (3, 1), (chaleco, 2));
        var total = await bd.Pedido.Where(p => p.IdPedido == pedido).Select(p => p.Total).SingleAsync();
        var linea = await bd.LineaPedido.AsNoTracking().Include(l => l.IdProductoNavigation).SingleAsync(l => l.IdPedido == pedido && l.IdProducto == chaleco);
        var numeros = await NumerosAsync(bd, pedido);

        var primera = await devoluciones.VerificarAsync(Elena, await DevueltaAsync(s, Lucia, pedido, numeros[1]));
        bd.ChangeTracker.Clear();
        Assert.Equal(new Reembolso(2 * ServicioCatalogo.ConIva(linea.PrecioUnitario, linea.IdProductoNavigation.IvaPorcentaje), 0, 0), primera);
        Assert.Equal("pagado", (await bd.Pago.AsNoTracking().SingleAsync(p => p.IdPedido == pedido)).Estado);   // queda parte sin devolver
        Assert.Equal(8, await bd.Producto.Where(p => p.IdProducto == chaleco).Select(p => p.Stock).SingleAsync());   // no ha vuelto a su almacén

        var segunda = await devoluciones.VerificarAsync(Elena, await DevueltaAsync(s, Lucia, pedido, numeros[0]));
        Assert.Equal(total, primera.Tarjeta + segunda.Tarjeta);
        Assert.Equal(0, segunda.Efectivo);
    }

    [FactBd]
    public async Task A_plazos_se_devuelve_lo_pagado_y_lo_que_falta_deja_de_cobrarse()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var t = await bd.Database.BeginTransactionAsync();
        var pedido = await EntregadoAsync(s, Sofia, "plazos", 3, (7, 1));
        var pagos = await bd.Pago.AsNoTracking().Where(p => p.IdPedido == pedido).ToListAsync();
        var pagado = pagos.Single(p => p.Estado == "pagado").Importe;
        var id = await DevueltaAsync(s, Sofia, pedido, Assert.Single(await NumerosAsync(bd, pedido)));

        var r = await s.GetRequiredService<ServicioDevoluciones>().VerificarAsync(Elena, id);
        bd.ChangeTracker.Clear();

        Assert.Equal(new Reembolso(pagado, 0, pagos.Sum(p => p.Importe) - pagado), r);
        Assert.Equal("reembolsado", Assert.Single(await bd.Pago.AsNoTracking().Where(p => p.IdPedido == pedido).ToListAsync()).Estado);
    }
}
