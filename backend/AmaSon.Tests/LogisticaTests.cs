using System.Net;
using System.Net.Http.Json;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

public class RecorridoTests
{
    // Almacén, una parada al norte y vuelta: 0,02° de latitud son unos 2,2 km
    private static readonly Recorrido IdaYVuelta = new([(40.40, -3.70), (40.42, -3.70), (40.40, -3.70)]);

    [Theory]
    [InlineData(0.1)]
    [InlineData(2)]
    public void Sale_y_regresa_sin_saltos(double limite)
    {
        var maniobra = new DesvioSimulado();
        var origen = IdaYVuelta.PuntoEn(1);
        var punto = origen;
        double maximo = 0;
        for (var i = 0; i < 100 && !maniobra.Terminado; i++)
        {
            var previo = punto;
            punto = maniobra.Paso(IdaYVuelta, 1, .08, limite);
            Assert.InRange(new Recorrido([previo, punto]).LongitudKm, 0, .081);
            maximo = Math.Max(maximo, IdaYVuelta.Proyectar(punto.Lat, punto.Lng).DistanciaKm);
        }
        Assert.True(maximo > limite);
        Assert.True(maniobra.Terminado);
        Assert.Equal(origen, punto);
    }

    [Fact]
    public void Mide_el_recorrido_y_sus_paradas()
    {
        Assert.InRange(IdaYVuelta.LongitudKm, 4.40, 4.45);
        Assert.InRange(IdaYVuelta.KmHastaParada(1), 2.20, 2.22);
        var (lat, lng) = IdaYVuelta.PuntoEn(IdaYVuelta.KmHastaParada(1) / 2);
        Assert.Equal(40.41, lat, 3);
        Assert.Equal(-3.70, lng, 3);
    }

    [Fact]
    public void Una_posicion_en_la_ruta_no_esta_desviada_y_una_lejana_si()
    {
        var (km, cerca) = IdaYVuelta.Proyectar(40.41, -3.7005);
        var (_, lejos) = IdaYVuelta.Proyectar(40.41, -3.66);   // unos 3,4 km al este

        Assert.InRange(km, 1.0, 1.2);
        Assert.True(cerca < 0.1);
        Assert.InRange(lejos, 3.2, 3.6);
    }

    [Fact]
    public void A_la_vuelta_no_se_confunde_con_la_salida()
    {
        var (km, _) = IdaYVuelta.Proyectar(40.405, -3.70, desdeKm: 3);
        Assert.InRange(km, 3.8, 3.9);
    }

    [Fact]
    public void Un_json_mal_formado_no_es_un_recorrido()
    {
        Assert.Null(Recorrido.DesdeJson("no es json"));
        Assert.Null(Recorrido.DesdeJson("[[1,2,3]]"));
        Assert.NotNull(Recorrido.DesdeJson("[[40.39,-3.69],[40.41,-3.69]]"));
    }
}

