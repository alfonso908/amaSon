using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Amason.Api.Data;

namespace Amason.Api.Tests;

public class AuthTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Pass = DatosPrueba.PasswordPruebas;
    private const string PassNueva = "OtraClave456!";

    private static object Credenciales(string email, string password = Pass) => new { email, password };

    // ---------- Sin sesión ----------

    [Theory]
    [InlineData("/api/auth/yo")]
    [InlineData("/api/webmail/destinatario?email=juan@amason.com")]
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

        var login = await cliente.PostAsJsonAsync("/api/auth/login", Credenciales("juan@amason.com"));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var yo = await cliente.GetFromJsonAsync<JsonElement>("/api/auth/yo");
        Assert.Equal("Juan Pérez", yo.GetProperty("nombre").GetString());
        Assert.Equal("Logistica", yo.GetProperty("rol").GetString());
        Assert.True(yo.GetProperty("puedeEnviarExterno").GetBoolean());
        Assert.False(yo.GetProperty("debeCambiarPassword").GetBoolean());
    }

    [Fact]
    public async Task Logout_cierra_la_sesion()
    {
        var cliente = fabrica.CrearCliente();
        await cliente.PostAsJsonAsync("/api/auth/login", Credenciales("juan@amason.com"));

        var logout = await cliente.PostAsync("/api/auth/logout", null);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);

        var yo = await cliente.GetAsync("/api/auth/yo");
        Assert.Equal(HttpStatusCode.Unauthorized, yo.StatusCode);
    }

    [Theory]
    [InlineData("Juan@Amason.com")]
    [InlineData("  JUAN@AMASON.COM  ")]
    public async Task Se_puede_entrar_con_mayusculas_y_espacios(string email)
    {
        var respuesta = await fabrica.CrearCliente().PostAsJsonAsync("/api/auth/login", Credenciales(email));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    [Fact]
    public async Task Punto_de_recogida_validado_entra_con_su_correo_personal()
    {
        var cliente = fabrica.CrearCliente();
        var login = await cliente.PostAsJsonAsync("/api/auth/login", Credenciales("punto.norte@example.com"));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var yo = await cliente.GetFromJsonAsync<JsonElement>("/api/auth/yo");
        Assert.Equal("PuntoRecogida", yo.GetProperty("rol").GetString());
    }

    // ---------- App: JWT ----------

    [Fact]
    public async Task Token_jwt_permite_ver_quien_soy_sin_cookies()
    {
        var cliente = fabrica.CrearCliente(conCookies: false);

        var respuesta = await cliente.PostAsJsonAsync("/api/auth/token", Credenciales("laura@amason.com"));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var token = await LeerToken(respuesta);

        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var yo = await cliente.GetFromJsonAsync<JsonElement>("/api/auth/yo");
        Assert.Equal("JefeAdministracion", yo.GetProperty("rol").GetString());
    }

    [Fact]
    public async Task Repartidor_entra_en_la_app()
    {
        var respuesta = await fabrica.CrearCliente(conCookies: false)
            .PostAsJsonAsync("/api/auth/token", Credenciales("pedro@amason.com"));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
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
        var respuesta = await fabrica.CrearCliente().PostAsJsonAsync(url, Credenciales("elena@amason.com", "incorrecta"));
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("antiguo@amason.com")]        // empleado dado de baja
    [InlineData("punto.centro@example.com")]  // punto de recogida que el admin aún no ha aceptado
    [InlineData("pepe@amason.com")]           // no existe
    [InlineData("amason.empresa@gmail.com")]  // la cuenta de Gmail de la empresa no es un usuario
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
            await cliente.PostAsJsonAsync("/api/auth/login", Credenciales("juan@amason.com", "incorrecta"));

        // Ahora ni con la contraseña buena: el mismo 401 de siempre, sin decir que está bloqueada.
        var respuesta = await cliente.PostAsJsonAsync("/api/auth/login", Credenciales("juan@amason.com"));
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // ---------- Primer acceso: contraseña provisional ----------
    // Cada test usa su propia fábrica porque cambia la contraseña de nuevo@amason.com.

    [Fact]
    public async Task Con_password_provisional_solo_se_puede_cambiar_la_password()
    {
        using var fabricaPropia = new FabricaApi();
        var cliente = fabricaPropia.CrearCliente();

        var login = await cliente.PostAsJsonAsync("/api/auth/login", Credenciales("nuevo@amason.com"));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        // "yo" funciona y avisa a la web de que tiene que cambiarla...
        var yo = await cliente.GetFromJsonAsync<JsonElement>("/api/auth/yo");
        Assert.True(yo.GetProperty("debeCambiarPassword").GetBoolean());

        // ...pero todo lo demás está cerrado.
        var bloqueado = await cliente.GetAsync("/api/webmail/destinatario?email=juan@amason.com");
        Assert.Equal(HttpStatusCode.Forbidden, bloqueado.StatusCode);

        var cambio = await cliente.PostAsJsonAsync("/api/auth/cambiar-password",
            new { passwordActual = Pass, passwordNueva = PassNueva });
        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);

        // Con la cookie renovada ya puede usar el resto de la API.
        var permitido = await cliente.GetAsync("/api/webmail/destinatario?email=juan@amason.com");
        Assert.Equal(HttpStatusCode.OK, permitido.StatusCode);

        // La contraseña provisional ya no sirve; la nueva sí.
        var conVieja = await fabricaPropia.CrearCliente().PostAsJsonAsync("/api/auth/login", Credenciales("nuevo@amason.com"));
        Assert.Equal(HttpStatusCode.Unauthorized, conVieja.StatusCode);
        var conNueva = await fabricaPropia.CrearCliente().PostAsJsonAsync("/api/auth/login", Credenciales("nuevo@amason.com", PassNueva));
        Assert.Equal(HttpStatusCode.OK, conNueva.StatusCode);
    }

    [Fact]
    public async Task Con_jwt_el_cambio_de_password_devuelve_un_token_nuevo()
    {
        using var fabricaPropia = new FabricaApi();
        var cliente = fabricaPropia.CrearCliente(conCookies: false);

        var tokenProvisional = await LeerToken(
            await cliente.PostAsJsonAsync("/api/auth/token", Credenciales("nuevo@amason.com")));
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenProvisional);

        Assert.Equal(HttpStatusCode.Forbidden,
            (await cliente.GetAsync("/api/webmail/destinatario?email=juan@amason.com")).StatusCode);

        var cambio = await cliente.PostAsJsonAsync("/api/auth/cambiar-password",
            new { passwordActual = Pass, passwordNueva = PassNueva });
        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);

        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LeerToken(cambio));
        Assert.Equal(HttpStatusCode.OK,
            (await cliente.GetAsync("/api/webmail/destinatario?email=juan@amason.com")).StatusCode);

        // El token anterior ya no vale para nada (cambió el sello de seguridad).
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokenProvisional);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/auth/yo")).StatusCode);
    }

    [Fact]
    public async Task Cambiar_la_password_cierra_las_otras_sesiones()
    {
        using var fabricaPropia = new FabricaApi();
        var movil = await fabricaPropia.ClienteAppAsync("nuevo@amason.com");
        var web = await fabricaPropia.ClienteWebAsync("nuevo@amason.com");

        var cambio = await web.PostAsJsonAsync("/api/auth/cambiar-password",
            new { passwordActual = Pass, passwordNueva = PassNueva });
        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await web.GetAsync("/api/auth/yo")).StatusCode);          // la que la cambió sigue
        Assert.Equal(HttpStatusCode.Unauthorized, (await movil.GetAsync("/api/auth/yo")).StatusCode); // las demás, fuera
    }

    [Fact]
    public async Task Un_token_sin_sello_de_seguridad_no_vale()
    {
        // Un JWT firmado con nuestra clave pero sin sello (como los que se generaban antes): fuera.
        using var fabricaPropia = new FabricaApi();
        var opciones = new Amason.Api.Auth.OpcionesJwt
        {
            Clave = "SOLO-DESARROLLO-clave-de-pruebas-amason-no-usar-en-produccion"
        };
        var juan = fabricaPropia.ConBd(db => db.Usuarios.Single(u => u.Email == "juan@amason.com"));
        juan.SecurityStamp = null;
        var (token, _) = new Amason.Api.Auth.GeneradorJwt(Microsoft.Extensions.Options.Options.Create(opciones)).Generar(juan);

        var cliente = fabricaPropia.CrearCliente(conCookies: false);
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/auth/yo")).StatusCode);
    }

    [Theory]
    [InlineData("incorrecta", PassNueva)]  // la contraseña actual no es esa
    [InlineData(Pass, Pass)]               // la nueva es igual que la actual
    [InlineData(Pass, "corta")]            // no cumple las reglas de Identity
    public async Task Cambio_de_password_no_valido_devuelve_400(string actual, string nueva)
    {
        using var fabricaPropia = new FabricaApi();
        var cliente = fabricaPropia.CrearCliente();
        await cliente.PostAsJsonAsync("/api/auth/login", Credenciales("nuevo@amason.com"));

        var cambio = await cliente.PostAsJsonAsync("/api/auth/cambiar-password",
            new { passwordActual = actual, passwordNueva = nueva });
        Assert.Equal(HttpStatusCode.BadRequest, cambio.StatusCode);

        // Sigue teniendo que cambiarla.
        var yo = await cliente.GetFromJsonAsync<JsonElement>("/api/auth/yo");
        Assert.True(yo.GetProperty("debeCambiarPassword").GetBoolean());
    }

    private static async Task<string> LeerToken(HttpResponseMessage respuesta)
    {
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        var token = cuerpo.GetProperty("token").GetString();
        Assert.False(string.IsNullOrEmpty(token));
        return token!;
    }
}
