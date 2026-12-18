using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Amason.Api.Domain;

namespace Amason.Api.Tests;

// Paso 5: enviar correo externo por la cuenta de empresa, y que cada empleado vea solo el suyo.
public class CorreoExternoTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    // ---------- Quién puede usarlo ----------

    [Fact]
    public async Task Sin_sesion_devuelve_401()
    {
        var cliente = fabrica.CrearCliente();
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/externo/recibidos")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await cliente.PostAsJsonAsync("/api/externo/mensajes", Mensaje(["cliente.aprobado@example.com"]))).StatusCode);
    }

    [Theory]
    [InlineData("ana@amason.com")]          // cuenta amaSón sin permiso externo
    [InlineData("pedro@amason.com")]        // repartidor
    [InlineData("punto.norte@example.com")] // punto de recogida
    public async Task Sin_permiso_externo_devuelve_403(string email)
    {
        var cliente = await fabrica.ClienteWebAsync(email);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync("/api/externo/recibidos")).StatusCode);
        var envio = await cliente.PostAsJsonAsync("/api/externo/mensajes", Mensaje(["cliente.aprobado@example.com"]));
        Assert.Equal(HttpStatusCode.Forbidden, envio.StatusCode);
    }

    // ---------- Enviar ----------

    [Fact]
    public async Task Sale_por_la_cuenta_de_empresa_y_queda_en_enviados()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var antes = fabrica.EnvioFalso.Enviados.Count;

        var envio = await juan.PostAsJsonAsync("/api/externo/mensajes",
            Mensaje(["cliente.aprobado@example.com"], "Tu pedido", "Sale mañana."));

        Assert.Equal(HttpStatusCode.Created, envio.StatusCode);
        var cuerpo = await envio.Content.ReadFromJsonAsync<JsonElement>();
        var id = cuerpo.GetProperty("id").GetInt32();
        var para = Assert.Single(cuerpo.GetProperty("para").EnumerateArray());
        Assert.Equal("cliente.aprobado@example.com", para.GetProperty("email").GetString());
        Assert.True(para.GetProperty("externo").GetBoolean());

        // Ha salido una vez, como Juan
        Assert.Equal(antes + 1, fabrica.EnvioFalso.Enviados.Count);
        var enviado = fabrica.EnvioFalso.Enviados.Last();
        Assert.Equal("juan@amason.com", enviado.Remitente.Email);
        Assert.Equal(["cliente.aprobado@example.com"], enviado.Para);

        // Guardado como saliente, con el Message-ID para enlazar las respuestas
        var guardado = fabrica.ConBd(db => db.Mensajes.Single(m => m.Id == id));
        Assert.Equal(OrigenMensaje.Saliente, guardado.Origen);
        Assert.False(string.IsNullOrEmpty(guardado.MessageIdSmtp));
        Assert.True(await EstaEnAsync(juan, "enviados", id));
    }

    [Fact]
    public async Task Se_envia_a_la_direccion_aprobada_aunque_se_escriba_distinta()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var envio = await juan.PostAsJsonAsync("/api/externo/mensajes", Mensaje([" Cliente.Aprobado+pedidos@EXAMPLE.com "]));

        Assert.Equal(HttpStatusCode.Created, envio.StatusCode);
        Assert.Equal(["cliente.aprobado@example.com"], fabrica.EnvioFalso.Enviados.Last().Para);
    }

    [Fact]
    public async Task Si_algun_destinatario_no_esta_aprobado_no_sale_nada()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var enviadosAntes = fabrica.EnvioFalso.Enviados.Count;
        var mensajesAntes = fabrica.ConBd(db => db.Mensajes.Count());

        var envio = await juan.PostAsJsonAsync("/api/externo/mensajes", Mensaje([
            "cliente.aprobado@example.com",    // este sí
            "ana@amason.com",                  // interno: un mensaje no mezcla internos y externos
            "desconocido@example.com",         // pendiente
            "revocado@example.com",            // revocado
            "amason.empresa+laura@gmail.com",  // el propio buzón de la empresa
            "nadie@example.com"                // no está en la lista
        ]));

        Assert.Equal(HttpStatusCode.BadRequest, envio.StatusCode);
        var noAutorizados = (await envio.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("noAutorizados")
            .EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Equal(["ana@amason.com", "desconocido@example.com", "revocado@example.com",
            "amason.empresa+laura@gmail.com", "nadie@example.com"], noAutorizados);
        Assert.Equal(enviadosAntes, fabrica.EnvioFalso.Enviados.Count);
        Assert.Equal(mensajesAntes, fabrica.ConBd(db => db.Mensajes.Count()));
    }

    [Fact]
    public async Task Si_el_servidor_de_correo_falla_no_se_guarda_nada()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var mensajesAntes = fabrica.ConBd(db => db.Mensajes.Count());
        fabrica.EnvioFalso.Fallar = true;
        try
        {
            var envio = await juan.PostAsJsonAsync("/api/externo/mensajes", Mensaje(["cliente.aprobado@example.com"]));
            Assert.Equal(HttpStatusCode.BadGateway, envio.StatusCode);
        }
        finally { fabrica.EnvioFalso.Fallar = false; }

        Assert.Equal(mensajesAntes, fabrica.ConBd(db => db.Mensajes.Count()));
    }

    // ---------- Responder e hilos ----------

    [Fact]
    public async Task Responder_a_un_cliente_mantiene_el_hilo_tambien_en_gmail()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var pregunta = IdPorMessageId("pregunta-1234@example.com"); // de los datos de prueba

        var envio = await juan.PostAsJsonAsync("/api/externo/mensajes",
            Mensaje(["cliente.aprobado@example.com"], "Re: ¿Dónde está mi pedido?", respuestaA: pregunta));

        Assert.Equal(HttpStatusCode.Created, envio.StatusCode);
        Assert.Equal("pregunta-1234@example.com", fabrica.EnvioFalso.Enviados.Last().EnRespuestaA); // In-Reply-To
        var id = (await envio.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var hilo = await juan.GetFromJsonAsync<JsonElement[]>($"/api/externo/mensajes/{id}/hilo");
        Assert.Equal(pregunta, hilo![0].GetProperty("id").GetInt32());
        Assert.Contains(hilo, m => m.GetProperty("id").GetInt32() == id);
    }

    [Fact]
    public async Task Por_el_correo_externo_no_se_responde_a_un_mensaje_interno()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var interno = await juan.PostAsJsonAsync("/api/interno/mensajes", new { para = new[] { "ana@amason.com" }, asunto = "Interno", cuerpo = "" });
        var idInterno = (await interno.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var respuesta = await juan.PostAsJsonAsync("/api/externo/mensajes",
            Mensaje(["cliente.aprobado@example.com"], "Re: Interno", respuestaA: idInterno));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        // Y un mensaje interno no aparece en el buzón externo
        Assert.Equal(HttpStatusCode.NotFound, (await juan.GetAsync($"/api/externo/mensajes/{idInterno}")).StatusCode);
    }

    // ---------- Privacidad (IDOR) ----------

    [Theory]
    [InlineData("elena@amason.com")] // la CEO
    [InlineData("laura@amason.com")] // administración
    public async Task Nadie_mas_ve_ni_toca_el_correo_externo_de_un_empleado(string email)
    {
        var otro = await fabrica.ClienteWebAsync(email);
        var pregunta = IdPorMessageId("pregunta-1234@example.com"); // le llegó a Juan

        Assert.Equal(HttpStatusCode.NotFound, (await otro.GetAsync($"/api/externo/mensajes/{pregunta}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otro.GetAsync($"/api/externo/mensajes/{pregunta}/hilo")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otro.DeleteAsync($"/api/externo/mensajes/{pregunta}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otro.PostAsync($"/api/externo/mensajes/{pregunta}/archivar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otro.PostAsync($"/api/externo/mensajes/{pregunta}/no-leido", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otro.PostAsync($"/api/externo/mensajes/{pregunta}/restaurar", null)).StatusCode);
        Assert.False(await EstaEnAsync(otro, "recibidos", pregunta));

        // Tampoco puede "responder" a él para colarse en el hilo
        var respuesta = await otro.PostAsJsonAsync("/api/externo/mensajes",
            Mensaje(["cliente.aprobado@example.com"], "Re:", respuestaA: pregunta));
        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);

        // Para Juan sigue todo igual
        var deJuan = fabrica.ConBd(db => db.MensajeDestinatarios.Single(d => d.MensajeId == pregunta));
        Assert.Equal(CarpetaRecibido.Entrada, deJuan.Carpeta);
    }

    [Fact]
    public async Task El_correo_externo_no_sale_en_el_buzon_interno()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var pregunta = IdPorMessageId("pregunta-1234@example.com");

        Assert.Equal(HttpStatusCode.NotFound, (await juan.GetAsync($"/api/interno/mensajes/{pregunta}")).StatusCode);
        Assert.False(await EstaEnAsync(juan, "recibidos", pregunta, buzon: "interno"));
        Assert.True(await EstaEnAsync(juan, "recibidos", pregunta));
    }

    [Fact]
    public async Task Las_respuestas_no_llevan_datos_internos()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var texto = await juan.GetStringAsync("/api/externo/recibidos") + await juan.GetStringAsync("/api/externo/enviados");

        Assert.Contains("cliente.aprobado@example.com", texto);
        Assert.DoesNotContain("passwordHash", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securityStamp", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("messageIdSmtp", texto, StringComparison.OrdinalIgnoreCase);
    }

    // ---------- Ayudas ----------

    private static object Mensaje(string[] para, string asunto = "Hola", string cuerpo = "Texto", int? respuestaA = null) =>
        new { para, asunto, cuerpo, respuestaA };

    private int IdPorMessageId(string messageId) =>
        fabrica.ConBd(db => db.Mensajes.Single(m => m.MessageIdSmtp == messageId).Id);

    private static async Task<bool> EstaEnAsync(HttpClient cliente, string lista, int id, string buzon = "externo")
    {
        var respuesta = await cliente.GetAsync($"/api/{buzon}/{lista}?tamano=100");
        if (!respuesta.IsSuccessStatusCode) return false;
        var pagina = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        return pagina.GetProperty("elementos").EnumerateArray().Any(m => m.GetProperty("id").GetInt32() == id);
    }
}
