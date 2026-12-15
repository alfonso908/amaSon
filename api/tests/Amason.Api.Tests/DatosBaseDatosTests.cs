using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Hosting;

namespace Amason.Api.Tests;

// La API arrancada con la copia de los datos de la BD MySQL (lo que se carga al desarrollar).
public class FabricaApiBaseDatos : FabricaApi
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("DatosPrueba:Conjunto", "BaseDatos");
    }
}

public class DatosBaseDatosTests(FabricaApiBaseDatos api) : IClassFixture<FabricaApiBaseDatos>
{
    private const string Pass = DatosBaseDatos.PasswordPruebas;

    private static async Task<string[]> AsuntosAsync(HttpClient cliente, string buzon, string lista)
    {
        var pagina = await cliente.GetFromJsonAsync<JsonElement>($"/api/{buzon}/{lista}?tamano=100");
        return pagina.GetProperty("elementos").EnumerateArray().Select(m => m.GetProperty("asunto").GetString()!).ToArray();
    }

    [Theory]
    [InlineData("laura.martin@amason.com", Rol.JefeAdministracion, true)]
    [InlineData("carlos.ruiz@amason.com", Rol.Ceo, true)]
    [InlineData("elena.gomez@amason.com", Rol.JefeLogistica, true)]
    [InlineData("ana.torres@amason.com", Rol.Compras, true)]
    [InlineData("raul.moreno@amason.com", Rol.Contabilidad, false)]
    [InlineData("javier.lopez@amason.com", Rol.Repartidor, false)]
    public async Task Las_cuentas_de_la_BD_entran_con_su_rol_y_permiso(string email, Rol rol, bool externo)
    {
        var cliente = await api.ClienteWebAsync(email, Pass);
        var yo = await cliente.GetFromJsonAsync<JsonElement>("/api/auth/yo");

        Assert.Equal(rol.ToString(), yo.GetProperty("rol").GetString());
        Assert.Equal(externo, yo.GetProperty("puedeEnviarExterno").GetBoolean());
    }

    [Fact]
    public async Task Solo_laura_carlos_y_elena_han_cambiado_ya_la_contrasena()
    {
        var laura = await api.ClienteWebAsync("laura.martin@amason.com", Pass);
        var pablo = await api.ClienteWebAsync("pablo.sanchez@amason.com", Pass);

        Assert.False((await laura.GetFromJsonAsync<JsonElement>("/api/auth/yo")).GetProperty("debeCambiarPassword").GetBoolean());
        Assert.True((await pablo.GetFromJsonAsync<JsonElement>("/api/auth/yo")).GetProperty("debeCambiarPassword").GetBoolean());
    }

    [Theory]
    [InlineData("david.ortiz@amason.com")]   // dado de baja
    [InlineData("estancoperez@hotmail.com")] // punto de recogida sin aceptar
    public async Task No_entran_las_cuentas_de_baja_ni_los_puntos_sin_aceptar(string email)
    {
        var respuesta = await api.CrearCliente().PostAsJsonAsync("/api/auth/login", new { email, password = Pass });
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Cada_uno_ve_sus_correos_de_la_BD()
    {
        var laura = await api.ClienteWebAsync("laura.martin@amason.com", Pass);
        var carlos = await api.ClienteWebAsync("carlos.ruiz@amason.com", Pass);
        var elena = await api.ClienteWebAsync("elena.gomez@amason.com", Pass);

        Assert.Contains("Re: Rutas de la semana", await AsuntosAsync(carlos, "interno", "recibidos"));
        Assert.Contains("Rutas de la semana", await AsuntosAsync(elena, "interno", "recibidos"));
        // Transportes Rápidos sigue pendiente, pero escribió a +elena.gomez: le llega
        Assert.Contains("Propuesta de colaboración", await AsuntosAsync(elena, "externo", "recibidos"));
        Assert.Contains("Factura de mi pedido", await AsuntosAsync(laura, "externo", "recibidos"));
        Assert.Contains("Cambio de dirección", await AsuntosAsync(laura, "externo", "recibidos"));
        Assert.Contains("Re: Factura de mi pedido", await AsuntosAsync(laura, "externo", "enviados"));
        // Privacidad: el CEO no ve los correos externos de Laura
        Assert.DoesNotContain("Factura de mi pedido", await AsuntosAsync(carlos, "externo", "recibidos"));
    }

    [Fact]
    public void La_lista_de_confianza_es_la_de_la_BD()
    {
        var estados = api.ConBd(db => db.ContactosExternos.ToDictionary(c => c.Email, c => c.Estado));

        Assert.Equal(EstadoContacto.Aprobado, estados["ventas@distribucionesiberia.es"]);
        Assert.Equal(EstadoContacto.Pendiente, estados["soporte@transportesrapidos.es"]);
        Assert.Equal(EstadoContacto.Rechazado, estados["info@publicidadmasiva.com"]);
        Assert.Equal(EstadoContacto.Revocado, estados["pedidos@proveedorviejo.es"]);
        Assert.Equal(EstadoContacto.Aprobado, estados["papeleriasol@gmail.com"]);
        Assert.Equal(EstadoContacto.Pendiente, estados["kioscoluna.mad@gmail.com"]);
    }
}
