using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Amason.Api.Data;

namespace Amason.Api.Tests;

public class AuthTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Pass = DatosPrueba.PasswordPruebas;

    private static object Credenciales(string email, string password = Pass) => new { email, password };

    // ---------- Sin sesión ----------

    [Theory]
    [InlineData("/api/auth/yo")]
    [InlineData("/api/webmail/destinatario?email=juan.amason@gmail.com")]
    public async Task Sin_sesion_devuelve_401(string url)
    {
        var respuesta = await fabrica.CrearCliente().GetAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // ---------- Web: cookie ----------

    [Fact]
    public async Task Login_web_crea_cookie_y_permite_ver_quien_soy()
    {
        var cliente = fabrica.CrearCliente();

        var login = await cliente.PostAsJsonAsync("/api/auth/login", Credenciales("juan.amason@gmail.com"));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var yo = await cliente.GetFromJsonAsync<JsonElement>("/api/auth/yo");
        Assert.Equal("Juan Pérez", yo.GetProperty("nombre").GetString());
        Assert.Equal("Logistica", yo.GetProperty("rol").GetString());
    }

    [Fact]
    public async Task Logout_cierra_la_sesion()
    {
        var cliente = fabrica.CrearCliente();
        await cliente.PostAsJsonAsync("/api/auth/login", Credenciales("juan.amason@gmail.com"));

        var logout = await cliente.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var yo = await cliente.GetAsync("/api/auth/yo");
        Assert.Equal(HttpStatusCode.Unauthorized, yo.StatusCode);
    }

    [Fact]
    public async Task Se_puede_entrar_con_puntos_mayusculas_y_mas()
    {
        var respuesta = await fabrica.CrearCliente()
            .PostAsJsonAsync("/api/auth/login", Credenciales("Juan.Amason+Logistica@Gmail.com"));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    // ---------- App: JWT ----------

    [Fact]
    public async Task Token_jwt_permite_ver_quien_soy_sin_cookies()
    {
        var cliente = fabrica.CrearCliente(conCookies: false);

        var respuesta = await cliente.PostAsJsonAsync("/api/auth/token", Credenciales("laura.amason@gmail.com"));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        var token = cuerpo.GetProperty("token").GetString();
        Assert.False(string.IsNullOrEmpty(token));

        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var yo = await cliente.GetFromJsonAsync<JsonElement>("/api/auth/yo");
        Assert.Equal("JefeAdministracion", yo.GetProperty("rol").GetString());
    }

    [Fact]
    public async Task Token_falso_devuelve_401()
    {
        var cliente = fabrica.CrearCliente(conCookies: false);
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "esto.no.vale");

        var respuesta = await cliente.GetAsync("/api/auth/yo");
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // ---------- Casos que NO deben entrar ----------

    [Theory]
    [InlineData("/api/auth/login")]
    [InlineData("/api/auth/token")]
    public async Task Contrasena_incorrecta_devuelve_401(string url)
    {
        var respuesta = await fabrica.CrearCliente().PostAsJsonAsync(url, Credenciales("amason.empresa@gmail.com", "incorrecta"));
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("antiguo.amason@gmail.com")]  // empleado dado de baja
    [InlineData("punto.centro@example.com")]  // punto de recogida sin validar
    [InlineData("pepe.amason@gmail.com")]     // no existe
    [InlineData("esto no es un email")]
    public async Task Usuarios_no_permitidos_no_entran(string email)
    {
        var respuesta = await fabrica.CrearCliente().PostAsJsonAsync("/api/auth/login", Credenciales(email));
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Tras_5_intentos_fallidos_la_cuenta_se_bloquea()
    {
        // Fábrica propia (BD aparte) para no dejar bloqueado a un usuario que usan otros tests.
        using var fabricaPropia = new FabricaApi();
        var cliente = fabricaPropia.CrearCliente();

        for (var i = 0; i < 5; i++)
            await cliente.PostAsJsonAsync("/api/auth/login", Credenciales("juan.amason@gmail.com", "incorrecta"));

        // Ahora ni con la contraseña buena: el mismo 401 de siempre, sin decir que está bloqueada.
        var respuesta = await cliente.PostAsJsonAsync("/api/auth/login", Credenciales("juan.amason@gmail.com"));
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // ---------- Con sesión, el control de correos funciona ----------

    [Fact]
    public async Task Con_sesion_se_puede_comprobar_un_destinatario()
    {
        var cliente = fabrica.CrearCliente();
        await cliente.PostAsJsonAsync("/api/auth/login", Credenciales("juan.amason@gmail.com"));

        var r = await cliente.GetFromJsonAsync<JsonElement>("/api/webmail/destinatario?email=cliente.aprobado@example.com");
        Assert.Equal("ExternoAprobado", r.GetProperty("tipo").GetString());
    }
}
