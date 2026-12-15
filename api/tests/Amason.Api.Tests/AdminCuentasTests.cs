using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Amason.Api.Data;

namespace Amason.Api.Tests;

// Paso 2: el jefe de administración gestiona las cuentas amaSón.
// Los tests que modifican una cuenta crean la suya propia, para no estropear a los demás.
public class AdminCuentasTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Pass = DatosPrueba.PasswordPruebas;
    private const string Admin = "laura@amason.com";
    private const string PassInicial = "Inicial123!";
    private const string PassPropia = "Propia456!";

    // ---------- Quién puede entrar en el panel ----------

    [Theory]
    [InlineData("/api/admin/cuentas")]
    [InlineData("/api/admin/cuentas/opciones")]
    [InlineData("/api/admin/puntos")]
    public async Task Sin_sesion_el_panel_devuelve_401(string url)
    {
        var respuesta = await fabrica.CrearCliente().GetAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("juan@amason.com", "/api/admin/cuentas")]          // Logística
    [InlineData("elena@amason.com", "/api/admin/cuentas")]         // la CEO tampoco: es cosa de administración
    [InlineData("pedro@amason.com", "/api/admin/cuentas")]         // repartidor
    [InlineData("punto.norte@example.com", "/api/admin/cuentas")]  // punto de recogida
    [InlineData("juan@amason.com", "/api/admin/puntos")]
    [InlineData("punto.norte@example.com", "/api/admin/puntos")]
    public async Task Solo_el_jefe_de_administracion_entra_en_el_panel(string email, string url)
    {
        var cliente = await fabrica.ClienteWebAsync(email);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Sin_rol_de_admin_no_se_puede_crear_ni_desactivar_cuentas()
    {
        var cliente = await fabrica.ClienteWebAsync("juan@amason.com");
        var crear = await cliente.PostAsJsonAsync("/api/admin/cuentas", NuevaCuenta(UsuarioUnico()));
        var desactivar = await cliente.PostAsync($"/api/admin/cuentas/{IdDe("ana@amason.com")}/desactivar", null);

        Assert.Equal(HttpStatusCode.Forbidden, crear.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, desactivar.StatusCode);
        Assert.True(fabrica.ConBd(db => db.Usuarios.Single(u => u.Email == "ana@amason.com").Activo));
    }

    [Fact]
    public async Task El_jefe_de_administracion_entra_tambien_desde_la_app()
    {
        var app = await fabrica.ClienteAppAsync(Admin);
        Assert.Equal(HttpStatusCode.OK, (await app.GetAsync("/api/admin/cuentas")).StatusCode);
    }

    // ---------- Consultar ----------

    [Fact]
    public async Task Opciones_da_los_roles_y_departamentos_para_el_formulario()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var opciones = await admin.GetFromJsonAsync<JsonElement>("/api/admin/cuentas/opciones");

        var roles = opciones.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ToList();
        Assert.Contains("Repartidor", roles);
        Assert.DoesNotContain("PuntoRecogida", roles); // se dan de alta con su formulario
        Assert.Equal(6, opciones.GetProperty("departamentos").GetArrayLength());
    }

    [Fact]
    public async Task Listar_devuelve_dtos_sin_datos_internos()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var respuesta = await admin.GetAsync("/api/admin/cuentas");
        var texto = await respuesta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains("juan@amason.com", texto);
        Assert.DoesNotContain("passwordHash", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securityStamp", texto, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Listar_filtra_por_tipo_y_por_activo()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);

        var puntos = await admin.GetFromJsonAsync<JsonElement[]>("/api/admin/cuentas?tipo=Personal");
        Assert.NotEmpty(puntos!);
        Assert.All(puntos!, c => Assert.Equal("PuntoRecogida", c.GetProperty("rol").GetString()));

        var bajas = await admin.GetFromJsonAsync<JsonElement[]>("/api/admin/cuentas?activo=false");
        Assert.Contains(bajas!, c => c.GetProperty("email").GetString() == "antiguo@amason.com");
        Assert.All(bajas!, c => Assert.False(c.GetProperty("activo").GetBoolean()));
    }

    [Fact]
    public async Task Cuenta_que_no_existe_devuelve_404()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/api/admin/cuentas/99999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync("/api/admin/cuentas/99999/desactivar", null)).StatusCode);
    }

    // ---------- Crear ----------

    [Fact]
    public async Task Crear_cuenta_con_password_provisional()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var usuario = UsuarioUnico();

        var respuesta = await admin.PostAsJsonAsync("/api/admin/cuentas",
            NuevaCuenta(usuario, departamento: "logistica", puedeEnviarExterno: true));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);

        var cuenta = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal($"{usuario}@amason.com", cuenta.GetProperty("email").GetString());
        Assert.Equal(usuario, cuenta.GetProperty("etiquetaCorreo").GetString());
        Assert.Equal("Logística", cuenta.GetProperty("departamento").GetString()); // nombre oficial
        Assert.Equal("Amason", cuenta.GetProperty("tipo").GetString());
        Assert.True(cuenta.GetProperty("puedeEnviarExterno").GetBoolean());
        Assert.True(cuenta.GetProperty("debeCambiarPassword").GetBoolean());

        // Ya puede entrar, pero solo para cambiar la contraseña provisional.
        var empleado = await fabrica.ClienteWebAsync($"{usuario}@amason.com", PassInicial);
        Assert.Equal(HttpStatusCode.Forbidden, (await empleado.GetAsync("/api/webmail/destinatario?email=juan@amason.com")).StatusCode);
        var cambio = await empleado.PostAsJsonAsync("/api/auth/cambiar-password",
            new { passwordActual = PassInicial, passwordNueva = PassPropia });
        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await empleado.GetAsync("/api/webmail/destinatario?email=juan@amason.com")).StatusCode);
    }

    [Fact]
    public async Task Crear_acepta_el_email_completo_en_mayusculas()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var usuario = UsuarioUnico();

        var respuesta = await admin.PostAsJsonAsync("/api/admin/cuentas", NuevaCuenta($"  {usuario.ToUpperInvariant()}@Amason.com "));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var cuenta = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal($"{usuario}@amason.com", cuenta.GetProperty("email").GetString());
    }

    [Theory]
    [InlineData("juan+ventas", "Logistica", "Logística", PassInicial)]       // "+" no vale en la etiqueta
    [InlineData("pepe@gmail.com", "Logistica", "Logística", PassInicial)]    // no es @amason.com
    [InlineData(".pepe", "Logistica", "Logística", PassInicial)]
    [InlineData("josé", "Logistica", "Logística", PassInicial)]              // tildes no
    [InlineData("pepe", "PuntoRecogida", "Logística", PassInicial)]          // los puntos usan su formulario
    [InlineData("pepe", "Logistica", "Marketing", PassInicial)]              // departamento que no existe
    [InlineData("pepe", "Logistica", "Logística", "corta")]                  // contraseña que no cumple las reglas
    [InlineData("pepe", "Inventado", "Logística", PassInicial)]              // rol que no existe
    public async Task Crear_con_datos_no_validos_devuelve_400(string usuario, string rol, string departamento, string password)
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var respuesta = await admin.PostAsJsonAsync("/api/admin/cuentas", new
        {
            usuario, nombre = "Pepe Prueba", rol, departamento, puedeEnviarExterno = false, passwordInicial = password
        });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.False(fabrica.ConBd(db => db.Usuarios.Any(u => u.Email == "pepe@amason.com")));
    }

    [Fact]
    public async Task Crear_sin_rol_devuelve_400_y_no_crea_un_ceo()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var usuario = UsuarioUnico();
        var respuesta = await admin.PostAsJsonAsync("/api/admin/cuentas", new
        {
            usuario, nombre = "Sin Rol", departamento = "Logística", passwordInicial = PassInicial
        });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.False(fabrica.ConBd(db => db.Usuarios.Any(u => u.EtiquetaCorreo == usuario)));
    }

    [Fact]
    public async Task La_password_que_no_vale_se_explica_en_espanol()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var respuesta = await admin.PostAsJsonAsync("/api/admin/cuentas", NuevaCuenta(UsuarioUnico(), password: "sinnumeros"));
        var texto = await respuesta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("La contraseña debe tener al menos un número", texto);
    }

    [Theory]
    [InlineData("juan")]       // ya existe
    [InlineData("JUAN")]
    [InlineData("antiguo")]    // dado de baja: su etiqueta no se reutiliza
    public async Task Crear_un_usuario_que_existe_o_existio_devuelve_409(string usuario)
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var respuesta = await admin.PostAsJsonAsync("/api/admin/cuentas", NuevaCuenta(usuario));
        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
    }

    // ---------- Modificar ----------

    [Fact]
    public async Task Modificar_cambia_solo_lo_que_se_envia()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var (id, _) = await CrearCuentaListaAsync(admin, puedeEnviarExterno: true);

        var respuesta = await admin.PatchAsJsonAsync($"/api/admin/cuentas/{id}",
            new { puedeEnviarExterno = false, departamento = "Compras" });
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);

        var cuenta = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(cuenta.GetProperty("puedeEnviarExterno").GetBoolean());
        Assert.Equal("Compras", cuenta.GetProperty("departamento").GetString());
        Assert.Equal("Logistica", cuenta.GetProperty("rol").GetString()); // no se envió: no cambia
        Assert.Equal("Cuenta De Prueba", cuenta.GetProperty("nombre").GetString());
    }

    [Fact]
    public async Task Cambiar_el_rol_cierra_las_sesiones_y_al_volver_tiene_el_rol_nuevo()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var (id, email) = await CrearCuentaListaAsync(admin);
        var web = await fabrica.ClienteWebAsync(email, PassPropia);
        var app = await fabrica.ClienteAppAsync(email, PassPropia);

        var cambio = await admin.PatchAsJsonAsync($"/api/admin/cuentas/{id}", new { rol = "JefeLogistica" });
        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await web.GetAsync("/api/auth/yo")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.GetAsync("/api/auth/yo")).StatusCode);

        var deNuevo = await fabrica.ClienteWebAsync(email, PassPropia);
        var yo = await deNuevo.GetFromJsonAsync<JsonElement>("/api/auth/yo");
        Assert.Equal("JefeLogistica", yo.GetProperty("rol").GetString());
    }

    [Fact]
    public async Task Cambiar_otros_datos_no_cierra_las_sesiones()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var (id, email) = await CrearCuentaListaAsync(admin);
        var web = await fabrica.ClienteWebAsync(email, PassPropia);

        await admin.PatchAsJsonAsync($"/api/admin/cuentas/{id}", new { nombre = "Nombre Nuevo", puedeEnviarExterno = true });

        Assert.Equal(HttpStatusCode.OK, (await web.GetAsync("/api/auth/yo")).StatusCode);
    }

    [Theory]
    [InlineData("{\"rol\":\"PuntoRecogida\"}")]
    [InlineData("{\"departamento\":\"Marketing\"}")]
    [InlineData("{\"nombre\":\"\"}")]
    public async Task Modificar_con_datos_no_validos_devuelve_400(string json)
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var (id, _) = await CrearCuentaListaAsync(admin);

        var respuesta = await admin.PatchAsync($"/api/admin/cuentas/{id}",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task A_un_punto_de_recogida_solo_se_le_cambia_el_nombre()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var idPunto = IdDe("punto.norte@example.com");

        var rol = await admin.PatchAsJsonAsync($"/api/admin/cuentas/{idPunto}", new { rol = "Logistica" });
        var externo = await admin.PatchAsJsonAsync($"/api/admin/cuentas/{idPunto}", new { puedeEnviarExterno = true });

        Assert.Equal(HttpStatusCode.BadRequest, rol.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, externo.StatusCode);
        Assert.False(fabrica.ConBd(db => db.Usuarios.Single(u => u.Id == idPunto).PuedeEnviarExterno));
    }

    [Fact]
    public async Task El_email_no_se_puede_cambiar()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var (id, email) = await CrearCuentaListaAsync(admin);

        // El DTO no tiene email: el campo se ignora.
        await admin.PatchAsJsonAsync($"/api/admin/cuentas/{id}", new { email = "otro@amason.com", etiquetaCorreo = "otro" });

        var cuenta = await admin.GetFromJsonAsync<JsonElement>($"/api/admin/cuentas/{id}");
        Assert.Equal(email, cuenta.GetProperty("email").GetString());
        Assert.Equal(email.Split('@')[0], cuenta.GetProperty("etiquetaCorreo").GetString());
    }

    // ---------- Desactivar y reactivar ----------

    [Fact]
    public async Task Desactivar_cierra_las_sesiones_de_la_web_y_de_la_app_al_momento()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var (id, email) = await CrearCuentaListaAsync(admin);
        var web = await fabrica.ClienteWebAsync(email, PassPropia);
        var app = await fabrica.ClienteAppAsync(email, PassPropia);
        Assert.Equal(HttpStatusCode.OK, (await web.GetAsync("/api/auth/yo")).StatusCode);

        var baja = await admin.PostAsync($"/api/admin/cuentas/{id}/desactivar", null);
        Assert.Equal(HttpStatusCode.OK, baja.StatusCode);
        Assert.False((await baja.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("activo").GetBoolean());

        Assert.Equal(HttpStatusCode.Unauthorized, (await web.GetAsync("/api/auth/yo")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.GetAsync("/api/auth/yo")).StatusCode);
        var login = await fabrica.CrearCliente().PostAsJsonAsync("/api/auth/login", new { email, password = PassPropia });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task Un_administrador_dado_de_baja_pierde_el_panel_al_momento()
    {
        // Laura da de alta a otro jefe de administración, que entra en el panel...
        var laura = await fabrica.ClienteWebAsync(Admin);
        var (id, email) = await CrearCuentaListaAsync(laura, rol: "JefeAdministracion");
        var otroAdminWeb = await fabrica.ClienteWebAsync(email, PassPropia);
        var otroAdminApp = await fabrica.ClienteAppAsync(email, PassPropia);
        Assert.Equal(HttpStatusCode.OK, (await otroAdminWeb.GetAsync("/api/admin/cuentas")).StatusCode);

        // ...y lo da de baja: con su cookie o su token ya no puede tocar ninguna cuenta.
        await laura.PostAsync($"/api/admin/cuentas/{id}/desactivar", null);

        Assert.Equal(HttpStatusCode.Unauthorized, (await otroAdminWeb.GetAsync("/api/admin/cuentas")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await otroAdminApp.PostAsync($"/api/admin/cuentas/{IdDe("juan@amason.com")}/desactivar", null)).StatusCode);
        Assert.True(fabrica.ConBd(db => db.Usuarios.Single(u => u.Email == "juan@amason.com").Activo));
    }

    [Fact]
    public async Task Reactivar_deja_volver_a_entrar()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var (id, email) = await CrearCuentaListaAsync(admin);
        await admin.PostAsync($"/api/admin/cuentas/{id}/desactivar", null);

        var alta = await admin.PostAsync($"/api/admin/cuentas/{id}/reactivar", null);
        Assert.Equal(HttpStatusCode.OK, alta.StatusCode);

        var login = await fabrica.CrearCliente().PostAsJsonAsync("/api/auth/login", new { email, password = PassPropia });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Una_sesion_caducada_no_impide_volver_a_entrar()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var (id, email) = await CrearCuentaListaAsync(admin);
        var web = await fabrica.ClienteWebAsync(email, PassPropia);
        await admin.PostAsync($"/api/admin/cuentas/{id}/desactivar", null);
        await admin.PostAsync($"/api/admin/cuentas/{id}/reactivar", null);

        // El mismo navegador, con la cookie vieja, puede hacer login de nuevo.
        var login = await web.PostAsJsonAsync("/api/auth/login", new { email, password = PassPropia });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await web.GetAsync("/api/auth/yo")).StatusCode);
    }

    [Fact]
    public async Task El_admin_no_puede_darse_de_baja_ni_quitarse_el_rol_ni_restablecer_su_password()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var yo = IdDe(Admin);

        var baja = await admin.PostAsync($"/api/admin/cuentas/{yo}/desactivar", null);
        var rol = await admin.PatchAsJsonAsync($"/api/admin/cuentas/{yo}", new { rol = "Logistica" });
        var reset = await admin.PostAsJsonAsync($"/api/admin/cuentas/{yo}/restablecer-password", new { passwordNueva = "Nueva789!" });

        Assert.Equal(HttpStatusCode.BadRequest, baja.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, rol.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/admin/cuentas")).StatusCode); // sigue dentro
    }

    // ---------- Restablecer la contraseña ----------

    [Fact]
    public async Task Restablecer_password_cierra_sesiones_desbloquea_y_obliga_a_cambiarla()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var (id, email) = await CrearCuentaListaAsync(admin);
        var web = await fabrica.ClienteWebAsync(email, PassPropia);

        // Se le olvida y bloquea la cuenta
        for (var i = 0; i < 5; i++)
            await fabrica.CrearCliente().PostAsJsonAsync("/api/auth/login", new { email, password = "incorrecta" });
        var bloqueada = await admin.GetFromJsonAsync<JsonElement>($"/api/admin/cuentas/{id}");
        Assert.True(bloqueada.GetProperty("bloqueada").GetBoolean());

        var reset = await admin.PostAsJsonAsync($"/api/admin/cuentas/{id}/restablecer-password", new { passwordNueva = "Temporal789!" });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        var cuenta = await reset.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(cuenta.GetProperty("debeCambiarPassword").GetBoolean());
        Assert.False(cuenta.GetProperty("bloqueada").GetBoolean());

        Assert.Equal(HttpStatusCode.Unauthorized, (await web.GetAsync("/api/auth/yo")).StatusCode);
        var conVieja = await fabrica.CrearCliente().PostAsJsonAsync("/api/auth/login", new { email, password = PassPropia });
        Assert.Equal(HttpStatusCode.Unauthorized, conVieja.StatusCode);

        var conNueva = await fabrica.ClienteWebAsync(email, "Temporal789!");
        var yo = await conNueva.GetFromJsonAsync<JsonElement>("/api/auth/yo");
        Assert.True(yo.GetProperty("debeCambiarPassword").GetBoolean());
    }

    [Fact]
    public async Task Restablecer_con_una_password_que_no_vale_devuelve_400_y_no_cambia_nada()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var (id, email) = await CrearCuentaListaAsync(admin);

        var reset = await admin.PostAsJsonAsync($"/api/admin/cuentas/{id}/restablecer-password", new { passwordNueva = "corta" });
        Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);

        var login = await fabrica.CrearCliente().PostAsJsonAsync("/api/auth/login", new { email, password = PassPropia });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    // ---------- Ayudas ----------

    private static string UsuarioUnico() => "t" + Guid.NewGuid().ToString("N")[..12];

    private static object NuevaCuenta(string usuario, string departamento = "Logística",
        bool puedeEnviarExterno = false, string password = PassInicial, string rol = "Logistica") => new
        {
            usuario,
            nombre = "Cuenta De Prueba",
            rol,
            departamento,
            puedeEnviarExterno,
            passwordInicial = password
        };

    // Crea una cuenta y hace el primer acceso (cambia la contraseña provisional por PassPropia).
    private async Task<(int Id, string Email)> CrearCuentaListaAsync(HttpClient admin,
        bool puedeEnviarExterno = false, string rol = "Logistica")
    {
        var usuario = UsuarioUnico();
        var respuesta = await admin.PostAsJsonAsync("/api/admin/cuentas",
            NuevaCuenta(usuario, puedeEnviarExterno: puedeEnviarExterno, rol: rol));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var id = (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var email = $"{usuario}@amason.com";

        var empleado = await fabrica.ClienteWebAsync(email, PassInicial);
        var cambio = await empleado.PostAsJsonAsync("/api/auth/cambiar-password",
            new { passwordActual = PassInicial, passwordNueva = PassPropia });
        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);
        return (id, email);
    }

    private int IdDe(string email) => fabrica.ConBd(db => db.Usuarios.Single(u => u.Email == email).Id);
}
