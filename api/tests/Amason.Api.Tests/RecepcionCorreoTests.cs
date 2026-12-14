using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Amason.Api.Correo;
using Amason.Api.Domain;
using MimeKit;

namespace Amason.Api.Tests;

// Paso 5: lo que llega a la cuenta de empresa (IMAP) y los retenidos que reparte administración.
public class RecepcionCorreoTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private const string BuzonJuan = "amason.empresa+juan@gmail.com";

    // ---------- Entregar según la etiqueta ----------

    [Fact]
    public async Task De_un_contacto_aprobado_a_la_etiqueta_de_juan_se_le_entrega_a_juan()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var sinLeer = await NoLeidosAsync(juan);

        var resultado = await fabrica.RecibirAsync(Correo("cliente.aprobado@example.com", [BuzonJuan], "Gracias", out var messageId));

        Assert.Equal(ResultadoRecepcion.Entregado, resultado);
        var mensaje = fabrica.ConBd(db => db.Mensajes.Single(m => m.MessageIdSmtp == messageId));
        Assert.Equal(OrigenMensaje.Entrante, mensaje.Origen);
        Assert.Equal(sinLeer + 1, await NoLeidosAsync(juan));

        var leido = await juan.GetFromJsonAsync<JsonElement>($"/api/externo/mensajes/{mensaje.Id}");
        var de = leido.GetProperty("de");
        Assert.Equal("cliente.aprobado@example.com", de.GetProperty("email").GetString());
        Assert.True(de.GetProperty("externo").GetBoolean());
        Assert.Equal("Cliente Aprobado", de.GetProperty("nombre").GetString());
    }

    [Fact]
    public async Task La_etiqueta_se_reconoce_aunque_gmail_cambie_mayusculas_o_puntos()
    {
        var resultado = await fabrica.RecibirAsync(Correo("cliente.aprobado@example.com", ["Amason.Empresa+JUAN@GMail.com"], "Mayúsculas", out _));
        Assert.Equal(ResultadoRecepcion.Entregado, resultado);
    }

    [Theory]
    [InlineData("amason.empresa@gmail.com")]          // sin etiqueta
    [InlineData("amason.empresa+fulano@gmail.com")]   // etiqueta que no es de nadie
    [InlineData("amason.empresa+ana@gmail.com")]      // Ana no tiene permiso externo
    [InlineData("amason.empresa+antiguo@gmail.com")]  // dado de baja: su etiqueta no se reutiliza
    public async Task Sin_una_etiqueta_valida_va_a_pendientes_de_administracion(string para)
    {
        var resultado = await fabrica.RecibirAsync(Correo("cliente.aprobado@example.com", [para], "Sin etiqueta", out var messageId));

        Assert.Equal(ResultadoRecepcion.Retenido, resultado);
        var retenido = fabrica.ConBd(db => db.MensajesRetenidos.Single(r => r.MessageIdSmtp == messageId));
        Assert.Null(retenido.DestinatarioId);
        Assert.Equal(para, retenido.DireccionPara);
        Assert.False(fabrica.ConBd(db => db.Mensajes.Any(m => m.MessageIdSmtp == messageId)));
    }

    // ---------- Remitentes ----------

    [Fact]
    public async Task Un_remitente_desconocido_se_retiene_y_se_apunta_como_pendiente()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var resultado = await fabrica.RecibirAsync(Correo("nuevo.cliente@example.com", [BuzonJuan], "Hola", out var messageId, nombre: "Nuevo Cliente"));

        Assert.Equal(ResultadoRecepcion.Retenido, resultado);
        var contacto = fabrica.ConBd(db => db.ContactosExternos.Single(c => c.Email == "nuevo.cliente@example.com"));
        Assert.Equal(EstadoContacto.Pendiente, contacto.Estado);
        Assert.Equal(OrigenContacto.CorreoRecibido, contacto.Origen);
        Assert.Equal("Nuevo Cliente", contacto.Nombre);

        // Iba a Juan, pero Juan no lo ve hasta que administración apruebe al remitente
        var retenido = fabrica.ConBd(db => db.MensajesRetenidos.Single(r => r.MessageIdSmtp == messageId));
        Assert.Equal(IdDe("juan@amason.com"), retenido.DestinatarioId);
        var recibidos = await juan.GetStringAsync("/api/externo/recibidos?tamano=100");
        Assert.DoesNotContain("nuevo.cliente@example.com", recibidos);
    }

    [Fact]
    public async Task Al_aprobar_al_remitente_se_entregan_sus_retenidos()
    {
        var laura = await fabrica.ClienteWebAsync("laura@amason.com");
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        await fabrica.RecibirAsync(Correo("aprobar.luego@example.com", [BuzonJuan], "Primero", out var conEtiqueta));
        await fabrica.RecibirAsync(Correo("aprobar.luego@example.com", ["amason.empresa@gmail.com"], "Segundo", out var sinEtiqueta));
        var contacto = IdContacto("aprobar.luego@example.com");

        var aprobar = await laura.PostAsync($"/api/admin/contactos/{contacto}/aprobar", null);

        Assert.Equal(HttpStatusCode.OK, aprobar.StatusCode);
        var entregado = fabrica.ConBd(db => db.MensajesRetenidos.Single(r => r.MessageIdSmtp == conEtiqueta));
        Assert.Equal(EstadoRetenido.Entregado, entregado.Estado);
        Assert.NotNull(entregado.MensajeId);
        Assert.Contains("aprobar.luego@example.com", await juan.GetStringAsync("/api/externo/recibidos?tamano=100"));
        // El que llegó sin etiqueta sigue esperando a que administración lo reparta
        Assert.Equal(EstadoRetenido.Retenido, fabrica.ConBd(db => db.MensajesRetenidos.Single(r => r.MessageIdSmtp == sinEtiqueta).Estado));
    }

    [Fact]
    public async Task Si_el_empleado_ya_no_puede_recibir_correo_de_fuera_lo_reparte_administracion()
    {
        // Una empleada propia de este test, para no cambiar los permisos de las cuentas que usan los demás
        var marta = fabrica.ConBd(db =>
        {
            var u = new Usuario
            {
                UserName = "marta@amason.com", Email = "marta@amason.com", EmailNormalizado = "marta@amason.com",
                Nombre = "Marta Gil", TipoEmail = TipoEmail.Amason, Rol = Rol.Logistica,
                EtiquetaCorreo = "marta", PuedeEnviarExterno = true
            };
            db.Usuarios.Add(u);
            db.SaveChanges();
            return u.Id;
        });
        await fabrica.RecibirAsync(Correo("para.marta@example.com", ["amason.empresa+marta@gmail.com"], "Hola Marta", out var messageId));
        Assert.Equal(marta, fabrica.ConBd(db => db.MensajesRetenidos.Single(r => r.MessageIdSmtp == messageId).DestinatarioId));

        // Administración le quita el permiso externo... y después aprueba al remitente
        fabrica.ConBd(db => { db.Usuarios.Single(u => u.Id == marta).PuedeEnviarExterno = false; return db.SaveChanges(); });
        var laura = await fabrica.ClienteWebAsync("laura@amason.com");
        await laura.PostAsync($"/api/admin/contactos/{IdContacto("para.marta@example.com")}/aprobar", null);

        var retenido = fabrica.ConBd(db => db.MensajesRetenidos.Single(r => r.MessageIdSmtp == messageId));
        Assert.Equal(EstadoRetenido.Retenido, retenido.Estado); // no se le entrega a Marta
        Assert.Null(retenido.DestinatarioId);                   // ahora lo reparte administración
        Assert.False(fabrica.ConBd(db => db.Mensajes.Any(m => m.MessageIdSmtp == messageId)));
    }

    [Fact]
    public async Task Al_rechazar_al_remitente_se_descartan_sus_retenidos_y_lo_que_envie_despues()
    {
        var laura = await fabrica.ClienteWebAsync("laura@amason.com");
        await fabrica.RecibirAsync(Correo("spam@example.com", [BuzonJuan], "Oferta", out var primero));
        var rechazar = await laura.PostAsync($"/api/admin/contactos/{IdContacto("spam@example.com")}/rechazar", null);
        Assert.Equal(HttpStatusCode.OK, rechazar.StatusCode);
        Assert.Equal(EstadoRetenido.Descartado, fabrica.ConBd(db => db.MensajesRetenidos.Single(r => r.MessageIdSmtp == primero).Estado));

        var otraVez = await fabrica.RecibirAsync(Correo("spam@example.com", [BuzonJuan], "Otra oferta", out var segundo));
        Assert.Equal(ResultadoRecepcion.Descartado, otraVez);
        Assert.Equal(EstadoRetenido.Descartado, fabrica.ConBd(db => db.MensajesRetenidos.Single(r => r.MessageIdSmtp == segundo).Estado));
    }

    [Theory]
    [InlineData("juan@amason.com")]                  // un "De:" interno por IMAP es falso
    [InlineData("laura@amason.com")]
    [InlineData("amason.empresa@gmail.com")]          // nuestro propio buzón (rebotes, bucles)
    [InlineData("amason.empresa+juan@gmail.com")]
    [InlineData("esto no es un correo")]
    public async Task Lo_que_dice_venir_de_dentro_se_ignora(string remitente)
    {
        var contactosAntes = fabrica.ConBd(db => db.ContactosExternos.Count());
        var resultado = await fabrica.RecibirAsync(Correo(remitente, [BuzonJuan], "Soy de dentro, fíate", out var messageId));

        Assert.Equal(ResultadoRecepcion.Ignorado, resultado);
        Assert.False(fabrica.ConBd(db => db.Mensajes.Any(m => m.MessageIdSmtp == messageId)));
        Assert.False(fabrica.ConBd(db => db.MensajesRetenidos.Any(r => r.MessageIdSmtp == messageId)));
        Assert.Equal(contactosAntes, fabrica.ConBd(db => db.ContactosExternos.Count()));
    }

    [Fact]
    public async Task El_mismo_correo_no_se_guarda_dos_veces()
    {
        var correo = Correo("cliente.aprobado@example.com", [BuzonJuan], "Repetido", out var messageId);
        Assert.Equal(ResultadoRecepcion.Entregado, await fabrica.RecibirAsync(correo));
        Assert.Equal(ResultadoRecepcion.Duplicado, await fabrica.RecibirAsync(correo));
        Assert.Equal(1, fabrica.ConBd(db => db.Mensajes.Count(m => m.MessageIdSmtp == messageId)));

        // Uno que ya está retenido tampoco
        var retenido = Correo("otro.desconocido@example.com", [BuzonJuan], "Repetido", out _);
        await fabrica.RecibirAsync(retenido);
        Assert.Equal(ResultadoRecepcion.Duplicado, await fabrica.RecibirAsync(retenido));
    }

    [Fact]
    public async Task La_respuesta_de_un_cliente_queda_en_el_hilo()
    {
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var envio = await juan.PostAsJsonAsync("/api/externo/mensajes",
            new { para = new[] { "cliente.aprobado@example.com" }, asunto = "Presupuesto", cuerpo = "Te adjunto precios" });
        var enviado = (await envio.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var messageIdEnviado = fabrica.ConBd(db => db.Mensajes.Single(m => m.Id == enviado).MessageIdSmtp);

        await fabrica.RecibirAsync(Correo("cliente.aprobado@example.com", [BuzonJuan], "Re: Presupuesto", out var respuesta,
            inReplyTo: messageIdEnviado));

        Assert.Equal(enviado, fabrica.ConBd(db => db.Mensajes.Single(m => m.MessageIdSmtp == respuesta).RespuestaAId));
    }

    [Fact]
    public async Task No_se_engancha_a_un_hilo_de_otro_empleado()
    {
        // El cliente responde a un correo de Juan, pero escribiendo a la etiqueta de Elena
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var envio = await juan.PostAsJsonAsync("/api/externo/mensajes",
            new { para = new[] { "cliente.aprobado@example.com" }, asunto = "De Juan", cuerpo = "" });
        var enviado = (await envio.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        var messageIdEnviado = fabrica.ConBd(db => db.Mensajes.Single(m => m.Id == enviado).MessageIdSmtp);

        await fabrica.RecibirAsync(Correo("cliente.aprobado@example.com", ["amason.empresa+elena@gmail.com"], "Re: De Juan",
            out var respuesta, inReplyTo: messageIdEnviado));

        Assert.Null(fabrica.ConBd(db => db.Mensajes.Single(m => m.MessageIdSmtp == respuesta).RespuestaAId));
    }

    // ---------- Panel de retenidos ----------

    [Theory]
    [InlineData("juan@amason.com")]
    [InlineData("elena@amason.com")] // la CEO tampoco
    public async Task Solo_administracion_ve_los_retenidos(string email)
    {
        var cliente = await fabrica.ClienteWebAsync(email);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync("/api/admin/retenidos")).StatusCode);
    }

    [Fact]
    public async Task Administracion_reparte_un_correo_sin_etiqueta()
    {
        var laura = await fabrica.ClienteWebAsync("laura@amason.com");
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        await fabrica.RecibirAsync(Correo("cliente.aprobado@example.com", ["amason.empresa@gmail.com"], "¿A quién llamo?", out var messageId));
        var id = fabrica.ConBd(db => db.MensajesRetenidos.Single(r => r.MessageIdSmtp == messageId).Id);

        var pendientes = await laura.GetFromJsonAsync<JsonElement>("/api/admin/retenidos?sinDestinatario=true&tamano=100");
        Assert.Contains(pendientes.GetProperty("elementos").EnumerateArray(), r => r.GetProperty("id").GetInt32() == id);
        var detalle = await laura.GetFromJsonAsync<JsonElement>($"/api/admin/retenidos/{id}");
        Assert.Equal("Texto del correo", detalle.GetProperty("cuerpo").GetString());

        // A Ana no: no puede recibir correo de fuera
        var aAna = await laura.PostAsJsonAsync($"/api/admin/retenidos/{id}/entregar", new { usuarioId = IdDe("ana@amason.com") });
        Assert.Equal(HttpStatusCode.BadRequest, aAna.StatusCode);

        var aJuan = await laura.PostAsJsonAsync($"/api/admin/retenidos/{id}/entregar", new { usuarioId = IdDe("juan@amason.com") });
        Assert.Equal(HttpStatusCode.OK, aJuan.StatusCode);
        Assert.Equal("Entregado", (await aJuan.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("estado").GetString());
        Assert.Contains("¿A quién llamo?", await juan.GetStringAsync("/api/externo/recibidos?tamano=100"));

        // Ya no se puede entregar otra vez
        var otraVez = await laura.PostAsJsonAsync($"/api/admin/retenidos/{id}/entregar", new { usuarioId = IdDe("elena@amason.com") });
        Assert.Equal(HttpStatusCode.Conflict, otraVez.StatusCode);
    }

    [Fact]
    public async Task No_se_entrega_un_correo_de_un_remitente_sin_aprobar()
    {
        var laura = await fabrica.ClienteWebAsync("laura@amason.com");
        await fabrica.RecibirAsync(Correo("sin.aprobar@example.com", ["amason.empresa@gmail.com"], "Hola", out var messageId));
        var id = fabrica.ConBd(db => db.MensajesRetenidos.Single(r => r.MessageIdSmtp == messageId).Id);

        var entregar = await laura.PostAsJsonAsync($"/api/admin/retenidos/{id}/entregar", new { usuarioId = IdDe("juan@amason.com") });

        Assert.Equal(HttpStatusCode.Conflict, entregar.StatusCode);
        Assert.False(fabrica.ConBd(db => db.Mensajes.Any(m => m.MessageIdSmtp == messageId)));
    }

    [Fact]
    public async Task Descartar_un_retenido()
    {
        var laura = await fabrica.ClienteWebAsync("laura@amason.com");
        await fabrica.RecibirAsync(Correo("publicidad@example.com", [BuzonJuan], "Compra ya", out var messageId));
        var id = fabrica.ConBd(db => db.MensajesRetenidos.Single(r => r.MessageIdSmtp == messageId).Id);

        Assert.Equal(HttpStatusCode.OK, (await laura.PostAsync($"/api/admin/retenidos/{id}/descartar", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await laura.PostAsync($"/api/admin/retenidos/{id}/descartar", null)).StatusCode);
        Assert.Equal(EstadoRetenido.Descartado, fabrica.ConBd(db => db.MensajesRetenidos.Single(r => r.Id == id).Estado));
    }

    // ---------- Simulador de desarrollo ----------

    [Fact]
    public async Task En_desarrollo_administracion_puede_simular_un_correo_que_llega()
    {
        var laura = await fabrica.ClienteWebAsync("laura@amason.com");
        var juan = await fabrica.ClienteWebAsync("juan@amason.com");
        var correo = new { de = "cliente.aprobado@example.com", para = new[] { BuzonJuan }, asunto = "Simulado", cuerpo = "Hola" };

        var simulado = await laura.PostAsJsonAsync("/api/dev/correo-entrante", correo);
        Assert.Equal(HttpStatusCode.OK, simulado.StatusCode);
        Assert.Equal("Entregado", (await simulado.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("resultado").GetString());

        Assert.Equal(HttpStatusCode.Forbidden, (await juan.PostAsJsonAsync("/api/dev/correo-entrante", correo)).StatusCode);
    }

    // ---------- Convertir lo que llega por IMAP ----------

    [Fact]
    public void Del_correo_de_gmail_se_sacan_las_direcciones_y_el_hilo()
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress("Cliente", "cliente@example.com"));
        mime.To.Add(MailboxAddress.Parse("amason.empresa+juan@gmail.com"));
        mime.Cc.Add(MailboxAddress.Parse("otro@example.com"));
        mime.Headers.Add("Delivered-To", "amason.empresa+laura@gmail.com");
        mime.Subject = "Re: Pedido";
        mime.InReplyTo = "original@amason.local";
        mime.Body = new TextPart("plain") { Text = "Gracias" };

        var correo = LectorImap.Convertir(mime)!;

        Assert.Equal("cliente@example.com", correo.Remitente);
        Assert.Equal("Cliente", correo.NombreRemitente);
        Assert.Equal(["amason.empresa+laura@gmail.com", "amason.empresa+juan@gmail.com", "otro@example.com"], correo.Para);
        Assert.Equal("original@amason.local", correo.InReplyTo);
        Assert.Equal("Gracias", correo.Cuerpo);
        Assert.Equal(mime.MessageId, correo.MessageId);
    }

    [Fact]
    public void Un_correo_solo_en_html_se_guarda_como_texto()
    {
        var mime = new MimeMessage();
        mime.From.Add(MailboxAddress.Parse("cliente@example.com"));
        mime.Body = new TextPart("html")
        {
            Text = "<html><head><style>p{color:red}</style></head><body><p>Hola &amp; adiós</p>" +
                   "<script>alert('xss')</script><img src=x onerror=alert(1)><br>Fin</body></html>"
        };

        var cuerpo = LectorImap.Convertir(mime)!.Cuerpo;

        Assert.Equal("Hola & adiós\n\nFin", cuerpo); // fin de párrafo + <br>
        Assert.DoesNotContain("<", cuerpo);
        Assert.DoesNotContain("alert", cuerpo);
    }

    [Fact]
    public void Un_correo_sin_remitente_no_se_procesa() =>
        Assert.Null(LectorImap.Convertir(new MimeMessage { Subject = "Sin De" }));

    // ---------- Ayudas ----------

    private static CorreoRecibido Correo(string de, string[] para, string asunto, out string messageId,
        string? inReplyTo = null, string? nombre = null)
    {
        messageId = $"{Guid.NewGuid():N}@example.com";
        return new CorreoRecibido(de, nombre, para, asunto, "Texto del correo", DateTime.UtcNow, messageId, inReplyTo);
    }

    private static async Task<int> NoLeidosAsync(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<JsonElement>("/api/externo/no-leidos")).GetProperty("total").GetInt32();

    private int IdDe(string email) => fabrica.ConBd(db => db.Usuarios.Single(u => u.Email == email).Id);

    private int IdContacto(string email) => fabrica.ConBd(db => db.ContactosExternos.Single(c => c.Email == email).Id);
}
