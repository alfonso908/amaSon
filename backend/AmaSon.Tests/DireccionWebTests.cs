using System.Text.Json;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Pagos;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace AmaSon.Tests;

/// <summary>
/// La vuelta del pago y los enlaces de los correos van a la web con la que se ha entrado: si se entra por la IP
/// del ordenador, no a localhost.
/// </summary>
public sealed class DireccionWebTests
{
    private static readonly OpcionesCorreo Configurada = new() { UrlWeb = "http://localhost:4200/", UrlRestablecer = "http://localhost:4200/restablecer" };

    private static DireccionWeb Web(string? host, string? origen = null, string? referer = null)
    {
        HttpContext? contexto = null;
        if (host is not null)
        {
            contexto = new DefaultHttpContext();
            contexto.Request.Host = new HostString(host);
            if (origen is not null) contexto.Request.Headers.Origin = origen;
            if (referer is not null) contexto.Request.Headers.Referer = referer;
        }
        return new DireccionWeb(Options.Create(Configurada), new HttpContextAccessor { HttpContext = contexto });
    }

    [Fact]
    public void Entrando_por_la_IP_del_ordenador_los_enlaces_llevan_esa_IP()
    {
        var web = Web("192.168.1.40:4200", origen: "http://192.168.1.40:4200");

        Assert.Equal("http://192.168.1.40:4200", web.Base);
        Assert.Equal("http://192.168.1.40:4200/restablecer", web.Restablecer);
    }

    [Fact]
    public void Sin_Origin_vale_el_Referer_de_la_misma_web()
    {
        Assert.Equal("http://192.168.1.40:4200", Web("192.168.1.40:4200", referer: "http://192.168.1.40:4200/carrito").DeLaPeticion);
    }

    [Theory]
    [InlineData("https://otra-web.com")]   // otra página no puede hacer que los enlaces apunten a ella
    [InlineData("null")]
    [InlineData("no es una dirección")]
    [InlineData("ftp://192.168.1.40:4200")]
    public void Si_la_peticion_no_viene_de_la_propia_web_se_usa_la_configurada(string origen)
    {
        var web = Web("192.168.1.40:4200", origen: origen);

        Assert.Null(web.DeLaPeticion);
        Assert.Equal("http://localhost:4200", web.Base);
        Assert.Equal("http://localhost:4200/restablecer", web.Restablecer);
    }

    [Fact]
    public void Sin_peticion_como_en_segundo_plano_se_usa_la_configurada()
    {
        Assert.Equal("http://localhost:4200", Web(null).Base);
    }

    [Fact]
    public void El_pago_vuelve_a_la_direccion_indicada_y_si_no_a_la_configurada()
    {
        var redsys = new ClienteRedsys(Options.Create(new OpcionesRedsys()), new HttpClient());
        string Vuelta(FormularioRedsys f) =>
            JsonSerializer.Deserialize<Dictionary<string, string>>(Convert.FromBase64String(f.Ds_MerchantParameters))!["DS_MERCHANT_URLOK"];

        Assert.Equal("http://192.168.1.40:4200/pedido/resultado",
            Vuelta(redsys.FormularioPago("26121800001", 10m, "Pedido 1", "http://192.168.1.40:4200/pedido/resultado")));
        Assert.Equal("http://localhost:4200/pedido/resultado", Vuelta(redsys.FormularioPago("26121800002", 10m, "Pedido 1")));
    }
}
