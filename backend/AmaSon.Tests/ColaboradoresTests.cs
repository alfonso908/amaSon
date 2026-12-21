using System.Net;
using System.Net.Http.Json;
using AmaSon.Aplicacion.Colaboradores;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

public class ProximoCobroTests
{
    [Theory]
    [InlineData("2026-12-14", 5, "2027-01-05")]
    [InlineData("2026-12-05", 5, "2026-12-05")]
    [InlineData("2027-02-10", 31, "2027-02-28")]
    [InlineData("2026-12-31", 31, "2026-12-31")]
    public void El_cobro_acumulado_cae_en_su_dia_o_el_ultimo_del_mes(string hoy, int dia, string esperado) =>
        Assert.Equal(DateOnly.Parse(esperado), ServicioEmpresa.ProximoCobro(DateOnly.Parse(hoy), dia));
}

/// <summary>Empresas y puntos colaboradores. Lo que cambia datos va en una transacción que no se confirma.</summary>
public class ColaboradoresTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    private const string FirmaPng = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";
    private const int Estanco = 17;

    [FactBd]
    public async Task El_punto_entrega_con_codigo_dni_y_firma_recibe_la_devolucion_y_cobra_su_comision()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        // Pedro deja el paquete 7 en el Estanco La Plaza
        await bd.Ruta.Where(r => r.IdRuta == 1).ExecuteUpdateAsync(r => r.SetProperty(x => x.Fecha, DateOnly.FromDateTime(DateTime.Now)));
        await s.GetRequiredService<ServicioReparto>().EscanearAsync(new PeticionEscaneo("AMS000000007"), 7);
        var punto = s.GetRequiredService<ServicioPunto>();
        var antes = await bd.Comision.CountAsync(c => c.IdPunto == Estanco);

        var resumen = await punto.ResumenAsync(Estanco);
        Assert.Contains(resumen.EnEspera, p => p.Numero == "AMS000000007");
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => punto.EntregarAsync(16, new PeticionEntregaPunto("AMS000000007", "7312", "12345678Z", FirmaPng)));   // no es su punto
        var mal = await Assert.ThrowsAsync<ExcepcionNegocio>(() => punto.EntregarAsync(Estanco, new PeticionEntregaPunto("AMS000000007", "0000", "12345678Z", FirmaPng)));
        Assert.Equal(400, mal.Estado);

        await punto.EntregarAsync(Estanco, new PeticionEntregaPunto("ams000000007", "7312", "12345678Z", FirmaPng));
        bd.ChangeTracker.Clear();
        var paquete = await bd.Paquete.AsNoTracking().SingleAsync(p => p.IdPaquete == 7);
        Assert.Equal("entregado", paquete.Estado);
        Assert.Equal("punto_recogida", paquete.EntregadoEn);
        Assert.Equal("12345678Z", paquete.DniReceptor);

        // El cliente vuelve con él para devolverlo
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => punto.RecibirDevolucionAsync(Estanco, new PeticionDevolucionPunto("AMS000000007", " ")));
        await punto.RecibirDevolucionAsync(Estanco, new PeticionDevolucionPunto("AMS000000007", "No es la talla"));
        var otra = await Assert.ThrowsAsync<ExcepcionNegocio>(() => punto.RecibirDevolucionAsync(Estanco, new PeticionDevolucionPunto("AMS000000007", "Otra vez")));
        Assert.Equal(409, otra.Estado);

        var despues = await punto.ResumenAsync(Estanco);
        Assert.Contains(despues.Devoluciones, d => d.Numero == "AMS000000007" && d.Estado == "pendiente");
        var nuevas = await bd.Comision.Where(c => c.IdPunto == Estanco && c.IdPaquete == 7).ToListAsync();
        Assert.Equal(antes + 2, await bd.Comision.CountAsync(c => c.IdPunto == Estanco));
        Assert.All(nuevas, c => Assert.Equal(0.45m, c.Importe));   // 10 % de 4,50 €
    }

    [FactBd]
    public async Task Al_aprobar_un_punto_su_cuenta_se_valida_y_se_propone_a_la_lista_de_confianza()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var altas = s.GetRequiredService<ServicioAltaPuntos>();

        Assert.Contains(await altas.ListarAsync("pendiente"), p => p.Id == 19);
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => altas.AprobarAsync(19, new PeticionAprobarPunto(null), 6));
        await altas.AprobarAsync(19, new PeticionAprobarPunto(12), 6);
        bd.ChangeTracker.Clear();

        var punto = await bd.PuntoColaborador.AsNoTracking().SingleAsync(p => p.IdUsuario == 19);
        Assert.Equal("aprobada", punto.Estado);
        Assert.Equal(12m, punto.PorcentajeComision);
        Assert.Equal(6, punto.AprobadoPor);
        Assert.True(await bd.Usuario.Where(u => u.IdUsuario == 19).Select(u => u.Validado).SingleAsync());
        Assert.True(await bd.ContactoExterno.AnyAsync(c => c.IdUsuario == 19 && c.Origen == "punto_recogida"));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => altas.RechazarAsync(19));
    }

    [FactBd]
    public async Task Logistica_corrige_los_datos_de_un_punto_y_su_cuenta_lleva_el_mismo_nombre()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var altas = s.GetRequiredService<ServicioAltaPuntos>();

        var malCp = await Assert.ThrowsAsync<ExcepcionNegocio>(() => altas.EditarAsync(Estanco,
            new PeticionEditarPunto("Estanco La Plaza", "600123456", "Plaza Mayor 1", "Madrid", "123", "L-V 9:00-14:00", 10)));
        Assert.Equal(400, malCp.Estado);
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => altas.EditarAsync(Estanco,
            new PeticionEditarPunto(" ", "600123456", "Plaza Mayor 1", "Madrid", "28012", "L-V 9:00-14:00", 10)));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => altas.EditarAsync(999999,
            new PeticionEditarPunto("Nadie", "600123456", "Plaza Mayor 1", "Madrid", "28012", "L-V 9:00-14:00", 10)));

        await altas.EditarAsync(Estanco, new PeticionEditarPunto(" Estanco Plaza Mayor ", "600 123 456", "Plaza Mayor 1", "Madrid", "28012", "L-S 9:00-21:00", 8));
        bd.ChangeTracker.Clear();

        var punto = await bd.PuntoColaborador.AsNoTracking().Include(p => p.IdUsuarioNavigation).SingleAsync(p => p.IdUsuario == Estanco);
        Assert.Equal("Estanco Plaza Mayor", punto.NombreComercial);
        Assert.Equal("Plaza Mayor 1", punto.Direccion);
        Assert.Equal("28012", punto.CodigoPostal);
        Assert.Equal("L-S 9:00-21:00", punto.Horario);
        Assert.Equal(8m, punto.PorcentajeComision);
        Assert.Equal("Estanco Plaza Mayor", punto.IdUsuarioNavigation.Nombre);
        Assert.Equal("600 123 456", punto.IdUsuarioNavigation.Telefono);
    }

    [FactBd]
    public async Task Cada_colaborador_entra_solo_en_lo_suyo()
    {
        var empresa = await api.ClienteDeAsync("pedidos@modasur.es");
        var kiosco = await api.ClienteDeAsync("kiosco.sol@gmail.com");
        var carlos = await api.ClienteDeAsync("carlos");
        var elena = await api.ClienteDeAsync("elena");

        var facturas = await empresa.GetFromJsonAsync<FacturasEmpresa>("/api/empresa/facturas");
        Assert.Equal("acumulado", facturas!.Modalidad);
        Assert.Equal(5, facturas.DiaCobro);
        Assert.NotNull(facturas.ProximoCobro);
        Assert.Contains(facturas.Facturas, f => f.Numero == "FAC-2026-0004");
        Assert.True(facturas.Pendiente > 0);

        Assert.Equal(HttpStatusCode.Forbidden, (await kiosco.GetAsync("/api/empresa/facturas")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await kiosco.GetAsync("/api/punto")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync("/api/punto")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await carlos.GetAsync("/api/logistica/puntos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await kiosco.GetAsync("/api/logistica/puntos")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await elena.GetAsync("/api/logistica/puntos?estado=pendiente")).StatusCode);
        var editarAjeno = new PeticionEditarPunto("Kiosco", "600123456", "Calle Sol 1", "Madrid", "28012", "L-V 9:00-14:00", 10);
        Assert.Equal(HttpStatusCode.Forbidden, (await carlos.PutAsJsonAsync($"/api/logistica/puntos/{Estanco}", editarAjeno)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await kiosco.PutAsJsonAsync($"/api/logistica/puntos/{Estanco}", editarAjeno)).StatusCode);
        // El kiosco no puede entregar un paquete que no es de su punto
        var ajeno = await kiosco.PostAsJsonAsync("/api/punto/entregar", new PeticionEntregaPunto("AMS000000007", "7312", "12345678Z", FirmaPng));
        Assert.Equal(HttpStatusCode.Conflict, ajeno.StatusCode);
    }
}
