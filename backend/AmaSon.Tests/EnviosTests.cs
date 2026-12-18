using AmaSon.Aplicacion.Colaboradores;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

/// <summary>Envíos que contrata un cliente y su recogida a domicilio. Con los triggers de verdad, en una transacción que no se confirma.</summary>
public class EnviosTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    private const int Lucia = 11, Pedro = 7, Elena = 6;
    private static DateOnly Hoy => DateOnly.FromDateTime(DateTime.Today);

    private static PeticionEnvio Regalo(int? tarifa = 3, decimal? peso = 1.5m, DateOnly? dia = null, string? franja = null, string contenido = "regalo") => new(
        contenido, tarifa, peso, new("Lucía Fernández", "600111222", "Calle de Alcalá 120", "Madrid", "28009"),
        new("Marta Ruiz", "611222333", "Calle de Serrano 50", "Madrid", "28001"), "marta@example.com", dia, franja);

    private static async Task PagarAsync(ServicioPedidos pedidos, AmasonContext bd, int idPedido, string respuesta = "0000")
    {
        var orden = await bd.TransaccionRedsys.Where(t => t.IdPagoNavigation.IdPedido == idPedido).OrderByDescending(t => t.IdTransaccionRedsys).Select(t => t.DsOrder).FirstAsync();
        var (datos, firma) = TiendaTests.Firmar(orden, respuesta);
        var r = await pedidos.RegistrarRespuestaAsync("HMAC_SHA256_V1", datos, firma);
        Assert.Equal(respuesta == "0000", r.Autorizado);
        Assert.Equal(respuesta == "0000", r.Seguimiento is not null);
        bd.ChangeTracker.Clear();
    }

    [FactBd]
    public async Task El_precio_sale_de_la_tarifa_y_los_datos_se_comprueban()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var envios = s.GetRequiredService<ServicioEnvios>();
        async Task Falla(string mensaje, PeticionEnvio p) =>
            Assert.Contains(mensaje, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => envios.CrearAsync(Lucia, p))).Message);

        await Falla("hasta 2 kg", Regalo(peso: 2.5m));
        await Falla("tamaño", Regalo(tarifa: 1));                       // la de una carta, para un regalo
        await Falla("tamaño", Regalo(tarifa: 7, contenido: "carta"));   // no está activa
        await Falla("entre mañana", Regalo(dia: Hoy, franja: "manana"));
        await Falla("entre mañana", Regalo(dia: Hoy.AddDays(15), franja: "manana"));
        await Falla("franja", Regalo(dia: Hoy.AddDays(1)));
        await Falla("teléfono de quien lo recibe", Regalo() with { Destino = new("Marta", null, "Calle 1", "Madrid", "28001") });
        await Falla("código postal de quien lo envía", Regalo() with { Origen = new("Lucía", "600111222", "Calle 1", "Madrid", "99999") });

        var opciones = await envios.OpcionesAsync(Lucia);
        Assert.DoesNotContain(opciones.Tarifas, t => t.Id == 7);
        Assert.Equal((0m, 21m, Hoy.AddDays(1)), (opciones.CosteRecogida, opciones.IvaPorcentaje, opciones.RecogidaDesde));

        await bd.Configuracion.Where(c => c.Clave == "coste_recogida").ExecuteUpdateAsync(c => c.SetProperty(x => x.Valor, "2.00"));
        var conRecogida = await envios.CrearAsync(Lucia, Regalo(dia: Hoy.AddDays(1), franja: "tarde"));
        var sin = await envios.CrearAsync(Lucia, Regalo());
        bd.ChangeTracker.Clear();
        async Task<decimal> Total(int id) => (await bd.Pedido.AsNoTracking().SingleAsync(p => p.IdPedido == id)).Total;
        Assert.Equal(7.87m, await Total(conRecogida.IdPedido));   // (4,50 + 2) + 21 %
        Assert.Equal(5.45m, await Total(sin.IdPedido));
        Assert.NotNull(sin.Pago);
    }

    [FactBd]
    public async Task Al_pagarlo_entra_en_la_ruta_de_su_dia_y_el_repartidor_pasa_a_recogerlo()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var envios = s.GetRequiredService<ServicioEnvios>();
        var pedidos = s.GetRequiredService<ServicioPedidos>();
        var rutas = s.GetRequiredService<ServicioRutas>();
        var manana = Hoy.AddDays(1);
        var pasado = Hoy.AddDays(2);
        async Task<PendientePlan?> SinRuta(DateOnly dia, int idPaquete)
        {
            bd.ChangeTracker.Clear();
            return (await rutas.PlanificacionAsync(dia)).SinRuta.SingleOrDefault(p => p.Tipo == "paquete" && p.Id == idPaquete);
        }

        var idPedido = (await envios.CrearAsync(Lucia, Regalo(dia: pasado, franja: "tarde"))).IdPedido;
        var paquete = await bd.Paquete.AsNoTracking().SingleAsync(p => p.IdPedido == idPedido);
        Assert.Null(await SinRuta(pasado, paquete.IdPaquete));   // sin pagar, no
        await PagarAsync(pedidos, bd, idPedido, "0190");
        Assert.Null(await SinRuta(pasado, paquete.IdPaquete));
        await pedidos.PagarAsync(Lucia, idPedido);
        await PagarAsync(pedidos, bd, idPedido);
        Assert.Equal("en_curso", await bd.Pedido.Where(p => p.IdPedido == idPedido).Select(p => p.Estado).SingleAsync());
        Assert.Null(await SinRuta(manana, paquete.IdPaquete));   // antes de su día, tampoco
        var pendiente = (await SinRuta(pasado, paquete.IdPaquete))!;
        Assert.Equal(("Calle de Alcalá 120, Madrid, 28009", pasado, "tarde", false), (pendiente.Origen, pendiente.FechaRecogida, pendiente.Franja, pendiente.LoTrae));

        // Lo que el cliente lleva al almacén no tiene recogida
        var otro = (await envios.CrearAsync(Lucia, Regalo())).IdPedido;
        await PagarAsync(pedidos, bd, otro);
        var idOtro = await bd.Paquete.Where(p => p.IdPedido == otro).Select(p => p.IdPaquete).SingleAsync();
        var traido = (await SinRuta(manana, idOtro))!;
        Assert.Equal((null, true), (traido.Origen, traido.LoTrae));

        await rutas.ProponerAsync(pasado);
        bd.ChangeTracker.Clear();
        var ruta = (await rutas.PlanificacionAsync(pasado)).Rutas.Single(r => r.Paradas.Any(p => p.Tipo == TipoParada.Recogida));
        var recogida = ruta.Paradas.Single(p => p.Tipo == TipoParada.Recogida);
        var entrega = ruta.Paradas.Single(p => p.Tipo == TipoParada.Paquete && p.Id == paquete.IdPaquete);
        Assert.Equal(("Lucía Fernández", "tarde"), (recogida.Destinatario, recogida.Franja));
        Assert.True(recogida.Orden < entrega.Orden);
        Assert.True(entrega.HoraEstimada > ServicioEnvios.Franjas["tarde"].Desde, $"Se entregaría a las {entrega.HoraEstimada}, antes de recogerlo");
        Assert.DoesNotContain(ruta.Paradas, p => p.Id == idOtro && p.Tipo == TipoParada.Recogida);

        // El repartidor la ve, pero ese día no encuentra a nadie: al terminar vuelve a quedar sin ruta
        await bd.Ruta.Where(r => r.Fecha == Hoy).ExecuteUpdateAsync(r => r.SetProperty(x => x.Fecha, Hoy.AddDays(-30)));
        await bd.Vehiculo.Where(v => v.Estado == "en_ruta").ExecuteUpdateAsync(v => v.SetProperty(x => x.Estado, "disponible"));
        await bd.Ruta.Where(r => r.IdRuta == ruta.Id).ExecuteUpdateAsync(r => r.SetProperty(x => x.Fecha, Hoy).SetProperty(x => x.IdRepartidor, Pedro).SetProperty(x => x.RevisadaPor, Elena));
        bd.ChangeTracker.Clear();
        var reparto = s.GetRequiredService<ServicioReparto>();
        await reparto.EmpezarAsync(ruta.Id, Pedro);
        bd.ChangeTracker.Clear();
        var parada = (await reparto.HoyAsync(Pedro)).Ruta!.Paradas.Single(p => p.Tipo == TipoParada.Recogida);
        Assert.Equal(("Lucía Fernández", "600111222", "tarde", "pendiente"), (parada.Destinatario, parada.Telefono, parada.Franja, parada.Estado));
        await reparto.TerminarAsync(ruta.Id, Pedro);
        Assert.NotNull(await SinRuta(pasado, paquete.IdPaquete));
    }

    [FactBd]
    public async Task Una_empresa_contrata_un_envio_y_lo_sigue_en_sus_novedades()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        const int ModaSur = 14, LibrosNorte = 15;
        var antes = DateTime.Now.AddSeconds(-2);
        var idPedido = (await s.GetRequiredService<ServicioEnvios>().CrearAsync(ModaSur, Regalo(contenido: "otro", dia: Hoy.AddDays(1), franja: "manana"))).IdPedido;
        var numero = await bd.Paquete.Where(p => p.IdPedido == idPedido).Select(p => p.NumeroSeguimiento).SingleAsync();

        var empresa = s.GetRequiredService<ServicioEmpresa>();
        Assert.Contains((await empresa.NovedadesAsync(ModaSur, antes)).Cambios, c => c.NumeroSeguimiento == numero && c.IdPedido == idPedido);
        Assert.DoesNotContain((await empresa.NovedadesAsync(LibrosNorte, antes)).Cambios, c => c.NumeroSeguimiento == numero);
    }

    [FactBd]
    public async Task Una_empresa_con_cobro_acumulado_lo_carga_a_su_cuenta_y_puede_adelantarlo_con_tarjeta()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        const int ModaSur = 14, LibrosNorte = 15;   // acumulado el día 5; inmediato
        var envios = s.GetRequiredService<ServicioEnvios>();
        var pedidos = s.GetRequiredService<ServicioPedidos>();
        var empresa = s.GetRequiredService<ServicioEmpresa>();
        Assert.Null((await envios.OpcionesAsync(LibrosNorte)).CobroACuenta);
        foreach (var otro in new[] { LibrosNorte, Lucia })
            Assert.Equal(403, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => envios.CrearAsync(otro, Regalo() with { ACuenta = true }))).Estado);

        var cobro = (await envios.OpcionesAsync(ModaSur)).CobroACuenta!.Value;
        Assert.True(cobro > Hoy && cobro.Day == 5);
        var antes = (await empresa.FacturasAsync(ModaSur)).Pendiente;
        var creado = await envios.CrearAsync(ModaSur, Regalo() with { ACuenta = true });
        bd.ChangeTracker.Clear();
        async Task<(string, string, DateOnly?)> Pago() => await bd.Pago.AsNoTracking().Where(p => p.IdPedido == creado.IdPedido)
            .Select(p => new ValueTuple<string, string, DateOnly?>(p.Metodo, p.Estado, p.FechaPrevista)).SingleAsync();
        Assert.Null(creado.Pago);
        Assert.Equal(("transferencia", "pendiente", cobro), await Pago());
        Assert.Equal("en_curso", await bd.Pedido.Where(p => p.IdPedido == creado.IdPedido).Select(p => p.Estado).SingleAsync());   // ya entra en el reparto
        Assert.Equal(antes + 5.45m, (await empresa.FacturasAsync(ModaSur)).Pendiente);

        async Task<int> Avisos() => await bd.Alerta.CountAsync(a => a.Mensaje.StartsWith($"Pedido {creado.IdPedido}:"));
        Assert.Equal(1, await Avisos());
        await pedidos.PagarAsync(ModaSur, creado.IdPedido);
        await PagarAsync(pedidos, bd, creado.IdPedido, "0190");
        Assert.Equal(("transferencia", "pendiente", cobro), await Pago());   // el banco no acepta la tarjeta: sigue a cuenta
        await pedidos.PagarAsync(ModaSur, creado.IdPedido);
        await PagarAsync(pedidos, bd, creado.IdPedido);
        Assert.Equal(("tarjeta", "pagado", cobro), await Pago());
        Assert.Equal(antes, (await empresa.FacturasAsync(ModaSur)).Pendiente);
        Assert.Equal(1, await Avisos());   // a logística no se le avisa dos veces
    }

    [FactBd]
    public async Task Las_recogidas_de_la_manana_van_primero_y_las_de_la_tarde_al_final()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var envios = s.GetRequiredService<ServicioEnvios>();
        var pedidos = s.GetRequiredService<ServicioPedidos>();
        var manana = Hoy.AddDays(1);
        await bd.Vehiculo.ExecuteUpdateAsync(v => v.SetProperty(x => x.CapacidadKg, 900m));
        foreach (var franja in new[] { "tarde", "manana" })
            await PagarAsync(pedidos, bd, (await envios.CrearAsync(Lucia, Regalo(dia: manana, franja: franja))).IdPedido);
        await s.GetRequiredService<ServicioRutas>().ProponerAsync(manana);
        bd.ChangeTracker.Clear();
        var plan = await s.GetRequiredService<ServicioRutas>().PlanificacionAsync(manana);
        Assert.Equal(2, plan.Rutas.Sum(r => r.Paradas.Count(p => p.Tipo == TipoParada.Recogida)));
        foreach (var r in plan.Rutas)
        {
            if (r.Paradas.Any(p => p.Franja == "manana")) Assert.Equal("manana", r.Paradas[0].Franja);
            var tarde = r.Paradas.FindIndex(p => p.Franja == "tarde");
            if (tarde >= 0) Assert.Single(r.Paradas.Skip(tarde + 1));   // solo queda entregar ese mismo paquete
        }
    }
}
