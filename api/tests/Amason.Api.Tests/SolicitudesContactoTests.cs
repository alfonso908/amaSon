using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Amason.Api.Domain;

namespace Amason.Api.Tests;

// Paso 3: un empleado que puede escribir fuera pide que se añada un contacto y consulta la lista.
public class SolicitudesContactoTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    // ---------- Quién puede ----------

    [Theory]
    [InlineData("ana@amason.com")]           // sin permiso de correo externo
    [InlineData("pedro@amason.com")]         // repartidor sin permiso
    [InlineData("punto.norte@example.com")]  // punto de recogida
    public async Task Sin_permiso_externo_no_se_ve_ni_se_pide_nada(string email)
    {
        var cliente = await fabrica.ClienteWebAsync(email);
        var correo = EmailUnico();

        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync("/api/contactos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync("/api/contactos/solicitudes")).StatusCode);
        var solicitud = await cliente.PostAsJsonAsync("/api/contactos/solicitudes", new { email = correo, motivo = "Quiero escribirle" });
        Assert.Equal(HttpStatusCode.Forbidden, solicitud.StatusCode);
        Assert.False(fabrica.ConBd(db => db.ContactosExternos.Any(c => c.Email == correo)));
    }

    [Fact]
    public async Task Sin_sesion_devuelve_401()
    {
        var cliente = fabrica.CrearCliente();
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/contactos")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await cliente.PostAsJsonAsync("/api/contactos/solicitudes", new { email = EmailUnico(), motivo = "Sin sesión" })).StatusCode);
    }

    [Fact]
    public async Task Tambien_funciona_desde_la_app()
    {
        var app = await fabrica.ClienteAppAsync("juan@amason.com");
        Assert.Equal(HttpStatusCode.OK, (await app.GetAsync("/api/contactos")).StatusCode);
    }

    // ---------- Contactos aprobados ----------

    [Fact]
    public async Task Solo_se_ven_los_aprobados()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var contactos = await juan.GetFromJsonAsync<JsonElement[]>("/api/contactos");
        var emails = contactos!.Select(c => c.GetProperty("email").GetString()).ToList();

        Assert.Contains("cliente.aprobado@example.com", emails);
        Assert.DoesNotContain("desconocido@example.com", emails);  // pendiente
        Assert.DoesNotContain("revocado@example.com", emails);
        Assert.DoesNotContain("proveedor@example.com", emails);    // pedido por Juan, aún pendiente
    }

    [Fact]
    public async Task Buscar_filtra_por_correo_o_nombre()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");

        var porNombre = await juan.GetFromJsonAsync<JsonElement[]>("/api/contactos?buscar=cliente apro");
        Assert.Contains(porNombre!, c => c.GetProperty("email").GetString() == "cliente.aprobado@example.com");

        var nada = await juan.GetFromJsonAsync<JsonElement[]>("/api/contactos?buscar=zzz-no-existe");
        Assert.Empty(nada!);
    }

    [Fact]
    public async Task Los_aprobados_solo_llevan_correo_y_nombre()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var texto = await juan.GetStringAsync("/api/contactos");

        // Ni quién lo pidió, ni por qué, ni quién lo aprobó: eso es del panel de administración.
        Assert.DoesNotContain("motivo", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("resueltoPor", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("laura", texto, StringComparison.OrdinalIgnoreCase);
    }

    // ---------- Pedir un contacto ----------

    [Fact]
    public async Task Pedir_un_contacto_lo_deja_pendiente_a_nombre_del_que_lo_pide()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var email = EmailUnico();

        var respuesta = await juan.PostAsJsonAsync("/api/contactos/solicitudes",
            new { email, nombre = "Logística Norte", motivo = "Nos lleva los envíos de Bilbao" });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var solicitud = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Pendiente", solicitud.GetProperty("estado").GetString());

        var contacto = fabrica.ConBd(db => db.ContactosExternos.Single(c => c.Email == email));
        Assert.Equal(EstadoContacto.Pendiente, contacto.Estado);
        Assert.Equal(OrigenContacto.SolicitudEmpleado, contacto.Origen);
        Assert.Equal(fabrica.ConBd(db => db.Usuarios.Single(u => u.Email == "juan@amason.com").Id), contacto.SolicitadoPorId);

        // Pendiente: todavía no se le puede escribir
        var destinatario = await juan.GetFromJsonAsync<JsonElement>($"/api/webmail/destinatario?email={email}");
        Assert.False(destinatario.GetProperty("permitido").GetBoolean());
    }

    [Fact]
    public async Task El_que_lo_pide_es_siempre_el_usuario_autenticado()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var email = EmailUnico();
        var idElena = fabrica.ConBd(db => db.Usuarios.Single(u => u.Email == "elena@amason.com").Id);

        // Intenta firmar la solicitud a nombre de otra persona y dejarla aprobada: se ignora.
        await juan.PostAsJsonAsync("/api/contactos/solicitudes",
            new { email, motivo = "Intento de colarlo", solicitadoPorId = idElena, estado = "Aprobado" });

        var contacto = fabrica.ConBd(db => db.ContactosExternos.Single(c => c.Email == email));
        Assert.NotEqual(idElena, contacto.SolicitadoPorId);
        Assert.Equal(EstadoContacto.Pendiente, contacto.Estado);
    }

    [Theory]
    [InlineData("cliente.aprobado@example.com", "Ya puedes escribirle")]
    [InlineData("desconocido@example.com", "pendiente")]
    [InlineData("revocado@example.com", "retiró la confianza")]
    [InlineData("CLIENTE.APROBADO+x@example.com", "Ya puedes escribirle")]
    public async Task Pedir_uno_que_ya_esta_devuelve_409_explicando_como_esta(string email, string explicacion)
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var respuesta = await juan.PostAsJsonAsync("/api/contactos/solicitudes", new { email, motivo = "Lo necesito" });

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains(explicacion, await respuesta.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("ana@amason.com", "Para hablar con Ana")]           // las cuentas amaSón no son contactos
    [InlineData("amason.empresa+laura@gmail.com", "Para Laura")]   // el buzón de la empresa
    [InlineData("no-es-un-email", "Un motivo")]
    [InlineData("valido@empresa.es", "")]                          // hace falta un motivo
    [InlineData("valido@empresa.es", "abc")]                       // ...de verdad
    public async Task Pedir_con_datos_no_validos_devuelve_400(string email, string motivo)
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var respuesta = await juan.PostAsJsonAsync("/api/contactos/solicitudes", new { email, motivo });
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    // ---------- Mis solicitudes ----------

    [Fact]
    public async Task Cada_uno_ve_solo_sus_solicitudes_y_como_van()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var elena = await fabrica.ClienteWebAsync("elena@amason.com");
        var deElena = EmailUnico();
        await elena.PostAsJsonAsync("/api/contactos/solicitudes", new { email = deElena, motivo = "Proveedor de la dirección" });

        var deJuan = await juan.GetFromJsonAsync<JsonElement[]>("/api/contactos/solicitudes");
        var emailsJuan = deJuan!.Select(s => s.GetProperty("email").GetString()).ToList();
        Assert.Contains("proveedor@example.com", emailsJuan);
        Assert.DoesNotContain(deElena, emailsJuan);

        // Administración la aprueba y Elena lo ve en sus solicitudes
        var admin = await fabrica.ClienteWebAsync("laura@amason.com");
        var id = fabrica.ConBd(db => db.ContactosExternos.Single(c => c.Email == deElena).Id);
        await admin.PostAsync($"/api/admin/contactos/{id}/aprobar", null);

        var mias = await elena.GetFromJsonAsync<JsonElement[]>("/api/contactos/solicitudes");
        var solicitud = Assert.Single(mias!, s => s.GetProperty("email").GetString() == deElena);
        Assert.Equal("Aprobado", solicitud.GetProperty("estado").GetString());
    }

    private static string EmailUnico() => $"s{Guid.NewGuid():N}"[..13] + "@cliente.es";
}
