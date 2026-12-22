using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Infraestructura.Pagos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace AmaSon.Tests;

/// <summary>Los fallos que encontraron los ataques, para que no vuelvan.</summary>
public class AtaquesTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    private const string Cliente = "sofia.martin@yahoo.es";

    [FactBd]
    public async Task Un_token_de_refresco_usado_varias_veces_a_la_vez_abre_una_sola_sesion()
    {
        var c = api.CreateClient();
        var sesion = await (await c.PostAsJsonAsync("/api/auth/login", new PeticionLogin(Cliente, ApiAmason.PasswordPrueba))).Content.ReadFromJsonAsync<RespuestaSesion>();

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => c.PostAsJsonAsync("/api/auth/refresh", new PeticionRefresh(sesion!.TokenRefresh))));

        Assert.Single(respuestas, r => r.IsSuccessStatusCode);
        Assert.Equal(11, respuestas.Count(r => r.StatusCode == HttpStatusCode.Unauthorized));
    }

    [FactBd]
    public async Task Al_desactivar_una_cuenta_o_cambiar_su_contrasena_su_token_deja_de_valer()
    {
        var c = await api.ClienteDeAsync(Cliente);
        using var bd = api.Bd();
        var suya = bd.Usuario.Where(u => u.Email == Cliente);
        var hash = await suya.Select(u => u.PasswordHash).SingleAsync();
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/auth/yo")).StatusCode);
            await suya.ExecuteUpdateAsync(u => u.SetProperty(x => x.Activo, false));
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/auth/yo")).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/tienda/pedidos")).StatusCode);
            await suya.ExecuteUpdateAsync(u => u.SetProperty(x => x.Activo, true).SetProperty(x => x.PasswordHash, "otra"));
            Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/auth/yo")).StatusCode);
        }
        finally
        {
            await suya.ExecuteUpdateAsync(u => u.SetProperty(x => x.Activo, true).SetProperty(x => x.PasswordHash, hash));
        }
    }

    [FactBd]
    public async Task El_seguimiento_y_los_codigos_de_recogida_tienen_limite()
    {
        using var conLimite = api.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(
            new Dictionary<string, string?> { ["Limites:ConsultaPorMinuto"] = "3", ["Limites:CodigoPorMinuto"] = "3" })));

        var anonimo = conLimite.CreateClient();
        for (var i = 1; i <= 3; i++) Assert.NotEqual(HttpStatusCode.TooManyRequests, (await anonimo.GetAsync($"/api/seguimiento/AMS{i:D9}")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await anonimo.GetAsync("/api/seguimiento/AMS000000004")).StatusCode);

        // Quien ha entrado tiene su propio límite, aunque salga por la misma IP
        var punto = conLimite.CreateClient();
        punto.DefaultRequestHeaders.Authorization = (await api.ClienteDeAsync("kiosco.sol@gmail.com")).DefaultRequestHeaders.Authorization;
        Assert.NotEqual(HttpStatusCode.TooManyRequests, (await punto.GetAsync("/api/seguimiento/AMS000000004")).StatusCode);
        Task<HttpResponseMessage> Probar(int codigo) =>
            punto.PostAsJsonAsync("/api/punto/reembolsos", new { codigo = "AMS000000001", codigoRecogida = codigo.ToString("D4") });
        for (var i = 0; i < 3; i++) Assert.Equal(HttpStatusCode.BadRequest, (await Probar(i)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Probar(4)).StatusCode);
    }

    [FactBd]
    public async Task El_tiempo_de_respuesta_no_delata_si_una_cuenta_existe()
    {
        var c = api.CreateClient();
        async Task<long> Medir(string url, object cuerpo)
        {
            var reloj = Stopwatch.StartNew();
            await c.PostAsJsonAsync(url, cuerpo);
            return reloj.ElapsedMilliseconds;
        }
        await Medir("/api/auth/login", new PeticionLogin("nadie@example.com", "MalaClave1"));   // la primera petición arranca cosas
        try
        {
            foreach (var correo in new[] { Cliente, "nadie@example.com" })
            {
                Assert.InRange(await Medir("/api/auth/login", new PeticionLogin(correo, "MalaClave1")), 580, 1500);
                Assert.InRange(await Medir("/api/auth/recuperar", new PeticionRecuperar(correo)), 580, 1500);
            }
        }
        finally
        {
            using var bd = api.Bd();
            await bd.Usuario.Where(u => u.Email == Cliente).ExecuteUpdateAsync(u => u.SetProperty(x => x.IntentosFallidos, (sbyte)0));
        }
    }

    [Fact]
    public void En_produccion_no_se_arranca_con_la_pasarela_de_pruebas()
    {
        static ClienteRedsys Con(OpcionesRedsys o) => new(Options.Create(o), new HttpClient());

        Assert.Throws<InvalidOperationException>(() => Con(new OpcionesRedsys()).ComprobarConfiguracion(produccion: true));
        Con(new OpcionesRedsys()).ComprobarConfiguracion(produccion: false);
        Con(new OpcionesRedsys { CodigoComercio = "1", Clave = "x" }).ComprobarConfiguracion(produccion: true);
    }
}
