using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Amason.Api.Domain;

namespace Amason.Api.Tests;

// Paso 4: correo interno entre cuentas amaSón.
public class CorreoInternoTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    // ---------- Quién puede usarlo ----------

    [Theory]
    [InlineData("GET", "/api/interno/recibidos")]
    [InlineData("GET", "/api/interno/enviados")]
    [InlineData("GET", "/api/interno/no-leidos")]
    [InlineData("GET", "/api/interno/destinatarios")]
    [InlineData("GET", "/api/interno/mensajes/1")]
    [InlineData("POST", "/api/interno/mensajes")]
    public async Task Sin_sesion_devuelve_401(string metodo, string url)
    {
        var respuesta = await fabrica.CrearCliente().SendAsync(new HttpRequestMessage(new HttpMethod(metodo), url)
        {
            Content = metodo == "POST" ? JsonContent.Create(Mensaje(["ana@amason.com"])) : null
        });
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Los_puntos_de_recogida_no_usan_el_correo_interno()
    {
        var punto = await fabrica.ClienteWebAsync("punto.norte@example.com");

        Assert.Equal(HttpStatusCode.Forbidden, (await punto.GetAsync("/api/interno/recibidos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await punto.GetAsync("/api/interno/destinatarios")).StatusCode);
        var envio = await punto.PostAsJsonAsync("/api/interno/mensajes", Mensaje(["juan@amason.com"]));
        Assert.Equal(HttpStatusCode.Forbidden, envio.StatusCode);
    }

    [Fact]
    public async Task Un_repartidor_lo_usa_desde_la_app()
    {
        var pedro = await fabrica.ClienteAppAsync("pedro@amason.com");
        var envio = await pedro.PostAsJsonAsync("/api/interno/mensajes", Mensaje(["juan@amason.com"], "Ruta de mañana"));
        Assert.Equal(HttpStatusCode.Created, envio.StatusCode);
    }

    // ---------- Enviar y recibir ----------

    [Fact]
    public async Task Enviar_recibir_y_leer()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var ana = await fabrica.ClienteWebAsync("ana@amason.com");
        var sinLeerAntes = await NoLeidosAsync(ana);

        var envio = await juan.PostAsJsonAsync("/api/interno/mensajes",
            Mensaje(["ana@amason.com"], "Inventario", "¿Puedes revisar el inventario del almacén 3?"));
        Assert.Equal(HttpStatusCode.Created, envio.StatusCode);
        var enviado = await envio.Content.ReadFromJsonAsync<JsonElement>();
        var id = enviado.GetProperty("id").GetInt32();
        Assert.Equal("juan@amason.com", enviado.GetProperty("de").GetProperty("email").GetString());
        Assert.True(enviado.GetProperty("enviadoPorMi").GetBoolean());

        // Le llega a Ana, sin leer
        Assert.Equal(sinLeerAntes + 1, await NoLeidosAsync(ana));
        var entrada = await ana.GetFromJsonAsync<JsonElement>("/api/interno/recibidos");
        var resumen = Elementos(entrada).Single(m => m.GetProperty("id").GetInt32() == id);
        Assert.False(resumen.GetProperty("leido").GetBoolean());
        Assert.Equal("¿Puedes revisar el inventario del almacén 3?", resumen.GetProperty("extracto").GetString());

        // Lo abre: queda leído
        var leido = await ana.GetFromJsonAsync<JsonElement>($"/api/interno/mensajes/{id}");
        Assert.Equal("¿Puedes revisar el inventario del almacén 3?", leido.GetProperty("cuerpo").GetString());
        Assert.False(leido.GetProperty("enviadoPorMi").GetBoolean());
        Assert.Equal(sinLeerAntes, await NoLeidosAsync(ana));

        // Y Juan lo tiene en enviados
        var enviados = await juan.GetFromJsonAsync<JsonElement>("/api/interno/enviados");
        Assert.Contains(Elementos(enviados), m => m.GetProperty("id").GetInt32() == id);
    }

    [Fact]
    public async Task Varios_destinatarios_sin_repetidos()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var envio = await juan.PostAsJsonAsync("/api/interno/mensajes",
            Mensaje(["ana@amason.com", " ANA@Amason.com ", "pedro@amason.com"], "Reunión"));

        Assert.Equal(HttpStatusCode.Created, envio.StatusCode);
        var para = (await envio.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("para")
            .EnumerateArray().Select(p => p.GetProperty("email").GetString()).OrderBy(e => e).ToList();
        Assert.Equal(["ana@amason.com", "pedro@amason.com"], para);
    }

    [Fact]
    public async Task Si_algun_destinatario_no_vale_no_se_envia_nada_y_se_dice_cuales()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var mensajesAntes = fabrica.ConBd(db => db.Mensajes.Count());

        var envio = await juan.PostAsJsonAsync("/api/interno/mensajes", Mensaje([
            "ana@amason.com",                // este sí
            "cliente.aprobado@example.com",  // externo (aunque esté aprobado): eso es correo externo
            "pepe@amason.com",               // no existe
            "antiguo@amason.com",            // dado de baja
            "punto.norte@example.com"        // punto de recogida
        ]));

        Assert.Equal(HttpStatusCode.BadRequest, envio.StatusCode);
        var cuerpo = await envio.Content.ReadFromJsonAsync<JsonElement>();
        var noAutorizados = cuerpo.GetProperty("noAutorizados").EnumerateArray().Select(e => e.GetString()).ToList();
        Assert.Equal(["cliente.aprobado@example.com", "pepe@amason.com", "antiguo@amason.com", "punto.norte@example.com"], noAutorizados);
        Assert.Equal(mensajesAntes, fabrica.ConBd(db => db.Mensajes.Count()));
    }

    [Fact]
    public async Task El_remitente_es_siempre_quien_ha_iniciado_sesion()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var idElena = IdDe("elena@amason.com");

        // Intenta enviarlo "como" Elena: el campo no existe y se ignora.
        var envio = await juan.PostAsJsonAsync("/api/interno/mensajes", new
        {
            para = new[] { "ana@amason.com" }, asunto = "Soy la CEO", cuerpo = "", remitenteId = idElena, de = "elena@amason.com"
        });
        var id = (await envio.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        Assert.Equal(IdDe("juan@amason.com"), fabrica.ConBd(db => db.Mensajes.Single(m => m.Id == id).RemitenteId));
    }

    [Theory]
    [InlineData(0, "Asunto", 1)]     // sin destinatarios
    [InlineData(1, "", 1)]           // sin asunto
    [InlineData(1, "LARGO", 1)]      // asunto de más de 200
    [InlineData(51, "Asunto", 1)]    // demasiados destinatarios
    [InlineData(1, "Asunto", 20_001)] // cuerpo demasiado largo
    public async Task Datos_no_validos_devuelven_400(int destinatarios, string asunto, int largoCuerpo)
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var para = Enumerable.Repeat("ana@amason.com", destinatarios).ToArray();
        var respuesta = await juan.PostAsJsonAsync("/api/interno/mensajes", new
        {
            para,
            asunto = asunto == "LARGO" ? new string('a', 201) : asunto,
            cuerpo = new string('x', largoCuerpo)
        });
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task El_cuerpo_se_guarda_tal_cual_como_texto()
    {
        // La API no interpreta HTML: es la web la que tiene que mostrarlo como texto (nunca [innerHTML]).
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var ana = await fabrica.ClienteWebAsync("ana@amason.com");
        const string cuerpo = "<img src=x onerror=alert(1)> hola";

        var id = await EnviarAsync(juan, ["ana@amason.com"], "HTML", cuerpo);
        var leido = await ana.GetFromJsonAsync<JsonElement>($"/api/interno/mensajes/{id}");
        Assert.Equal(cuerpo, leido.GetProperty("cuerpo").GetString());
    }

    // ---------- Solo los mensajes propios (IDOR) ----------

    [Fact]
    public async Task Nadie_lee_ni_toca_mensajes_en_los_que_no_participa()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var elena = await fabrica.ClienteWebAsync("elena@amason.com"); // la CEO, pero no participa
        var id = await EnviarAsync(juan, ["ana@amason.com"], "Privado", "Solo para Ana");

        Assert.Equal(HttpStatusCode.NotFound, (await elena.GetAsync($"/api/interno/mensajes/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elena.GetAsync($"/api/interno/mensajes/{id}/hilo")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elena.DeleteAsync($"/api/interno/mensajes/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elena.PostAsync($"/api/interno/mensajes/{id}/archivar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elena.PostAsync($"/api/interno/mensajes/{id}/no-leido", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await elena.PostAsync($"/api/interno/mensajes/{id}/restaurar", null)).StatusCode);

        var recibidosElena = await elena.GetFromJsonAsync<JsonElement>("/api/interno/recibidos");
        Assert.DoesNotContain(Elementos(recibidosElena), m => m.GetProperty("id").GetInt32() == id);

        // Nada ha cambiado para Ana
        var deAna = fabrica.ConBd(db => db.MensajeDestinatarios.Single(d => d.MensajeId == id));
        Assert.Equal(CarpetaRecibido.Entrada, deAna.Carpeta);
        Assert.False(deAna.Leido);
        Assert.Equal(CarpetaEnviado.Enviados, fabrica.ConBd(db => db.Mensajes.Single(m => m.Id == id).CarpetaRemitente));
    }

    [Fact]
    public async Task No_se_puede_responder_a_un_mensaje_ajeno()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var elena = await fabrica.ClienteWebAsync("elena@amason.com");
        var id = await EnviarAsync(juan, ["ana@amason.com"], "Privado");
        var mensajesAntes = fabrica.ConBd(db => db.Mensajes.Count());

        var respuesta = await elena.PostAsJsonAsync("/api/interno/mensajes", Mensaje(["juan@amason.com"], "Re: Privado", respuestaA: id));

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Equal(mensajesAntes, fabrica.ConBd(db => db.Mensajes.Count()));
    }

    [Fact]
    public async Task Un_mensaje_que_no_existe_devuelve_404()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        Assert.Equal(HttpStatusCode.NotFound, (await juan.GetAsync("/api/interno/mensajes/999999")).StatusCode);
        var respuesta = await juan.PostAsJsonAsync("/api/interno/mensajes", Mensaje(["ana@amason.com"], respuestaA: 999999));
        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    // ---------- Hilos ----------

    [Fact]
    public async Task Las_respuestas_forman_un_hilo_y_cada_uno_ve_solo_su_parte()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var ana = await fabrica.ClienteWebAsync("ana@amason.com");
        var pedro = await fabrica.ClienteWebAsync("pedro@amason.com");

        var m1 = await EnviarAsync(juan, ["ana@amason.com"], "Pedido 42");
        var m2 = await EnviarAsync(ana, ["juan@amason.com"], "Re: Pedido 42", respuestaA: m1);
        var m3 = await EnviarAsync(juan, ["ana@amason.com", "pedro@amason.com"], "Re: Re: Pedido 42", respuestaA: m2);

        Assert.Equal([m1, m2, m3], await HiloAsync(juan, m3));
        Assert.Equal([m1, m2, m3], await HiloAsync(ana, m1));   // desde cualquier mensaje del hilo
        Assert.Equal([m3], await HiloAsync(pedro, m3));        // Pedro solo entró al final

        var abierto = await ana.GetFromJsonAsync<JsonElement>($"/api/interno/mensajes/{m2}");
        Assert.Equal(m1, abierto.GetProperty("respuestaAId").GetInt32());
    }

    [Fact]
    public async Task Por_el_correo_interno_no_se_responde_a_un_correo_externo()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var idJuan = IdDe("juan@amason.com");
        var externo = fabrica.ConBd(db =>
        {
            var m = new Domain.Mensaje { RemitenteId = idJuan, Origen = OrigenMensaje.Saliente, Asunto = "Presupuesto" };
            var cliente = db.ContactosExternos.Single(c => c.Email == "cliente.aprobado@example.com");
            m.Destinatarios.Add(new MensajeDestinatario { ContactoExternoId = cliente.Id, DireccionEnvio = cliente.Email });
            db.Mensajes.Add(m);
            db.SaveChanges();
            return m.Id;
        });

        // Juan participa en ese correo, así que se le explica por qué no (como la regla respuesta_otro_tipo de la BD)
        var respuesta = await juan.PostAsJsonAsync("/api/interno/mensajes", Mensaje(["ana@amason.com"], "Re: Presupuesto", respuestaA: externo));
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("otro mensaje interno", await respuesta.Content.ReadAsStringAsync());
        // Y el correo externo no aparece en el correo interno
        Assert.Equal(HttpStatusCode.NotFound, (await juan.GetAsync($"/api/interno/mensajes/{externo}")).StatusCode);
    }

    // ---------- Carpetas ----------

    [Fact]
    public async Task Eliminar_lo_manda_a_la_papelera_solo_de_quien_lo_elimina()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var ana = await fabrica.ClienteWebAsync("ana@amason.com");
        var id = await EnviarAsync(juan, ["ana@amason.com"], "Para borrar");

        Assert.Equal(HttpStatusCode.NoContent, (await ana.DeleteAsync($"/api/interno/mensajes/{id}")).StatusCode);
        Assert.False(await EstaEnAsync(ana, "recibidos", id));
        Assert.True(await EstaEnAsync(ana, "recibidos?carpeta=Papelera", id));
        Assert.True(await EstaEnAsync(juan, "enviados", id));          // Juan lo sigue teniendo

        Assert.Equal(HttpStatusCode.NoContent, (await juan.DeleteAsync($"/api/interno/mensajes/{id}")).StatusCode);
        Assert.False(await EstaEnAsync(juan, "enviados", id));
        Assert.True(await EstaEnAsync(juan, "enviados?carpeta=Papelera", id));

        Assert.Equal(HttpStatusCode.NoContent, (await ana.PostAsync($"/api/interno/mensajes/{id}/restaurar", null)).StatusCode);
        Assert.True(await EstaEnAsync(ana, "recibidos", id));
        Assert.False(await EstaEnAsync(juan, "enviados", id));         // restaurar de Ana no toca a Juan
    }

    [Fact]
    public async Task Lo_que_hace_un_destinatario_no_cambia_nada_a_los_demas()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var ana = await fabrica.ClienteWebAsync("ana@amason.com");
        var pedro = await fabrica.ClienteWebAsync("pedro@amason.com");
        var id = await EnviarAsync(juan, ["ana@amason.com", "pedro@amason.com"], "Para los dos");

        await ana.GetAsync($"/api/interno/mensajes/{id}");      // Ana lo lee...
        await ana.DeleteAsync($"/api/interno/mensajes/{id}");   // ...y lo borra

        var dePedro = fabrica.ConBd(db => db.MensajeDestinatarios.Single(d => d.MensajeId == id && d.Usuario!.Email == "pedro@amason.com"));
        Assert.Equal(CarpetaRecibido.Entrada, dePedro.Carpeta);
        Assert.False(dePedro.Leido);
        Assert.True(await EstaEnAsync(pedro, "recibidos", id));
        Assert.True(await EstaEnAsync(juan, "enviados", id));
    }

    [Fact]
    public async Task Archivar_y_marcar_como_no_leido()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var ana = await fabrica.ClienteWebAsync("ana@amason.com");
        var id = await EnviarAsync(juan, ["ana@amason.com"], "Para archivar");
        await ana.GetAsync($"/api/interno/mensajes/{id}"); // leído

        await ana.PostAsync($"/api/interno/mensajes/{id}/no-leido", null);
        Assert.False(fabrica.ConBd(db => db.MensajeDestinatarios.Single(d => d.MensajeId == id).Leido));

        await ana.PostAsync($"/api/interno/mensajes/{id}/archivar", null);
        Assert.False(await EstaEnAsync(ana, "recibidos", id));
        Assert.True(await EstaEnAsync(ana, "recibidos?carpeta=Archivados", id));
    }

    // ---------- Listas ----------

    [Fact]
    public async Task Las_listas_van_por_paginas_y_lo_mas_nuevo_primero()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var elena = await fabrica.ClienteWebAsync("elena@amason.com");
        var ids = new List<int>();
        for (var i = 1; i <= 3; i++)
            ids.Add(await EnviarAsync(juan, ["elena@amason.com"], $"Paginado {i}"));

        var pagina1 = await elena.GetFromJsonAsync<JsonElement>("/api/interno/recibidos?pagina=1&tamano=2");
        var pagina2 = await elena.GetFromJsonAsync<JsonElement>("/api/interno/recibidos?pagina=2&tamano=2");

        Assert.True(pagina1.GetProperty("total").GetInt32() >= 3);
        Assert.Equal([ids[2], ids[1]], Elementos(pagina1).Select(m => m.GetProperty("id").GetInt32()).ToList());
        Assert.Equal(ids[0], Elementos(pagina2).First().GetProperty("id").GetInt32());
    }

    [Theory]
    [InlineData("pagina=0")]
    [InlineData("tamano=0")]
    [InlineData("tamano=101")]
    [InlineData("carpeta=Inventada")]
    public async Task Pagina_o_carpeta_no_validas_devuelven_400(string consulta)
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        Assert.Equal(HttpStatusCode.BadRequest, (await juan.GetAsync($"/api/interno/recibidos?{consulta}")).StatusCode);
    }

    [Fact]
    public async Task Destinatarios_solo_lista_cuentas_amason_activas()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var todos = await juan.GetFromJsonAsync<JsonElement[]>("/api/interno/destinatarios");
        var emails = todos!.Select(p => p.GetProperty("email").GetString()).ToList();

        Assert.Contains("pedro@amason.com", emails);
        Assert.DoesNotContain("antiguo@amason.com", emails);
        Assert.DoesNotContain("punto.norte@example.com", emails);

        var buscados = await juan.GetFromJsonAsync<JsonElement[]>("/api/interno/destinatarios?buscar=MARTÍ");
        Assert.Contains(buscados!, p => p.GetProperty("email").GetString() == "ana@amason.com"); // Ana Martín
    }

    [Fact]
    public async Task Las_respuestas_no_llevan_datos_internos()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        await EnviarAsync(juan, ["ana@amason.com"], "Datos");
        var texto = await juan.GetStringAsync("/api/interno/enviados") + await juan.GetStringAsync("/api/interno/destinatarios");

        Assert.DoesNotContain("passwordHash", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("securityStamp", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("etiquetaCorreo", texto, StringComparison.OrdinalIgnoreCase);
    }

    // ---------- Ayudas ----------

    private static object Mensaje(string[] para, string asunto = "Hola", string cuerpo = "Texto", int? respuestaA = null) =>
        new { para, asunto, cuerpo, respuestaA };

    private static async Task<int> EnviarAsync(HttpClient cliente, string[] para, string asunto, string cuerpo = "Texto", int? respuestaA = null)
    {
        var respuesta = await cliente.PostAsJsonAsync("/api/interno/mensajes", Mensaje(para, asunto, cuerpo, respuestaA));
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    private static async Task<List<int>> HiloAsync(HttpClient cliente, int id) =>
        (await cliente.GetFromJsonAsync<JsonElement[]>($"/api/interno/mensajes/{id}/hilo"))!
        .Select(m => m.GetProperty("id").GetInt32()).ToList();

    private static async Task<bool> EstaEnAsync(HttpClient cliente, string lista, int id)
    {
        var separador = lista.Contains('?') ? "&" : "?";
        var pagina = await cliente.GetFromJsonAsync<JsonElement>($"/api/interno/{lista}{separador}tamano=100");
        return Elementos(pagina).Any(m => m.GetProperty("id").GetInt32() == id);
    }

    private static async Task<int> NoLeidosAsync(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<JsonElement>("/api/interno/no-leidos")).GetProperty("total").GetInt32();

    private static IEnumerable<JsonElement> Elementos(JsonElement pagina) => pagina.GetProperty("elementos").EnumerateArray();

    private int IdDe(string email) => fabrica.ConBd(db => db.Usuarios.Single(u => u.Email == email).Id);
}