public class LogisticaTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    [FactBd]
    public async Task Solo_quien_tiene_el_permiso_de_rutas_ve_el_mapa()
    {
        var elena = await api.ClienteDeAsync("elena");
        var carlos = await api.ClienteDeAsync("carlos");

        var mapa = await elena.GetFromJsonAsync<Mapa>("/api/logistica/mapa?fecha=2026-12-11");
        var prohibido = await carlos.GetAsync("/api/logistica/mapa");

        Assert.Equal(HttpStatusCode.Forbidden, prohibido.StatusCode);
        var ruta = Assert.Single(mapa!.Rutas, r => r.Id == 1);
        Assert.Equal("1234LMN", ruta.Matricula);
        Assert.NotNull(ruta.Ultima);
        Assert.False(ruta.Desviada);
        Assert.Contains(ruta.Paradas, p => p.NumeroSeguimiento == "AMS000000007" && p.Empresa != "" && p.Latitud != null);
    }

    [FactBd]
    public async Task El_mapa_trae_las_entregas_hechas_los_puntos_de_recogida_y_hoy_las_rutas_atrasadas()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var mapa = s.GetRequiredService<ServicioMapa>();
        var hoy = DateOnly.FromDateTime(DateTime.Now);
        // La ruta 1, con paquetes sin entregar, es de ayer; la 3, ya finalizada, también
        await bd.Ruta.Where(r => r.IdRuta == 1 || r.IdRuta == 3).ExecuteUpdateAsync(r => r.SetProperty(x => x.Fecha, hoy.AddDays(-1)));

        var deHoy = await mapa.DelDiaAsync(hoy);
        var deAyer = await mapa.DelDiaAsync(hoy.AddDays(-1));
        var deManana = await mapa.DelDiaAsync(hoy.AddDays(1));

        Assert.True(Assert.Single(deHoy.Rutas, r => r.Id == 1).Atrasada);
        Assert.DoesNotContain(deHoy.Rutas, r => r.Id == 3);
        Assert.DoesNotContain(deManana.Rutas, r => r.Id == 1);
        var hecha = Assert.Single(deAyer.Rutas, r => r.Id == 3);
        Assert.False(hecha.Atrasada);
        var entrega = Assert.Single(hecha.Paradas, p => p.NumeroSeguimiento == "AMS000000001").Entrega!;
        Assert.Equal((40.4205, -3.6835, false), (Math.Round(entrega.Latitud, 4), Math.Round(entrega.Longitud, 4), entrega.Aproximada));
        Assert.Equal([40.3925, -3.695], deAyer.Almacen);
        // El paquete 3 se dejó en el punto 16; solo salen los puntos aprobados y activos
        var punto = Assert.Single((await mapa.DelDiaAsync(new DateOnly(2026, 11, 28))).Rutas, r => r.Id == 4).Paradas[0];
        Assert.Equal("Kiosco Sol", punto.Punto);
        Assert.Equal(40.4168, punto.Entrega!.Latitud, 4);
        Assert.Contains(deHoy.Puntos!, p => p.Id == 16);
        Assert.DoesNotContain(deHoy.Puntos!, p => p.Id is 19 or 20);
    }

    [FactBd]
    public async Task El_simulador_mueve_la_furgoneta_avisa_si_se_desvia_y_recalcula_la_hora()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        await PrepararRutaDeHoyAsync(bd, s);
        var simulador = s.GetRequiredService<ServicioSimulador>();
        var alertasAntes = await bd.Alerta.CountAsync(a => a.Tipo == "desvio_ruta");

        Assert.Equal(1, await simulador.AvanzarAsync());
        var opciones = await simulador.EstadoAsync();
        Assert.Equal(0.5, opciones.IntervaloSeg);
        var seguimiento = s.GetRequiredService<EstadoSeguimiento>();
        var antes = seguimiento.Progreso[1];
        await simulador.AvanzarAsync();
        Assert.Equal(opciones.VelocidadKmh * opciones.Aceleracion * .5 / 3600, seguimiento.Progreso[1] - antes, 6);
        await simulador.ForzarDesvioAsync(1);
        for (var i = 0; i < 200 && s.GetRequiredService<EstadoSeguimiento>().DesvioForzado.ContainsKey(1); i++)
            await simulador.AvanzarAsync();
        Assert.False(s.GetRequiredService<EstadoSeguimiento>().DesvioForzado.ContainsKey(1));

        var posiciones = await bd.PosicionVehiculo.Where(p => p.IdRuta == 1 && p.Simulada).OrderByDescending(p => p.IdPosicion).Take(3).ToListAsync();
        Assert.Equal(3, posiciones.Count);
        var actual = (await s.GetRequiredService<ServicioMapa>().PosicionesAsync(default)).Single(x => x.Id == 1);
        Assert.Equal(posiciones[0].Latitud, actual.Ultima.Latitud);
        Assert.Equal(posiciones[0].Longitud, actual.Ultima.Longitud);
        Assert.False(actual.Desviada);
        var logistica = await bd.Departamento.Where(d => d.Nombre == "Logística").Select(d => d.IdDepartamento).FirstAsync();
        Assert.Equal(alertasAntes + 1, await bd.Alerta.CountAsync(a => a.Tipo == "desvio_ruta"));   // un solo aviso, al departamento
        Assert.Equal(logistica, (await bd.Alerta.Where(a => a.Tipo == "desvio_ruta").OrderByDescending(a => a.IdAlerta).FirstAsync()).IdDepartamento);
        Assert.Contains("1234LMN", (await bd.Alerta.Where(a => a.Tipo == "desvio_ruta").OrderByDescending(a => a.IdAlerta).FirstAsync()).Mensaje);
        var paquete = await bd.Paquete.AsNoTracking().FirstAsync(p => p.NumeroSeguimiento == "AMS000000007");
        Assert.NotEqual(new TimeOnly(12, 0), paquete.HoraEstimada);   // ya no es la hora de los datos de prueba

        s.GetRequiredService<EstadoSeguimiento>().Progreso.Clear();
    }

    [FactBd]
    public async Task Una_posicion_real_excluye_la_ruta_del_simulador()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        await PrepararRutaDeHoyAsync(bd, s);
        var simulador = s.GetRequiredService<ServicioSimulador>();
        Assert.Equal(1, await simulador.AvanzarAsync());
        await bd.PosicionVehiculo.Where(p => p.IdRuta == 1).ExecuteUpdateAsync(c => c.SetProperty(p => p.Simulada, false));
        Assert.Equal(0, await simulador.AvanzarAsync());
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => simulador.ForzarDesvioAsync(1));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => simulador.ReiniciarAsync(1));
    }

    [FactBd]
    public async Task Una_ruta_planificada_sale_y_no_se_puede_iniciar_dos_veces()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        await bd.Ruta.Where(r => r.IdRuta == 2).ExecuteUpdateAsync(r => r.SetProperty(x => x.Fecha, DateOnly.FromDateTime(DateTime.Now)));
        var mapa = s.GetRequiredService<ServicioMapa>();

        await mapa.IniciarRutaAsync(2);
        var otraVez = await Assert.ThrowsAsync<ExcepcionNegocio>(() => mapa.IniciarRutaAsync(2));

        var ruta = await bd.Ruta.AsNoTracking().Include(r => r.IdVehiculoNavigation).FirstAsync(r => r.IdRuta == 2);
        Assert.Equal("en_curso", ruta.Estado);
        Assert.Equal("en_ruta", ruta.IdVehiculoNavigation.Estado);
        Assert.Equal(409, otraVez.Estado);
    }

    [FactBd]
    public async Task Solo_se_puede_desviar_una_ruta_en_curso()
    {
        var elena = await api.ClienteDeAsync("elena");

        var respuesta = await elena.PostAsync("/api/logistica/simulador/rutas/3/desvio", null);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
    }

    /// <summary>Los datos de prueba son del 11/12/2026: la ruta 1 pasa a hoy y el simulador se enciende, todo dentro de la transacción.</summary>
    private static async Task PrepararRutaDeHoyAsync(AmasonContext bd, IServiceProvider s)
    {
        await bd.Ruta.Where(r => r.IdRuta == 1).ExecuteUpdateAsync(r => r.SetProperty(x => x.Fecha, DateOnly.FromDateTime(DateTime.Now)));
        await bd.Configuracion.Where(c => c.Clave == "simulador_activo").ExecuteUpdateAsync(c => c.SetProperty(x => x.Valor, "true"));
        var estado = s.GetRequiredService<EstadoSeguimiento>();
        estado.Progreso.Clear();
        estado.UltimaEstimacion.Clear();
        estado.Avisada.Clear();
        estado.DesvioForzado.Clear();
    }
}
