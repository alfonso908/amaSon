using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Amason.Api.Correo;
using Amason.Api.Domain;

namespace Amason.Api.Tests;

// Paso 3: administración gestiona la lista de confianza.
public class ListaConfianzaTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string Admin = "laura@amason.com";

    // ---------- Reglas de cambio de estado ----------

    [Theory]
    [InlineData(EstadoContacto.Pendiente, EstadoContacto.Aprobado, true)]
    [InlineData(EstadoContacto.Pendiente, EstadoContacto.Rechazado, true)]
    [InlineData(EstadoContacto.Pendiente, EstadoContacto.Revocado, false)]   // solo se revoca lo aprobado
    [InlineData(EstadoContacto.Aprobado, EstadoContacto.Revocado, true)]
    [InlineData(EstadoContacto.Aprobado, EstadoContacto.Rechazado, false)]   // lo aprobado se revoca, no se rechaza
    [InlineData(EstadoContacto.Aprobado, EstadoContacto.Aprobado, false)]
    [InlineData(EstadoContacto.Rechazado, EstadoContacto.Aprobado, true)]    // se puede cambiar de opinión
    [InlineData(EstadoContacto.Revocado, EstadoContacto.Aprobado, true)]
    [InlineData(EstadoContacto.Revocado, EstadoContacto.Revocado, false)]
    [InlineData(EstadoContacto.Aprobado, EstadoContacto.Pendiente, false)]   // nunca se vuelve a pendiente
    public void Cambios_de_estado_permitidos(EstadoContacto actual, EstadoContacto nuevo, bool permitido)
        => Assert.Equal(permitido, ListaConfianza.PuedePasarA(actual, nuevo));

    // ---------- Quién puede ----------

    [Theory]
    [InlineData("juan@amason.com")]          // puede escribir fuera, pero no aprobar
    [InlineData("elena@amason.com")]         // la CEO tampoco
    [InlineData("punto.norte@example.com")]
    public async Task Solo_administracion_gestiona_la_lista(string email)
    {
        var cliente = await fabrica.ClienteWebAsync(email);
        var id = IdContacto("desconocido@example.com");

        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync("/api/admin/contactos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PostAsync($"/api/admin/contactos/{id}/aprobar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await cliente.PostAsJsonAsync("/api/admin/contactos", new { email = "colado@example.com" })).StatusCode);

        Assert.Equal(EstadoContacto.Pendiente, fabrica.ConBd(db => db.ContactosExternos.Single(c => c.Id == id).Estado));
        Assert.False(fabrica.ConBd(db => db.ContactosExternos.Any(c => c.Email == "colado@example.com")));
    }

    [Fact]
    public async Task Sin_sesion_devuelve_401()
    {
        var respuesta = await fabrica.CrearCliente().GetAsync("/api/admin/contactos");
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // ---------- Consultar ----------

    [Fact]
    public async Task Listar_muestra_quien_lo_pidio_y_por_que()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var pendientes = await admin.GetFromJsonAsync<JsonElement[]>("/api/admin/contactos?estado=Pendiente&origen=SolicitudEmpleado");

        var proveedor = Assert.Single(pendientes!, c => c.GetProperty("email").GetString() == "proveedor@example.com");
        Assert.Equal("Juan Pérez", proveedor.GetProperty("solicitadoPor").GetProperty("nombre").GetString());
        Assert.Equal("Nos va a suministrar las cajas a partir de enero", proveedor.GetProperty("motivo").GetString());
        Assert.All(pendientes!, c => Assert.Equal("Pendiente", c.GetProperty("estado").GetString()));
    }

    [Fact]
    public async Task Los_dtos_no_llevan_datos_internos_de_los_usuarios()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var texto = await admin.GetStringAsync("/api/admin/contactos");

        Assert.Contains("cliente.aprobado@example.com", texto);
        Assert.DoesNotContain("passwordHash", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securityStamp", texto, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Contacto_que_no_existe_devuelve_404()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/api/admin/contactos/99999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync("/api/admin/contactos/99999/aprobar", null)).StatusCode);
    }

    // ---------- Aprobar, rechazar, revocar ----------

    [Fact]
    public async Task Aprobar_deja_escribirle_y_guarda_quien_y_cuando()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var (id, email) = await PendienteAsync();

        var respuesta = await admin.PostAsync($"/api/admin/contactos/{id}/aprobar", null);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var contacto = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Aprobado", contacto.GetProperty("estado").GetString());
        Assert.Equal("Laura Gómez", contacto.GetProperty("resueltoPor").GetProperty("nombre").GetString());
        Assert.NotEqual(JsonValueKind.Null, contacto.GetProperty("fechaResolucion").ValueKind);

        Assert.True(await PuedeEscribirleJuanAsync(email));
    }

    [Fact]
    public async Task Rechazar_un_pendiente_no_deja_escribirle()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var (id, email) = await PendienteAsync();

        var respuesta = await admin.PostAsync($"/api/admin/contactos/{id}/rechazar", null);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.False(await PuedeEscribirleJuanAsync(email));
    }

    [Fact]
    public async Task Revocar_quita_la_confianza_al_momento()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var (id, email) = await PendienteAsync();
        await admin.PostAsync($"/api/admin/contactos/{id}/aprobar", null);
        Assert.True(await PuedeEscribirleJuanAsync(email));

        var respuesta = await admin.PostAsync($"/api/admin/contactos/{id}/revocar", null);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.False(await PuedeEscribirleJuanAsync(email));

        // Y se puede volver a aprobar
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/admin/contactos/{id}/aprobar", null)).StatusCode);
        Assert.True(await PuedeEscribirleJuanAsync(email));
    }

    [Fact]
    public async Task Cambios_no_permitidos_devuelven_409_y_no_cambian_nada()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var (id, _) = await PendienteAsync();

        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/admin/contactos/{id}/revocar", null)).StatusCode);

        await admin.PostAsync($"/api/admin/contactos/{id}/aprobar", null);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"/api/admin/contactos/{id}/aprobar", null)).StatusCode);
        var rechazo = await admin.PostAsync($"/api/admin/contactos/{id}/rechazar", null);
        Assert.Equal(HttpStatusCode.Conflict, rechazo.StatusCode);
        Assert.Contains("se revoca", await rechazo.Content.ReadAsStringAsync());

        Assert.Equal(EstadoContacto.Aprobado, fabrica.ConBd(db => db.ContactosExternos.Single(c => c.Id == id).Estado));
    }

    // ---------- Añadir directamente ----------

    [Fact]
    public async Task Administracion_anade_un_contacto_ya_aprobado()
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var email = EmailUnico();

        var respuesta = await admin.PostAsJsonAsync("/api/admin/contactos", new { email = "  " + email.ToUpperInvariant(), nombre = "Transportes Sur" });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);

        var contacto = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(email, contacto.GetProperty("email").GetString()); // limpio, en minúsculas
        Assert.Equal("Aprobado", contacto.GetProperty("estado").GetString());
        Assert.Equal("Manual", contacto.GetProperty("origen").GetString());
        Assert.True(await PuedeEscribirleJuanAsync(email));
    }

    [Theory]
    [InlineData("cliente.aprobado@example.com")]
    [InlineData("Cliente.Aprobado+facturas@Example.com")]   // la misma dirección escrita de otra forma
    [InlineData("revocado@example.com")]                    // revocado: se vuelve a aprobar desde la lista
    public async Task Anadir_uno_que_ya_esta_devuelve_409(string email)
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var respuesta = await admin.PostAsJsonAsync("/api/admin/contactos", new { email });
        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
    }

    [Theory]
    [InlineData("juan@amason.com")]                // no es un correo real
    [InlineData("alguien@AMASON.com")]
    [InlineData("amason.empresa@gmail.com")]       // el buzón de la empresa
    [InlineData("amason.empresa+juan@gmail.com")]  // ...también con etiqueta
    [InlineData("a.m.a.s.o.n.empresa@gmail.com")]  // ...y con los puntos cambiados
    [InlineData("esto-no-es-un-email")]
    [InlineData("")]
    public async Task Anadir_una_direccion_que_no_puede_ser_contacto_devuelve_400(string email)
    {
        var admin = await fabrica.ClienteWebAsync(Admin);
        var respuesta = await admin.PostAsJsonAsync("/api/admin/contactos", new { email });
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // ---------- Ayudas ----------

    private static string EmailUnico() => $"c{Guid.NewGuid():N}"[..13] + "@empresa.es";

    // Un contacto pendiente nuevo, pedido por Juan.
    private async Task<(int Id, string Email)> PendienteAsync()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var email = EmailUnico();
        var respuesta = await juan.PostAsJsonAsync("/api/contactos/solicitudes", new { email, motivo = "Cliente nuevo de prueba" });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return ((await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32(), email);
    }

    // Lo que decide de verdad si se puede enviar: PoliticaCorreo contra la BD.
    private async Task<bool> PuedeEscribirleJuanAsync(string email)
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var respuesta = await juan.GetFromJsonAsync<JsonElement>($"/api/webmail/destinatario?email={Uri.EscapeDataString(email)}");
        return respuesta.GetProperty("permitido").GetBoolean();
    }

    private int IdContacto(string email) => fabrica.ConBd(db => db.ContactosExternos.Single(c => c.Email == email).Id);
}
