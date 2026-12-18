using System.Net;
using System.Net.Http.Json;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

/// <summary>Rutas del día y aplicación del repartidor. Lo que cambia datos va en una transacción que no se confirma.</summary>
public class RepartoTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    // PNG de 1x1 píxel
    private const string FirmaPng = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";
    private static DateOnly Hoy => DateOnly.FromDateTime(DateTime.Now);

    [FactBd]
    public async Task Lo_cercano_va_a_la_ruta_que_ya_pasa_por_alli_y_lo_que_volvio_sin_entregar_sale_primero()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var rutas = s.GetRequiredService<ServicioRutas>();
        var manana = Hoy.AddDays(1);
        await rutas.ProponerAsync(manana);
        bd.ChangeTracker.Clear();
        var ruta = (await rutas.PlanificacionAsync(manana)).Rutas.First(r => r.Paradas.Count(p => p.Tipo == TipoParada.Paquete) > 0);
        await rutas.RevisarAsync(ruta.Id, 6);
        var vecino = ruta.Paradas.First(p => p.Tipo == TipoParada.Paquete);

        // Un paquete de una ruta ya terminada que volvió al almacén, con la dirección de al lado
        var vuelto = await bd.Paquete.AsNoTracking().FirstAsync(p => p.IdRuta != null && p.IdRuta != ruta.Id && p.Estado == "en_reparto");
        await bd.Ruta.Where(r => r.IdRuta == vuelto.IdRuta).ExecuteUpdateAsync(r => r.SetProperty(x => x.Estado, "finalizada").SetProperty(x => x.Fecha, Hoy.AddDays(-1)));
        var suyo = await bd.Paquete.AsNoTracking().SingleAsync(p => p.IdPaquete == vecino.Id);
        await bd.Paquete.Where(p => p.IdPaquete == vuelto.IdPaquete).ExecuteUpdateAsync(p => p.SetProperty(x => x.TipoEntrega, suyo.TipoEntrega)
            .SetProperty(x => x.IdPunto, suyo.IdPunto).SetProperty(x => x.DireccionDestino, suyo.DireccionDestino).SetProperty(x => x.CpDestino, suyo.CpDestino));
        bd.ChangeTracker.Clear();
        Assert.Contains((await rutas.PlanificacionAsync(manana)).SinRuta, p => p.Id == vuelto.IdPaquete);

        await rutas.ProponerAsync(manana);
        bd.ChangeTracker.Clear();
        var despues = (await rutas.PlanificacionAsync(manana)).Rutas.Single(r => r.Id == ruta.Id);
        Assert.Equal((TipoParada.Paquete, vuelto.IdPaquete), (despues.Paradas[0].Tipo, despues.Paradas[0].Id));
        Assert.True(despues.Paradas.Count > ruta.Paradas.Count);
        Assert.Null(despues.RevisadaPor);
    }

    [FactBd]
    public async Task El_repartidor_hace_la_ruta_atrasada_antes_que_la_de_hoy()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var rutas = s.GetRequiredService<ServicioRutas>();
        await rutas.ProponerAsync(Hoy.AddDays(1));
        bd.ChangeTracker.Clear();
        var ruta = (await rutas.PlanificacionAsync(Hoy.AddDays(1))).Rutas[0];
        // Solo quedan la suya, planificada ayer, y otra de hoy sin salir
        var yo = ruta.IdRepartidor;
        await bd.Ruta.Where(r => r.IdRepartidor == yo && r.IdRuta != ruta.Id).ExecuteUpdateAsync(r => r.SetProperty(x => x.Estado, "finalizada"));
        await bd.Ruta.Where(r => r.IdRuta == ruta.Id).ExecuteUpdateAsync(r => r.SetProperty(x => x.Fecha, Hoy.AddDays(-1)).SetProperty(x => x.RevisadaPor, 6));
        bd.Ruta.Add(new AmaSon.Dominio.Entidades.Ruta { IdRepartidor = yo, IdVehiculo = ruta.IdVehiculo, Fecha = Hoy, Estado = "planificada" });
        await bd.SaveChangesAsync();
        bd.ChangeTracker.Clear();

        var reparto = s.GetRequiredService<ServicioReparto>();
        Assert.Equal(ruta.Id, (await reparto.HoyAsync(yo)).Ruta!.Id);
        await reparto.EmpezarAsync(ruta.Id, yo);
        bd.ChangeTracker.Clear();
        Assert.Equal("en_curso", (await reparto.HoyAsync(yo)).Ruta!.Estado);
    }

    [FactBd]
    public async Task Propone_las_rutas_con_lo_que_no_tiene_ruta_y_los_repartidores_libres()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var rutas = s.GetRequiredService<ServicioRutas>();
        var manana = Hoy.AddDays(1);

        var resultado = await rutas.ProponerAsync(manana);
        bd.ChangeTracker.Clear();
        var plan = await rutas.PlanificacionAsync(manana);

        // Paquetes 8 y 11 y devoluciones pendientes 2 y 5; Ana está de vacaciones
        Assert.Equal(4, resultado.Paradas);
        Assert.Empty(resultado.SinSitio);
        Assert.Empty(plan.SinRuta);
        Assert.InRange(plan.Rutas.Count, 1, 2);
        Assert.DoesNotContain(plan.Rutas, r => r.IdRepartidor == 9);
        Assert.All(plan.Rutas, r =>
        {
            Assert.Equal("planificada", r.Estado);
            Assert.Null(r.RevisadaPor);
            Assert.Equal(Enumerable.Range(1, r.Paradas.Count), r.Paradas.Select(p => p.Orden));
            Assert.Equal(r.Paradas.Count + 2, r.Recorrido.Length);
            Assert.Equal(plan.Almacen, r.Recorrido[0]);
            Assert.All(r.Paradas, p => Assert.NotNull(p.Latitud));
        });
        Assert.All(plan.Rutas.SelectMany(r => r.Paradas).Where(p => p.Tipo == TipoParada.Paquete), p => Assert.NotNull(p.HoraEstimada));

        // Quitar una parada la deja sin ruta; volver a añadirla la pone la última
        var ruta = plan.Rutas[0];
        var parada = ruta.Paradas[0];
        await rutas.QuitarParadaAsync(ruta.Id, new PeticionParada(parada.Tipo, parada.Id));
        bd.ChangeTracker.Clear();
        Assert.Contains((await rutas.PlanificacionAsync(manana)).SinRuta, p => p.Id == parada.Id && p.Tipo == parada.Tipo);
        await rutas.AnadirParadaAsync(ruta.Id, new PeticionParada(parada.Tipo, parada.Id));
        bd.ChangeTracker.Clear();
        var otra = (await rutas.PlanificacionAsync(manana)).Rutas.Single(r => r.Id == ruta.Id);
        Assert.Equal(parada.Id, otra.Paradas[^1].Id);

        await rutas.RevisarAsync(ruta.Id, 6);
        bd.ChangeTracker.Clear();
        Assert.NotNull((await rutas.PlanificacionAsync(manana)).Rutas.Single(r => r.Id == ruta.Id).RevisadaPor);

        // Con todo repartido no hay nada más que proponer; al borrar las rutas todo vuelve a estar sin ruta
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => rutas.ProponerAsync(manana));
        foreach (var r in plan.Rutas) await rutas.BorrarAsync(r.Id);
        bd.ChangeTracker.Clear();
        var vacio = await rutas.PlanificacionAsync(manana);
        Assert.Empty(vacio.Rutas);
        Assert.Equal(4, vacio.SinRuta.Count);
    }

    [FactBd]
    public async Task Lo_que_no_se_encuentra_en_el_mapa_se_queda_sin_ruta()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        await bd.Paquete.Where(p => p.IdPaquete == 8).ExecuteUpdateAsync(p => p.SetProperty(x => x.DireccionDestino, "Calle Perdida 1"));

        var resultado = await s.GetRequiredService<ServicioRutas>().ProponerAsync(Hoy.AddDays(1));

        Assert.Equal(["AMS000000008"], resultado.SinCoordenadas);
        Assert.Equal(3, resultado.Paradas);
    }

    [FactBd]
    public async Task Un_vehiculo_en_el_taller_no_sale_y_vuelve_al_salir()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var rutas = s.GetRequiredService<ServicioRutas>();

        await rutas.EntrarTallerAsync(3, new PeticionTaller("Cambio de aceite"), 6);
        Assert.Equal("taller", await bd.Vehiculo.Where(v => v.IdVehiculo == 3).Select(v => v.Estado).SingleAsync());
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => rutas.EntrarTallerAsync(3, new PeticionTaller("Otra vez"), 6));
        await rutas.SalirTallerAsync(3, new PeticionSalidaTaller(null));
        bd.ChangeTracker.Clear();

        Assert.Equal("disponible", await bd.Vehiculo.Where(v => v.IdVehiculo == 3).Select(v => v.Estado).SingleAsync());
    }

    [FactBd]
    public async Task El_repartidor_empieza_entrega_con_codigo_dni_y_firma_y_termina()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        // Ruta 2 de Luis, con el paquete 4 cargado (enviado), para hoy y revisada
        await bd.Ruta.Where(r => r.IdRuta == 2).ExecuteUpdateAsync(r => r.SetProperty(x => x.Fecha, Hoy).SetProperty(x => x.RevisadaPor, 6));
        var reparto = s.GetRequiredService<ServicioReparto>();

        var hoy = await reparto.HoyAsync(8);
        Assert.Equal(2, hoy.Ruta!.Id);
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => reparto.EmpezarAsync(2, 7));   // no es de Pedro

        await reparto.EmpezarAsync(2, 8);
        Assert.Equal("en_reparto", await Estado(bd, 4));

        var codigo = await bd.Paquete.Where(p => p.IdPaquete == 4).Select(p => p.CodigoRecogida).SingleAsync();
        var mal = await Assert.ThrowsAsync<ExcepcionNegocio>(() => reparto.EntregarAsync(4, new PeticionEntrega("0000" == codigo ? "1111" : "0000", "12345678Z", FirmaPng), 8));
        Assert.Equal(400, mal.Estado);
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => reparto.EntregarAsync(4, new PeticionEntrega(codigo, "12345678A", FirmaPng), 8));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => reparto.EntregarAsync(4, new PeticionEntrega(codigo, "12345678Z", "data:image/png;base64,AAAA"), 8));

        await reparto.EntregarAsync(4, new PeticionEntrega(codigo, "12345678z", FirmaPng), 8);
        bd.ChangeTracker.Clear();
        var paquete = await bd.Paquete.AsNoTracking().SingleAsync(p => p.IdPaquete == 4);
        Assert.Equal("entregado", paquete.Estado);
        Assert.Equal("12345678Z", paquete.DniReceptor);
        Assert.NotNull(paquete.FirmaUrl);
        var prueba = await s.GetRequiredService<ServicioRutas>().PruebaAsync(paquete.NumeroSeguimiento);
        Assert.True(prueba.TieneFirma);
        Assert.Contains(prueba.Eventos, e => e.Estado == "entregado" && e.Quien != null);

        var fin = await reparto.TerminarAsync(2, 8);
        Assert.Empty(fin.SinEntregar);
        bd.ChangeTracker.Clear();
        Assert.Equal("finalizada", await bd.Ruta.Where(r => r.IdRuta == 2).Select(r => r.Estado).SingleAsync());
        Assert.Equal("disponible", await bd.Vehiculo.Where(v => v.IdVehiculo == 2).Select(v => v.Estado).SingleAsync());
    }

    [FactBd]
    public async Task El_escaneo_deja_el_paquete_en_el_punto_y_avisa_de_los_cancelados()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        // Ruta 1 de Pedro, en marcha: paquete 7 a un punto y paquete 5 cancelado
        await bd.Ruta.Where(r => r.IdRuta == 1).ExecuteUpdateAsync(r => r.SetProperty(x => x.Fecha, Hoy));
        var reparto = s.GetRequiredService<ServicioReparto>();
        var qr = await bd.Paquete.Where(p => p.IdPaquete == 7).Select(p => p.CodigoQr).SingleAsync();

        api.Smtp.Enviados.Clear();
        var hoy = await reparto.HoyAsync(7);
        var escaneo = await reparto.EscanearAsync(new PeticionEscaneo(qr), 7);
        var cancelado = await Assert.ThrowsAsync<ExcepcionNegocio>(() => reparto.EscanearAsync(new PeticionEscaneo("ams000000005"), 7));
        var ajeno = await Assert.ThrowsAsync<ExcepcionNegocio>(() => reparto.EscanearAsync(new PeticionEscaneo(qr), 8));

        Assert.Contains(hoy.Avisos, a => a.Numero == "AMS000000005");
        Assert.Contains(hoy.Ruta!.Paradas, p => p.Estado == "cancelado");
        Assert.Equal("en_punto_recogida", escaneo.Estado);
        Assert.Equal("en_punto_recogida", await Estado(bd, 7));
        Assert.Contains("CANCELADO", cancelado.Message);
        Assert.Equal(409, ajeno.Estado);

        // Al cliente le llega dónde está y el código para recogerlo
        var paquete = await bd.Paquete.AsNoTracking().Include(p => p.IdPuntoNavigation).SingleAsync(p => p.IdPaquete == 7);
        var correo = Assert.Single(api.Smtp.Enviados);
        Assert.Contains(paquete.IdPuntoNavigation!.Direccion, correo.Cuerpo);
        Assert.Contains($"Código de recogida: {paquete.CodigoRecogida}", correo.Cuerpo);
        Assert.Contains(paquete.NumeroSeguimiento, correo.Cuerpo);
    }

    [FactBd]
    public async Task Cada_uno_entra_solo_en_lo_suyo()
    {
        var carlos = await api.ClienteDeAsync("carlos");
        var pedro = await api.ClienteDeAsync("pedro.reparto");
        var elena = await api.ClienteDeAsync("elena");

        Assert.Equal(HttpStatusCode.Forbidden, (await carlos.GetAsync("/api/logistica/planificacion")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await carlos.GetAsync("/api/reparto/hoy")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await pedro.GetAsync("/api/logistica/planificacion")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await pedro.GetAsync("/api/reparto/hoy")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await elena.GetAsync("/api/logistica/planificacion?fecha=2026-12-11")).StatusCode);
        // Pedro no puede entregar un paquete de la ruta de Luis
        var ajeno = await pedro.PostAsJsonAsync("/api/reparto/paquetes/4/entregar", new PeticionEntrega("1234", "12345678Z", FirmaPng));
        Assert.Equal(HttpStatusCode.Conflict, ajeno.StatusCode);
        // Las solicitudes se ven solo las propias
        Assert.Equal(HttpStatusCode.OK, (await pedro.GetAsync("/api/solicitudes/mias")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await pedro.PostAsJsonAsync("/api/solicitudes", new { etiqueta = "otro", asunto = "", mensaje = "" })).StatusCode);
    }

    private static Task<string> Estado(AmasonContext bd, int id) =>
        bd.Paquete.AsNoTracking().Where(p => p.IdPaquete == id).Select(p => p.Estado).SingleAsync();
}
