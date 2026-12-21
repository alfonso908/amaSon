using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Amason.Api.Data;
using Amason.Api.Domain;

namespace Amason.Api.Tests;

// Paso 2: los puntos de recogida piden el alta con un formulario público y el admin los acepta o rechaza.
public class PuntosRecogidaTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Admin = "laura@amason.com";
    private const string PassPunto = "MiPunto123!";

    // ---------- Formulario público ----------

    [Fact]
    public async Task La_solicitud_crea_un_punto_pendiente_que_aun_no_puede_entrar()
    {
        var email = EmailUnico();
        var respuesta = await fabrica.CrearCliente().PostAsJsonAsync("/api/puntos/solicitud", Solicitud(email));

        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(email));

        var admin = await fabrica.ClienteWebAsync(Admin);
        var pendientes = await admin.GetFromJsonAsync<JsonElement[]>("/api/admin/puntos?estado=Pendiente");
        var punto = Assert.Single(pendientes!, p => p.GetProperty("email").GetString() == email);
        Assert.Equal("Bar La Esquina", punto.GetProperty("nombreComercial").GetString());
        Assert.Equal("Pendiente", punto.GetProperty("estado").GetString());

        var usuario = fabrica.ConBd(db => db.Usuarios.Single(u => u.Email == email));
        Assert.Equal(Rol.PuntoRecogida, usuario.Rol);
        Assert.Equal(TipoEmail.Personal, usuario.TipoEmail);
        Assert.Null(usuario.EtiquetaCorreo);       // sin cuenta amaSón
        Assert.False(usuario.PuedeEnviarExterno);
        Assert.False(usuario.DebeCambiarPassword); // la contraseña la ha elegido él
    }

    [Fact]
    public async Task El_formulario_no_necesita_sesion_pero_no_deja_elegir_rol()
    {
        var email = EmailUnico();
        // Intenta colarse como administrador: esos campos no existen en el formulario y se ignoran.
        var datos = new Dictionary<string, object?>(Solicitud(email)) { ["rol"] = "JefeAdministracion", ["validado"] = true };
        await fabrica.CrearCliente().PostAsJsonAsync("/api/puntos/solicitud", datos);

        var usuario = fabrica.ConBd(db => db.Usuarios.Single(u => u.Email == email));
        Assert.Equal(Rol.PuntoRecogida, usuario.Rol);
        Assert.False(usuario.Validado);
    }

    [Theory]
    [InlineData("email", "juan@amason.com")]               // las direcciones de amaSón no son de un punto
    [InlineData("email", "amason.empresa+x@gmail.com")]    // ni el Gmail de la empresa
    [InlineData("email", "no-es-un-email")]
    [InlineData("password", "corta")]
    [InlineData("cif", "123")]
    [InlineData("codigoPostal", "2800")]
    [InlineData("nombreComercial", "")]
    [InlineData("direccion", null)]
    public async Task Solicitud_con_datos_no_validos_devuelve_400(string campo, string? valor)
    {
        var datos = new Dictionary<string, object?>(Solicitud(EmailUnico())) { [campo] = valor };
        var respuesta = await fabrica.CrearCliente().PostAsJsonAsync("/api/puntos/solicitud", datos);
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Repetir_un_correo_responde_igual_pero_no_toca_la_cuenta_que_ya_existe()
    {
        var cuentasAntes = fabrica.ConBd(db => db.Usuarios.Count());

        // punto.norte@example.com ya existe (escrito de otra forma: da igual)
        var respuesta = await fabrica.CrearCliente().PostAsJsonAsync("/api/puntos/solicitud",
            Solicitud("Punto.Norte+otra@Example.com", password: "OtraClave999!"));

        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode); // no revela que el correo existe
        Assert.Equal(cuentasAntes, fabrica.ConBd(db => db.Usuarios.Count()));
        Assert.Equal(HttpStatusCode.OK, await LoginAsync("punto.norte@example.com", DatosPrueba.PasswordPruebas));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync("punto.norte@example.com", "OtraClave999!"));
    }

    [Fact]
    public async Task Un_cif_repetido_no_crea_otro_punto()
    {
        var email = EmailUnico();
        var respuesta = await fabrica.CrearCliente().PostAsJsonAsync("/api/puntos/solicitud", Solicitud(email, cif: "b11111111"));

        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        Assert.False(fabrica.ConBd(db => db.Usuarios.Any(u => u.Email == email)));
    }

    [Fact]
    public async Task El_formulario_tiene_limite_de_peticiones()
    {
        using var fabricaLimitada = new FabricaApi { SolicitudesPorHora = 2 };
        var cliente = fabricaLimitada.CrearCliente();

        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.Accepted,
                (await cliente.PostAsJsonAsync("/api/puntos/solicitud", Solicitud(EmailUnico()))).StatusCode);

        var tercera = await cliente.PostAsJsonAsync("/api/puntos/solicitud", Solicitud(EmailUnico()));
        Assert.Equal(HttpStatusCode.TooManyRequests, tercera.StatusCode);
    }

    // ---------- El admin acepta o rechaza ----------

    [Fact]
    public async Task Aceptar_deja_entrar_y_lo_propone_para_la_lista_de_confianza()
    {
        var (id, email) = await SolicitarAsync();
        var admin = await fabrica.ClienteWebAsync(Admin);

        var respuesta = await admin.PostAsync($"/api/admin/puntos/{id}/aceptar", null);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("Aprobada", (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("estado").GetString());

        var punto = await fabrica.ClienteWebAsync(email, PassPunto);
        var yo = await punto.GetFromJsonAsync<JsonElement>("/api/auth/yo");
        Assert.Equal("PuntoRecogida", yo.GetProperty("rol").GetString());

        // Propuesto, no aprobado: eso se decide en la lista de confianza (paso 3).
        var contacto = fabrica.ConBd(db => db.ContactosExternos.Single(c => c.Email == email));
        Assert.Equal(EstadoContacto.Pendiente, contacto.Estado);

        var registro = fabrica.ConBd(db => db.PuntosColaboradores.Single(p => p.UsuarioId == id));
        Assert.Equal(fabrica.ConBd(db => db.Usuarios.Single(u => u.Email == Admin).Id), registro.ResueltoPorId);
        Assert.NotNull(registro.FechaResolucion);
    }

    [Fact]
    public async Task Aceptar_dos_veces_devuelve_409()
    {
        var (id, _) = await SolicitarAsync();
        var admin = await fabrica.ClienteWebAsync(Admin);

        await admin.PostAsync($"/api/admin/puntos/{id}/aceptar", null);
        var otraVez = await admin.PostAsync($"/api/admin/puntos/{id}/aceptar", null);
        Assert.Equal(HttpStatusCode.Conflict, otraVez.StatusCode);
    }

    [Fact]
    public async Task Rechazar_no_deja_entrar()
    {
        var (id, email) = await SolicitarAsync();
        var admin = await fabrica.ClienteWebAsync(Admin);

        var respuesta = await admin.PostAsync($"/api/admin/puntos/{id}/rechazar", null);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(email));
        Assert.False(fabrica.ConBd(db => db.ContactosExternos.Any(c => c.Email == email)));
    }

    [Fact]
    public async Task Rechazar_un_punto_ya_aceptado_le_cierra_las_sesiones()
    {
        var (id, email) = await SolicitarAsync();
        var admin = await fabrica.ClienteWebAsync(Admin);
        await admin.PostAsync($"/api/admin/puntos/{id}/aceptar", null);
        var web = await fabrica.ClienteWebAsync(email, PassPunto);
        var app = await fabrica.ClienteAppAsync(email, PassPunto);

        await admin.PostAsync($"/api/admin/puntos/{id}/rechazar", null);

        Assert.Equal(HttpStatusCode.Unauthorized, (await web.GetAsync("/api/auth/yo")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.GetAsync("/api/auth/yo")).StatusCode);
    }

    [Fact]
    public async Task Punto_que_no_existe_devuelve_404()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync("/api/admin/puntos/99999/aceptar", null)).StatusCode);
        // Un empleado no es un punto de recogida
        var idJuan = fabrica.ConBd(db => db.Usuarios.Single(u => u.Email == "juan@amason.com").Id);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/api/admin/puntos/{idJuan}/aceptar", null)).StatusCode);
    }

    [Fact]
    public async Task Solo_el_admin_acepta_puntos()
    {
        var (id, email) = await SolicitarAsync();
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");

        Assert.Equal(HttpStatusCode.Forbidden, (await juan.PostAsync($"/api/admin/puntos/{id}/aceptar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fabrica.CrearCliente().PostAsync($"/api/admin/puntos/{id}/aceptar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(email));
    }

    [Fact]
    public async Task Los_dtos_de_puntos_no_llevan_datos_internos()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var texto = await admin.GetStringAsync("/api/admin/puntos");

        Assert.Contains("Punto Recogida Norte", texto);
        Assert.DoesNotContain("passwordHash", texto, StringComparison.OrdinalIgnoreCase);
    }

    // ---------- Ayudas ----------

    private static string EmailUnico() => $"punto{Guid.NewGuid():N}"[..17] + "@example.com";

    private static string CifUnico() => "B" + Random.Shared.Next(10_000_000, 99_999_999);

    private static Dictionary<string, object?> Solicitud(string email, string password = PassPunto, string? cif = null) => new()
    {
        ["nombre"] = "Rosa Prueba",
        ["email"] = email,
        ["password"] = password,
        ["nombreComercial"] = "Bar La Esquina",
        ["cif"] = cif ?? CifUnico(),
        ["direccion"] = "Calle Ancha 5",
        ["ciudad"] = "Sevilla",
        ["codigoPostal"] = "41001",
        ["telefono"] = "600000000",
        ["horario"] = "L-V 9:00-20:00"
    };

    private async Task<(int Id, string Email)> SolicitarAsync()
    {
        var email = EmailUnico();
        var respuesta = await fabrica.CrearCliente().PostAsJsonAsync("/api/puntos/solicitud", Solicitud(email));
        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        return (fabrica.ConBd(db => db.Usuarios.Single(u => u.Email == email).Id), email);
    }

    private async Task<HttpStatusCode> LoginAsync(string email, string password = PassPunto) =>
        (await fabrica.CrearCliente().PostAsJsonAsync("/api/auth/login", new { email, password })).StatusCode;
}
