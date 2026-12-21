using AmaSon.Infraestructura.Correo;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace AmaSon.Tests;

/// <summary>
/// La vuelta del pago y los enlaces de los correos van a la web con la que se ha entrado: si se entra por una IP,
/// no a localhost.
/// </summary>
public sealed class DireccionWebTests
{
    private static DireccionWeb Web(string? abiertaEn, string configurada = "http://localhost:4200/")
    {
        var contexto = new DefaultHttpContext();
        contexto.Request.Host = new HostString("localhost:4200");   // lo que deja un túnel que cambia el Host
        if (abiertaEn is not null) contexto.Request.Headers[DireccionWeb.Cabecera] = abiertaEn;
        return new DireccionWeb(Options.Create(new OpcionesCorreo { UrlWeb = configurada }), new HttpContextAccessor { HttpContext = contexto });
    }

    [Theory]
    [InlineData("http://83.45.10.20:4200")]
    [InlineData("http://83.45.10.20")]
    [InlineData("https://192.168.1.40:4200")]
    [InlineData("https://amason.trycloudflare.com")]
    public void Se_sigue_en_la_direccion_con_la_que_se_ha_entrado(string direccion)
    {
        Assert.Equal(direccion, Web(direccion).DelNavegador);
        Assert.Equal(direccion, Web(direccion).Base);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("no es una dirección")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://192.168.1.40:4200")]
    public void Sin_una_direccion_valida_se_usa_la_configurada(string? direccion)
    {
        Assert.Equal("http://localhost:4200", Web(direccion).DelNavegador);
        Assert.Equal("http://localhost:4200/restablecer", Web(direccion).Restablecer);
    }

    [Fact]
    public void Con_la_direccion_publica_puesta_los_correos_la_llevan_aunque_se_trabaje_en_localhost()
    {
        var web = Web("http://localhost:4200", "http://83.45.10.20:4200/");

        Assert.Equal("http://83.45.10.20:4200", web.Base);
        Assert.Equal("http://83.45.10.20:4200/restablecer", web.Restablecer);
        Assert.Equal("http://localhost:4200", web.DelNavegador);
    }

    [Theory]
    [InlineData("https://otra-web.com")]
    [InlineData("http://203.0.113.7")]
    public void El_enlace_para_cambiar_la_contrasena_nunca_va_a_una_web_ajena(string ajena)
    {
        Assert.Equal("http://localhost:4200/restablecer", Web(ajena).Restablecer);
        Assert.Equal("http://83.45.10.20:4200/restablecer", Web(ajena, "http://83.45.10.20:4200").Restablecer);
    }

    [Fact]
    public void Con_una_IP_de_este_ordenador_el_enlace_para_cambiar_la_contrasena_la_lleva()
    {
        var ip = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().SelectMany(r => r.GetIPProperties().UnicastAddresses)
            .First(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork).Address;
        Assert.Equal($"http://{ip}:4200/restablecer", Web($"http://{ip}:4200").Restablecer);
    }

    [Fact]
    public void Sin_peticion_como_en_segundo_plano_se_usa_la_configurada()
    {
        Assert.Equal("http://localhost:4200", new DireccionWeb(Options.Create(new OpcionesCorreo()), new HttpContextAccessor()).Base);
    }
}
