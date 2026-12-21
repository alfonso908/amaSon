using System.Net;
using System.Net.Http.Json;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Correo;
using AmaSon.Aplicacion.Registro;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AmaSon.Tests;

/// <summary>Sustituye a Gmail en las pruebas: guarda lo que se enviaría, o falla si se le pide.</summary>
public sealed class EnviadorFalso() : EnviadorSmtp(Options.Create(new OpcionesCorreo()))
{
    public List<CorreoSaliente> Enviados { get; } = [];
    public bool Fallar { get; set; }

    public List<string> Remitentes { get; } = [];

    public override Task<string> EnviarAsync(string cuenta, string passwordApp, string nombreRemitente, CorreoSaliente correo,
        string? direccionRemitente = null, CancellationToken ct = default)
    {
        if (Fallar) throw new IOException("Gmail no responde");
        Enviados.Add(correo);
        Remitentes.Add(direccionRemitente ?? cuenta);
        return Task.FromResult(correo.MessageId ?? "<prueba@amason.local>");
    }
}

public class ParecidosTests
{
    private static readonly string[] Empleados = ["carlos.amason@gmail.com", "laura.amason@gmail.com"];

    [Theory]
    [InlineData("amason.empresa+carlos@gmail.com", "carlos")]
    [InlineData("Amason.Empresa+Laura@Gmail.com", "laura")]
    [InlineData("amason.empresa@gmail.com", null)]
    [InlineData("otro+carlos@gmail.com", null)]
    public void La_etiqueta_sale_de_la_direccion_del_buzon(string direccion, string? esperada) =>
        Assert.Equal(esperada, BuzonEmpresa.Etiqueta("amason.empresa@gmail.com", direccion));

    [Fact]
    public void La_direccion_externa_lleva_la_etiqueta() =>
        Assert.Equal("amason.empresa+carlos@gmail.com", BuzonEmpresa.DireccionExterna("amason.empresa@gmail.com", "carlos"));

    [Theory]
    [InlineData("carlos.amas0n@gmail.com", "carlos.amason@gmail.com")]
    [InlineData("carl0s.amason@gmail.com", "carlos.amason@gmail.com")]
    [InlineData("lavra.amason@gmail.com", "laura.amason@gmail.com")]
    [InlineData("carlosamason@gmail.com", "carlos.amason@gmail.com")]
    [InlineData("carlos.amason@gmail.com", null)]
    [InlineData("ofertas@promo-envios.com", null)]
    [InlineData("lucia.fernandez@gmail.com", null)]
    public void Avisa_de_las_direcciones_que_imitan_a_un_trabajador(string email, string? esperado) =>
        Assert.Equal(esperado, Parecidos.Buscar(email, Empleados));

    [Theory]
    [InlineData(5L, 1L, 1L, 9L, 5L)]           // lo normal: sigue donde lo dejó
    [InlineData(5L, null, 1L, 9L, 5L)]         // sin UIDVALIDITY guardado, el contador cabe en el buzón: vale
    [InlineData(null, null, 1L, 9L, null)]     // cuenta nueva: los dos últimos días
    [InlineData(1047L, 662211L, 1L, 9L, null)] // datos de ejemplo de otro buzón: empieza de cero
    [InlineData(1047L, 1L, 1L, 9L, null)]      // mismo UIDVALIDITY pero el contador va por delante del buzón
    [InlineData(1047L, null, 1L, 9L, null)]
    [InlineData(8L, 1L, 1L, 9L, 8L)]           // ya ha leído el último: no hay nada nuevo, pero vale
    [InlineData(5L, 1L, 1L, null, 5L)]         // el servidor no dice el siguiente UID: no se comprueba
    public void El_contador_de_imap_solo_vale_si_es_de_ese_buzon(long? ultimo, long? validezGuardada, long validezBuzon, long? siguiente, long? esperado) =>
        Assert.Equal(esperado, LectorImap.DesdeUid(ultimo, validezGuardada, validezBuzon, siguiente));

    [Fact]
    public void Del_html_solo_queda_el_texto()
    {
        var texto = LectorImap.SinEtiquetas("<html><head><style>p{}</style></head><body><p>Hola</p><script>alert(1)</script><p>Adiós &amp; gracias</p></body></html>");

        Assert.Equal("Hola\nAdiós & gracias", texto);
    }
}

public class CorreoTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    private async Task Recibir(IServiceScope ambito)
    {
        var cuenta = await ambito.ServiceProvider.GetRequiredService<AmasonContext>().CuentaCorreo.FirstAsync(c => c.Activa == true);
        var enviado = api.Smtp.Enviados[^1];
        var entrada = new CorreoEntrante(1, enviado.MessageId, cuenta.Email, null, enviado.Asunto, enviado.Cuerpo, DateTime.Now, [], enviado.Para);
        var receptor = ambito.ServiceProvider.GetRequiredService<ServicioRecepcion>();
        await receptor.ImportarAsync(cuenta, entrada);
        await receptor.ImportarAsync(cuenta, entrada);
    }

    [FactBd]
    public async Task Cada_destinatario_lleva_su_etiqueta()
    {
        var carlos = await api.ClienteDeAsync("carlos");
        var elena = await api.ClienteDeAsync("elena");
        string[] direcciones = ["Laura@amason.com", "lucia.fernandez@gmail.com", "ofertas@promo-envios.com", "carlos.amas0n@gmail.com", "no es un correo"];

        var r = await (await carlos.PostAsJsonAsync("/api/correo/destinatarios/comprobar", new { direcciones })).Content.ReadFromJsonAsync<List<DestinatarioComprobado>>();
        var sinPermiso = await (await elena.PostAsJsonAsync("/api/correo/destinatarios/comprobar", new { direcciones = new[] { "lucia.fernandez@gmail.com" } }))
            .Content.ReadFromJsonAsync<List<DestinatarioComprobado>>();

        Assert.Equal(["pertenece", "en_lista", "no_pertenece", "no_pertenece", "no_pertenece"], r!.Select(d => d.Tipo));
        Assert.Equal("laura@amason.com", r[0].Email);
        Assert.True(r[1].PuedeEnviar);
        Assert.Contains("pendiente", r[2].Motivo);
        Assert.Equal("amason.empresa@gmail.com", Parecidos.Buscar("amas0n.empresa@gmail.com", ["amason.empresa@gmail.com"]));
        Assert.False(sinPermiso!.Single().PuedeEnviar);
    }

    [FactBd]
    public async Task Cada_uno_ve_solo_su_correo_y_lo_de_fuera_viene_marcado()
    {
        var carlos = await api.ClienteDeAsync("carlos");
        var sergio = await api.ClienteDeAsync("sergio");
        var marta = await api.ClienteDeAsync("marta");

        var entrada = await carlos.GetFromJsonAsync<List<ResumenMensaje>>("/api/correo/carpetas/entrada");
        var pendientes = await carlos.GetFromJsonAsync<List<ResumenMensaje>>("/api/correo/carpetas/pendientes");
        var ajeno = await marta.GetAsync("/api/correo/mensajes/1");
        var sinCuenta = await sergio.GetAsync("/api/correo/carpetas/entrada");   // recién llegado, sin permisos

        Assert.Contains(entrada!, m => m.Asunto == "Pedidos pendientes de revisar" && !m.Externo);
        Assert.Contains(entrada!, m => m.Asunto == "Consulta sobre un envío" && m.Externo && m.De.Email == "pedidos@modasur.es");
        Assert.Contains(pendientes!, m => m.Asunto == "Oferta de cajas al por mayor");
        Assert.Equal(HttpStatusCode.NotFound, ajeno.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, sinCuenta.StatusCode);
    }

    [FactBd]
    public async Task Interno_y_externo_salen_por_smtp_y_el_interno_se_confirma_una_vez()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, correo) = await PrepararAsync(ambito);
        await using var t = await bd.Database.BeginTransactionAsync();
        api.Smtp.Enviados.Clear();
        api.Smtp.Remitentes.Clear();

        var interno = await correo.EnviarAsync(2, null, new PeticionCorreo(["carlos@amason.com"], "Prueba interna", "Hola"));
        Assert.Equal("amason.empresa+carlos@gmail.com", Assert.Single(Assert.Single(api.Smtp.Enviados).Para));
        Assert.DoesNotContain(await correo.ListarAsync(3, "entrada"), m => m.Id == interno);
        await Recibir(ambito);
        Assert.Single(await correo.ListarAsync(3, "entrada"), m => m.Id == interno);
        api.Smtp.Enviados.Clear();
        api.Smtp.Remitentes.Clear();
        var externo = await correo.EnviarAsync(2, null, new PeticionCorreo(["lucia.fernandez@gmail.com"], "Prueba de envío", "Hola"));
        var mezcla = await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
            correo.EnviarAsync(2, null, new PeticionCorreo(["carlos@amason.com", "lucia.fernandez@gmail.com"], "Mezcla", "Hola")));

        var enviado = Assert.Single(api.Smtp.Enviados);
        Assert.Equal(["lucia.fernandez@gmail.com"], enviado.Para);
        Assert.Equal("amason.empresa+laura@gmail.com", Assert.Single(api.Smtp.Remitentes));
        Assert.Equal(400, mezcla.Estado);
        Assert.Contains(await correo.ListarAsync(3, "entrada"), m => m.Id == interno);
        Assert.Contains(await correo.ListarAsync(2, "enviados"), m => m.Id == interno);
        Assert.Contains(await correo.ListarAsync(2, "enviados"), m => m.Id == externo);
        Assert.Equal("interno", (await bd.Mensaje.FindAsync(interno))!.Sentido);
    }

    [FactBd]
    public async Task Si_gmail_falla_no_sale_a_nadie_y_queda_en_borradores()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, correo) = await PrepararAsync(ambito);
        await using var t = await bd.Database.BeginTransactionAsync();
        api.Smtp.Fallar = true;

        try
        {
            var error = await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
                correo.EnviarAsync(2, null, new PeticionCorreo(["lucia.fernandez@gmail.com"], "No sale", "Hola")));

            Assert.Equal(502, error.Estado);
            Assert.DoesNotContain(await correo.ListarAsync(2, "enviados"), m => m.Asunto == "No sale");
            Assert.Contains(await correo.ListarAsync(2, "borradores"), m => m.Asunto == "No sale");
        }
        finally
        {
            api.Smtp.Fallar = false;
        }
    }

    [FactBd]
    public async Task No_se_envia_a_quien_no_pertenece_ni_sin_permiso_de_escribir()
    {
        using var ambito = api.Services.CreateScope();
        var (_, correo) = await PrepararAsync(ambito);

        var fuera = await Assert.ThrowsAsync<ExcepcionNegocio>(() => correo.EnviarAsync(3, null, new PeticionCorreo(["ofertas@promo-envios.com"], "Hola", "")));
        var soloLeer = await Assert.ThrowsAsync<ExcepcionNegocio>(() => correo.EnviarAsync(5, null, new PeticionCorreo(["carlos@amason.com"], "Hola", "")));

        Assert.Equal(400, fuera.Estado);
        Assert.Contains("ofertas@promo-envios.com", fuera.Message);
        Assert.Equal(403, soloLeer.Estado);   // Javier (contabilidad) solo puede leer
    }

    [FactBd]
    public async Task Un_borrador_con_adjunto_se_envia_y_solo_lo_descargan_los_suyos()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, correo) = await PrepararAsync(ambito);
        await using var t = await bd.Database.BeginTransactionAsync();

        var borrador = await correo.GuardarBorradorAsync(2, null, new PeticionCorreo(["carlos@amason.com", "nadie@ejemplo.com"], "Con adjunto", "Va el fichero"));
        var adjunto = await correo.AdjuntarAsync(2, borrador.Id, "notas.txt", 4, new MemoryStream("hola"u8.ToArray()));
        await correo.EnviarAsync(2, borrador.Id, new PeticionCorreo(["carlos@amason.com"], "Con adjunto", "Va el fichero"));
        await Recibir(ambito);

        Assert.Equal("nadie@ejemplo.com", Assert.Single(borrador.Descartados).Email);
        var (nombre, contenido) = await correo.AdjuntoAsync(3, adjunto.Id);
        Assert.Equal("notas.txt", nombre);
        Assert.Equal("hola"u8.ToArray(), contenido);
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => correo.AdjuntoAsync(4, adjunto.Id));
    }

    private sealed class GmailFalso(string pedido, AdjuntoEntrante adjunto)
        : LectorImap(Microsoft.Extensions.Options.Options.Create(new OpcionesCorreo()))
    {
        public override Task<IReadOnlyList<AdjuntoEntrante>> AdjuntosAsync(string cuenta, string passwordApp, string messageId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<AdjuntoEntrante>>(messageId == pedido ? [new("otro.txt", "nada"u8.ToArray()), adjunto] : []);
    }

    /// <summary>Lo recibió la API de un compañero: la base es la misma, pero el fichero está en su FTP.</summary>
    [FactBd]
    public async Task Un_adjunto_que_no_esta_en_el_servidor_se_vuelve_a_traer_de_gmail()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, correo) = await PrepararAsync(ambito);
        var almacen = ambito.ServiceProvider.GetRequiredService<AlmacenAdjuntos>();
        await using var t = await bd.Database.BeginTransactionAsync();
        var borrador = await correo.GuardarBorradorAsync(2, null, new PeticionCorreo(["carlos@amason.com"], "Con adjunto", "Va el fichero"));
        var id = (await correo.AdjuntarAsync(2, borrador.Id, "notas.txt", 4, new MemoryStream("hola"u8.ToArray()))).Id;
        var ruta = (await bd.Adjunto.SingleAsync(a => a.IdAdjunto == id)).RutaFichero;
        var mensaje = await bd.Mensaje.SingleAsync(m => m.IdMensaje == borrador.Id);
        (mensaje.Sentido, mensaje.MessageId) = ("saliente", "<prueba@gmail.com>");
        await bd.SaveChangesAsync();
        await almacen.BorrarAsync(ruta);
        bd.ChangeTracker.Clear();

        ServicioCorreo Con(string pedido) => ActivatorUtilities.CreateInstance<ServicioCorreo>(ambito.ServiceProvider, new GmailFalso(pedido, new("notas.txt", "hola"u8.ToArray())));
        Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => Con("<otro@gmail.com>").AdjuntoAsync(2, id))).Estado);
        Assert.Equal("hola"u8.ToArray(), (await Con("<prueba@gmail.com>").AdjuntoAsync(2, id)).Contenido);
        Assert.Equal("hola"u8.ToArray(), await almacen.LeerAsync(ruta));   // y queda en su sitio para la próxima
        await almacen.BorrarAsync(ruta);
    }

    [FactBd]
    public async Task Lo_que_llega_de_fuera_se_reparte_segun_la_lista_de_confianza()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, correo) = await PrepararAsync(ambito);
        var recepcion = ambito.ServiceProvider.GetRequiredService<ServicioRecepcion>();
        var lista = ambito.ServiceProvider.GetRequiredService<ServicioListaConfianza>();
        await using var t = await bd.Database.BeginTransactionAsync();
        var cuenta = await bd.CuentaCorreo.FirstAsync(c => c.Activa == true);
        CorreoEntrante De(string email, string asunto, string para = "amason.empresa+carlos@gmail.com") =>
            new(1, $"<{Guid.NewGuid():N}@fuera>", email, null, asunto, "Texto", DateTime.Now, [], [para]);

        await recepcion.ImportarAsync(cuenta, De("pedidos@modasur.es", "De un contacto aprobado"));
        await recepcion.ImportarAsync(cuenta, De("alguien.nuevo@ejemplo.com", "De alguien nuevo"));
        await recepcion.ImportarAsync(cuenta, De("carlos.amas0n@gmail.com", "Del rechazado"));
        await recepcion.ImportarAsync(cuenta, De("pedidos@modasur.es", "Sin etiqueta", "amason.empresa+nadie@gmail.com"));

        Assert.Contains(await correo.ListarAsync(3, "entrada"), m => m.Asunto == "De un contacto aprobado");
        // Lo que llega no pasa por la lista de confianza: con etiqueta válida, a la bandeja aunque sea nuevo
        Assert.Contains(await correo.ListarAsync(3, "entrada"), m => m.Asunto == "De alguien nuevo" && m.Externo);
        Assert.DoesNotContain(await correo.ListarAsync(3, "pendientes"), m => m.Asunto == "De alguien nuevo");
        Assert.Equal("descartado", (await bd.MensajeRetenido.FirstAsync(r => r.Asunto == "Del rechazado")).Estado);
        Assert.False(await bd.Mensaje.AnyAsync(m => m.Asunto == "Del rechazado"));

        // El remitente nuevo queda pendiente: no se le puede contestar hasta que administración lo apruebe
        var nuevo = await bd.ContactoExterno.FirstAsync(c => c.Email == "alguien.nuevo@ejemplo.com");
        Assert.Equal("pendiente", nuevo.Estado);
        await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
            correo.EnviarAsync(3, null, new PeticionCorreo(["alguien.nuevo@ejemplo.com"], "Re: De alguien nuevo", "Hola")));
        var comoEmpleado = new AmaSon.Aplicacion.Oficina.PeticionEmpleado("Alguien", "Nuevo", null, null, $"alguien.{Guid.NewGuid():N}"[..20], null, "Provisional1", 8, null);
        await lista.CambiarEstadoAsync(nuevo.IdContactoExterno, "aprobado", 2, default, new AltaContacto("empleado", null, comoEmpleado));
        var revocar = await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.CambiarEstadoAsync(nuevo.IdContactoExterno, "rechazado", 2));
        Assert.Equal(409, revocar.Estado);

        // Sin una etiqueta válida no tiene a quién ir: administración lo entrega a mano,
        // también si el remitente aún está pendiente
        await recepcion.ImportarAsync(cuenta, De("otro.nuevo@ejemplo.com", "Nuevo sin etiqueta", "amason.empresa@gmail.com"));
        var sinEtiqueta = await bd.MensajeRetenido.AsNoTracking().FirstAsync(r => r.Asunto == "Sin etiqueta");
        var nuevoSinEtiqueta = await bd.MensajeRetenido.AsNoTracking().FirstAsync(r => r.Asunto == "Nuevo sin etiqueta");
        Assert.Null(sinEtiqueta.IdDestinatario);
        Assert.Equal(("retenido", (int?)null), (nuevoSinEtiqueta.Estado, nuevoSinEtiqueta.IdDestinatario));
        await lista.EntregarAsync(sinEtiqueta.IdMensajeRetenido, 4);
        await lista.EntregarAsync(nuevoSinEtiqueta.IdMensajeRetenido, 4);
        Assert.Contains(await correo.ListarAsync(4, "entrada"), m => m.Asunto == "Sin etiqueta");
        Assert.Contains(await correo.ListarAsync(4, "entrada"), m => m.Asunto == "Nuevo sin etiqueta");
    }

    [FactBd]
    public async Task Solo_administracion_ve_la_lista_de_confianza()
    {
        var laura = await api.ClienteDeAsync("laura");
        var carlos = await api.ClienteDeAsync("carlos");

        var pendientes = await laura.GetFromJsonAsync<List<ContactoVista>>("/api/lista-confianza?estado=pendiente");
        var prohibido = await carlos.GetAsync("/api/lista-confianza");

        Assert.Equal(HttpStatusCode.Forbidden, prohibido.StatusCode);
        Assert.All(pendientes!, c => Assert.Equal("pendiente", c.Estado));
        Assert.Contains(pendientes!, c => c.Email == "ofertas@promo-envios.com" && c.Retenidos.Any(r => r.Asunto == "Oferta de cajas al por mayor"));
    }

    [FactBd]
    public async Task Las_respuestas_quedan_en_el_mismo_hilo()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, correo) = await PrepararAsync(ambito);
        var recepcion = ambito.ServiceProvider.GetRequiredService<ServicioRecepcion>();
        await using var t = await bd.Database.BeginTransactionAsync();
        api.Smtp.Enviados.Clear();

        // Interno: Laura escribe a Carlos y Carlos le responde
        var pregunta = await correo.EnviarAsync(2, null, new PeticionCorreo(["carlos@amason.com"], "Inventario", "¿Cuántas cajas quedan?"));
        await Recibir(ambito);
        var respuesta = await correo.EnviarAsync(3, null, new PeticionCorreo(["laura@amason.com"], "Re: Inventario", "Quedan 40.", pregunta));
        await Recibir(ambito);
        var hilo = await correo.HiloAsync(2, pregunta);
        Assert.Equal([pregunta, respuesta], hilo.Select(m => m.Id));
        Assert.Equal(pregunta, (await correo.LeerAsync(2, respuesta)).RespuestaA);
        Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => correo.HiloAsync(4, pregunta))).Estado);
        Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
            correo.EnviarAsync(4, null, new PeticionCorreo(["laura@amason.com"], "Re: Inventario", "Me cuelo", pregunta)))).Estado);

        // Externo: Laura escribe fuera, la respuesta que llega por IMAP se cuelga de su correo,
        // y al contestar sale con In-Reply-To para que Gmail la junte en la misma conversación
        var cuenta = await bd.CuentaCorreo.FirstAsync(c => c.Activa == true);
        var fuera = await correo.EnviarAsync(2, null, new PeticionCorreo(["lucia.fernandez@gmail.com"], "Su pedido", "Sale mañana."));
        var idSmtp = (await bd.Mensaje.FindAsync(fuera))!.MessageId!;
        await recepcion.ImportarAsync(cuenta, new CorreoEntrante(1, $"<{Guid.NewGuid():N}@gmail.com>", "lucia.fernandez@gmail.com", "Lucía",
            "Re: Su pedido", "Gracias.", DateTime.Now, [], ["amason.empresa+laura@gmail.com"], idSmtp));
        var llegada = await bd.Mensaje.AsNoTracking().FirstAsync(m => m.Asunto == "Re: Su pedido" && m.Sentido == "entrante");
        Assert.Equal(fuera, llegada.IdRespuestaA);

        await correo.EnviarAsync(2, null, new PeticionCorreo(["lucia.fernandez@gmail.com"], "Re: Su pedido", "A usted.", llegada.IdMensaje));
        Assert.Equal(llegada.MessageId, api.Smtp.Enviados[^1].EnRespuestaA);
        Assert.Equal(3, (await correo.HiloAsync(2, fuera)).Count);

        // Si la respuesta pasa a ser interna ya no es la misma conversación: va como correo nuevo
        var aparte = await correo.EnviarAsync(2, null, new PeticionCorreo(["carlos@amason.com"], "Fwd: Su pedido", "Para que lo sepas.", llegada.IdMensaje));
        Assert.Null((await bd.Mensaje.FindAsync(aparte))!.IdRespuestaA);
    }

    [FactBd]
    public async Task Un_remitente_amason_por_imap_es_falso_y_no_puede_ser_contacto()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, _) = await PrepararAsync(ambito);
        var recepcion = ambito.ServiceProvider.GetRequiredService<ServicioRecepcion>();
        var lista = ambito.ServiceProvider.GetRequiredService<ServicioListaConfianza>();
        await using var t = await bd.Database.BeginTransactionAsync();
        var cuenta = await bd.CuentaCorreo.FirstAsync(c => c.Activa == true);

        await recepcion.ImportarAsync(cuenta, new CorreoEntrante(1, "<falso@fuera>", "Laura@amason.com", "Laura", "Cambia tu contraseña",
            "Pincha aquí", DateTime.Now, [], ["amason.empresa+carlos@gmail.com"]));

        Assert.False(await bd.Mensaje.AnyAsync(m => m.Asunto == "Cambia tu contraseña"));
        Assert.False(await bd.MensajeRetenido.AnyAsync(r => r.Asunto == "Cambia tu contraseña"));
        Assert.False(await bd.ContactoExterno.AnyAsync(c => c.Email == "laura@amason.com"));
        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.AnadirAsync(new PeticionContacto("nadie@amason.com", null), 2))).Estado);
        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.AnadirAsync(new PeticionContacto("amason.empresa+carlos@gmail.com", null), 2))).Estado);
    }

    [FactBd]
    public async Task Al_anadir_un_contacto_con_rol_se_le_da_de_alta_como_cliente_o_como_empleado()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, _) = await PrepararAsync(ambito);
        var lista = ambito.ServiceProvider.GetRequiredService<ServicioListaConfianza>();
        await using var t = await bd.Database.BeginTransactionAsync();
        var n = Random.Shared.Next(10_000_000, 99_999_999);
        var dni = $"{n}{"TRWAGMYFPDXBNJZSQVHLCKE"[n % 23]}";
        var sufijo = Guid.NewGuid().ToString("N")[..6];

        var cliente = new PeticionRegistroCliente("particular", "Rosa", "Prieto", dni, "", "Provisional1", null, "Calle Sol 3", "Málaga", "29001", null);
        var idCliente = (await lista.AnadirAsync(new PeticionContacto($"rosa.{sufijo}@example.com", null, "cliente", cliente), 2)).Id;
        var contacto = await bd.ContactoExterno.AsNoTracking().SingleAsync(c => c.IdContactoExterno == idCliente);
        Assert.Equal("aprobado", contacto.Estado);
        Assert.NotNull(contacto.IdCliente);
        var usuario = await bd.Usuario.AsNoTracking().SingleAsync(u => u.Email == $"rosa.{sufijo}@example.com");
        Assert.True(usuario.DebeCambiarPassword);
        Assert.Null(usuario.FechaAceptacionPrivacidad);

        var empleado = new AmaSon.Aplicacion.Oficina.PeticionEmpleado("Iván", "Soto", null, null, $"ivan.{sufijo}", null, "Provisional1", 8, "Comercial");
        var idEmpleado = (await lista.AnadirAsync(new PeticionContacto($"ivan.{sufijo}@example.com", null, "empleado", null, empleado), 2)).Id;
        var deEmpleado = await bd.ContactoExterno.AsNoTracking().SingleAsync(c => c.IdContactoExterno == idEmpleado);
        Assert.Equal("Iván Soto", deEmpleado.Nombre);
        Assert.True(await bd.Empleado.AnyAsync(e => e.IdUsuario == deEmpleado.IdUsuario && e.IdUsuarioNavigation.Email == $"ivan.{sufijo}@amason.com"));

        // Si el alta falla, tampoco se añade el correo
        var mala = await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.AnadirAsync(
            new PeticionContacto($"otro.{sufijo}@example.com", null, "cliente", cliente with { NifCif = "123" }), 2));
        Assert.Equal(400, mala.Estado);
        Assert.False(await bd.ContactoExterno.AnyAsync(c => c.Email == $"otro.{sufijo}@example.com"));

        // Sin rol no se añade (salvo que el correo ya sea de una cuenta: entonces se enlaza con ella)
        var sinRol = await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.AnadirAsync(new PeticionContacto($"sinrol.{sufijo}@example.com", null), 2));
        Assert.Equal(400, sinRol.Estado);
        Assert.False(await bd.ContactoExterno.AnyAsync(c => c.Email == $"sinrol.{sufijo}@example.com"));
    }

    [FactBd]
    public async Task Para_aprobar_a_alguien_sin_cuenta_hay_que_darle_un_rol_a_la_vez()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, _) = await PrepararAsync(ambito);
        var recepcion = ambito.ServiceProvider.GetRequiredService<ServicioRecepcion>();
        var lista = ambito.ServiceProvider.GetRequiredService<ServicioListaConfianza>();
        var registro = ambito.ServiceProvider.GetRequiredService<ServicioRegistro>();
        await using var t = await bd.Database.BeginTransactionAsync();
        var cuenta = await bd.CuentaCorreo.FirstAsync(c => c.Activa == true);
        var sufijo = Guid.NewGuid().ToString("N")[..6];
        async Task<AmaSon.Dominio.Entidades.ContactoExterno> PendienteAsync(string email)
        {
            await recepcion.ImportarAsync(cuenta, new CorreoEntrante(1, $"<{Guid.NewGuid():N}@fuera>", email, null, "Hola", "Texto",
                DateTime.Now, [], ["amason.empresa+carlos@gmail.com"]));
            return await bd.ContactoExterno.AsNoTracking().SingleAsync(c => c.Email == email);
        }
        async Task<string> EstadoAsync(int id) => (await bd.ContactoExterno.AsNoTracking().SingleAsync(c => c.IdContactoExterno == id)).Estado;

        // Alguien sin cuenta: sin rol no se aprueba, y si el alta falla tampoco
        var nuevo = await PendienteAsync($"nuevo.{sufijo}@example.com");
        Assert.Null((await lista.ListarAsync("pendiente")).Single(c => c.Id == nuevo.IdContactoExterno).Rol);
        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.CambiarEstadoAsync(nuevo.IdContactoExterno, "aprobado", 2))).Estado);
        var malo = new PeticionRegistroCliente("particular", "Nuria", "Gil", "123", "", "Provisional1", null, "Calle Luna 1", "Cádiz", "11001", null);
        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
            lista.CambiarEstadoAsync(nuevo.IdContactoExterno, "aprobado", 2, default, new AltaContacto("cliente", malo)))).Estado);
        Assert.Equal("pendiente", await EstadoAsync(nuevo.IdContactoExterno));
        Assert.False(await bd.Usuario.AnyAsync(u => u.Email == $"nuevo.{sufijo}@example.com"));

        // Con el rol, se le da de alta y se aprueba a la vez
        var n = Random.Shared.Next(10_000_000, 99_999_999);
        var bueno = malo with { NifCif = $"{n}{"TRWAGMYFPDXBNJZSQVHLCKE"[n % 23]}" };
        await lista.CambiarEstadoAsync(nuevo.IdContactoExterno, "aprobado", 2, default, new AltaContacto("cliente", bueno));
        var aprobado = await bd.ContactoExterno.AsNoTracking().SingleAsync(c => c.IdContactoExterno == nuevo.IdContactoExterno);
        Assert.Equal("aprobado", aprobado.Estado);
        Assert.NotNull(aprobado.IdCliente);
        Assert.Equal("Cliente", (await lista.ListarAsync("aprobado")).Single(c => c.Id == nuevo.IdContactoExterno).Rol);

        // Alguien que ya tiene cuenta con ese correo se aprueba con el rol que tiene, sin darle otro
        var cliente = new PeticionRegistroCliente("empresa", "Sur Envíos SL", null, "B12345674", $"sur.{sufijo}@example.com", "Provisional1",
            null, "Calle Mar 2", "Huelva", "21001", null);
        await registro.RegistrarClienteAsync(cliente, default, desdeOficina: true);
        var conCuenta = await PendienteAsync($"sur.{sufijo}@example.com");
        var empleado = new AmaSon.Aplicacion.Oficina.PeticionEmpleado("Sur", "Envíos", null, null, $"sur.{sufijo}", null, "Provisional1", 8, null);
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
            lista.CambiarEstadoAsync(conCuenta.IdContactoExterno, "aprobado", 2, default, new AltaContacto("empleado", null, empleado)))).Estado);
        await lista.CambiarEstadoAsync(conCuenta.IdContactoExterno, "aprobado", 2);
        Assert.Equal("aprobado", await EstadoAsync(conCuenta.IdContactoExterno));
    }

    [FactBd]
    public async Task Dar_de_alta_desde_arriba_a_quien_ya_esta_en_la_lista_lo_aprueba_y_su_solicitud_deja_de_estar_pendiente()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, _) = await PrepararAsync(ambito);
        var lista = ambito.ServiceProvider.GetRequiredService<ServicioListaConfianza>();
        await using var t = await bd.Database.BeginTransactionAsync();
        var sufijo = Guid.NewGuid().ToString("N")[..6];
        var n = Random.Shared.Next(10_000_000, 99_999_999);
        var cliente = new PeticionRegistroCliente("particular", "Marta", "Ruiz", $"{n}{"TRWAGMYFPDXBNJZSQVHLCKE"[n % 23]}", "", "Provisional1", null, "Calle Sol 5", "Sevilla", "41001", null);

        // Un trabajador pidió el contacto: darle de alta con rol lo aprueba, sin el error de que ya está en la lista
        var email = $"marta.{sufijo}@example.com";
        var pedido = await lista.SolicitarAsync(3, new PeticionSolicitudContacto(email, "Marta Ruiz", "Proveedora"));
        var alta = await lista.AnadirAsync(new PeticionContacto(email, null, "cliente", cliente), 2);
        Assert.Equal((pedido, false), (alta.Id, alta.ConSuRol));
        Assert.DoesNotContain(await lista.ListarAsync("pendiente"), c => c.Id == pedido);
        var aprobado = (await lista.ListarAsync("aprobado")).Single(c => c.Id == pedido);
        Assert.Equal("Cliente", aprobado.Rol);
        Assert.Equal("aprobado", (await lista.MisSolicitudesAsync(3)).Single(c => c.Id == pedido).Estado);

        // Ya aprobado y con su rol: se avisa, sin cambiar nada
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.AnadirAsync(new PeticionContacto(email, null, "cliente", cliente), 2))).Estado);

        // Quitado de la lista (revocado): volver a darlo de alta lo aprueba otra vez con el rol que ya tenía
        await lista.CambiarEstadoAsync(pedido, "revocado", 2);
        var otraVez = await lista.AnadirAsync(new PeticionContacto(email, null, "cliente", cliente), 2);
        Assert.Equal((pedido, true), (otraVez.Id, otraVez.ConSuRol));
        Assert.Equal("aprobado", (await bd.ContactoExterno.AsNoTracking().SingleAsync(c => c.IdContactoExterno == pedido)).Estado);
        Assert.Equal(1, await bd.Usuario.CountAsync(u => u.Email == email));
    }

    [FactBd]
    public async Task A_un_aprobado_sin_cuenta_se_le_da_un_rol_y_al_revocarlo_conserva_su_cuenta()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, _) = await PrepararAsync(ambito);
        var lista = ambito.ServiceProvider.GetRequiredService<ServicioListaConfianza>();
        await using var t = await bd.Database.BeginTransactionAsync();
        var sufijo = Guid.NewGuid().ToString("N")[..6];

        // Como los que se aprobaron cuando se podía añadir solo el correo: aprobado y sin cuenta
        var viejo = new AmaSon.Dominio.Entidades.ContactoExterno
        {
            Email = $"alfonso.{sufijo}@example.com", Origen = "manual", Estado = "aprobado", RevisadoPor = 2, FechaAlta = DateTime.Now,
        };
        bd.ContactoExterno.Add(viejo);
        await bd.SaveChangesAsync();
        // Darle de alta desde arriba sin sus datos no hace nada: hacen falta los datos del rol
        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
            lista.AnadirAsync(new PeticionContacto(viejo.Email, null, "cliente"), 2))).Estado);

        var empleado = new AmaSon.Aplicacion.Oficina.PeticionEmpleado("Alfonso", "Mata", null, null, $"alfonso.{sufijo}", null, "Provisional1", 8, null);
        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.DarRolAsync(viejo.IdContactoExterno, new AltaContacto(null), 2))).Estado);
        await lista.DarRolAsync(viejo.IdContactoExterno, new AltaContacto("empleado", null, empleado), 2);
        var conRol = await bd.ContactoExterno.AsNoTracking().SingleAsync(c => c.IdContactoExterno == viejo.IdContactoExterno);
        Assert.Equal("aprobado", conRol.Estado);
        Assert.Equal("Ventas", (await lista.ListarAsync("aprobado")).Single(c => c.Id == viejo.IdContactoExterno).Rol);
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
            lista.DarRolAsync(viejo.IdContactoExterno, new AltaContacto("empleado", null, empleado), 2))).Estado);

        // Revocar solo quita el correo: la cuenta sigue activa, y al volver a aprobarlo recupera su rol sin pedir nada
        await lista.CambiarEstadoAsync(viejo.IdContactoExterno, "revocado", 2);
        Assert.True(await bd.Usuario.AnyAsync(u => u.IdUsuario == conRol.IdUsuario && u.Activo == true));
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.DarRolAsync(viejo.IdContactoExterno, new AltaContacto("cliente"), 2))).Estado);
        await lista.CambiarEstadoAsync(viejo.IdContactoExterno, "aprobado", 2);
        var deNuevo = await bd.ContactoExterno.AsNoTracking().SingleAsync(c => c.IdContactoExterno == viejo.IdContactoExterno);
        Assert.Equal(("aprobado", conRol.IdUsuario), (deNuevo.Estado, deNuevo.IdUsuario));
    }

    [FactBd]
    public async Task Dar_de_alta_desde_arriba_a_un_revocado_sin_cuenta_le_da_el_rol_elegido()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, _) = await PrepararAsync(ambito);
        var lista = ambito.ServiceProvider.GetRequiredService<ServicioListaConfianza>();
        await using var t = await bd.Database.BeginTransactionAsync();
        var sufijo = Guid.NewGuid().ToString("N")[..6];

        // Como Alfonso: llegó un correo suyo, se aprobó y luego se revocó; nunca tuvo cuenta
        var revocado = new AmaSon.Dominio.Entidades.ContactoExterno
        {
            Email = $"alfonso.bajo.{sufijo}@example.com", Nombre = "Alfonso", Origen = "correo_recibido", Estado = "revocado", RevisadoPor = 2, FechaAlta = DateTime.Now,
        };
        bd.ContactoExterno.Add(revocado);
        await bd.SaveChangesAsync();

        // Sin rol no se puede, y nada cambia
        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.AnadirAsync(new PeticionContacto(revocado.Email, null), 2))).Estado);
        Assert.Equal("revocado", (await bd.ContactoExterno.AsNoTracking().SingleAsync(c => c.IdContactoExterno == revocado.IdContactoExterno)).Estado);

        // Con el rol de Logística: se le da de alta y se aprueba el mismo contacto (no se crea otro)
        var logistica = new AmaSon.Aplicacion.Oficina.PeticionEmpleado("Alfonso", "Mata", null, null, $"alfonso.mata.{sufijo}", null, "Provisional1", 4, null);
        var alta = await lista.AnadirAsync(new PeticionContacto(revocado.Email, null, "empleado", null, logistica), 2);
        Assert.Equal((revocado.IdContactoExterno, false), (alta.Id, alta.ConSuRol));
        Assert.Equal("aprobado", (await bd.ContactoExterno.AsNoTracking().SingleAsync(c => c.IdContactoExterno == alta.Id)).Estado);
        Assert.Equal("Logistica", (await lista.ListarAsync("aprobado")).Single(c => c.Id == alta.Id).Rol);
        Assert.Equal(1, await bd.ContactoExterno.CountAsync(c => c.Email == revocado.Email));
    }

    [FactBd]
    public async Task Nadie_lee_mueve_ni_marca_correos_ajenos()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, correo) = await PrepararAsync(ambito);
        await using var t = await bd.Database.BeginTransactionAsync();
        var id = await correo.EnviarAsync(2, null, new PeticionCorreo(["carlos@amason.com"], "Solo para Carlos", "Privado"));
        await Recibir(ambito);

        // Marta no participa: para ella ese correo no existe
        foreach (var hacer in new Func<Task>[]
                 {
                     () => correo.LeerAsync(4, id), () => correo.HiloAsync(4, id), () => correo.MoverAsync(4, id, "papelera"),
                     () => correo.MarcarNoLeidoAsync(4, id),
                 })
            Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(hacer)).Estado);
        // Quien lo escribió no lo puede marcar como no leído: eso es de quien lo recibe
        Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => correo.MarcarNoLeidoAsync(2, id))).Estado);
        Assert.False(await bd.MensajeDestinatario.AnyAsync(d => d.IdMensaje == id && d.Carpeta != "entrada"));
    }

    [FactBd]
    public async Task Lo_enviado_se_archiva_o_se_borra_y_lo_recibido_vuelve_a_no_leido()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, correo) = await PrepararAsync(ambito);
        await using var t = await bd.Database.BeginTransactionAsync();
        var id = await correo.EnviarAsync(2, null, new PeticionCorreo(["carlos@amason.com"], "Para archivar", "Hola"));
        await Recibir(ambito);

        await correo.MoverAsync(2, id, "papelera");
        Assert.DoesNotContain(await correo.ListarAsync(2, "enviados"), m => m.Id == id);
        Assert.Contains(await correo.ListarAsync(2, "papelera"), m => m.Id == id);
        Assert.Equal("papelera", (await correo.LeerAsync(2, id)).Carpeta);
        Assert.Contains(await correo.ListarAsync(3, "entrada"), m => m.Id == id);   // a Carlos no le cambia nada
        await correo.MoverAsync(2, id, "entrada");                                    // vuelve a Enviados
        Assert.Contains(await correo.ListarAsync(2, "enviados"), m => m.Id == id);

        await correo.LeerAsync(3, id);
        Assert.True((await correo.ListarAsync(3, "entrada")).Single(m => m.Id == id).Leido);
        await correo.MarcarNoLeidoAsync(3, id);
        Assert.False((await correo.ListarAsync(3, "entrada")).Single(m => m.Id == id).Leido);
    }

    [FactBd]
    public async Task Un_trabajador_pide_un_contacto_y_administracion_descarta_un_retenido()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, _) = await PrepararAsync(ambito);
        var lista = ambito.ServiceProvider.GetRequiredService<ServicioListaConfianza>();
        await using var t = await bd.Database.BeginTransactionAsync();

        var id = await lista.SolicitarAsync(3, new PeticionSolicitudContacto("nuevo.proveedor@ejemplo.com", "Proveedor", "Presupuesto de cajas"));
        var pedido = await bd.ContactoExterno.AsNoTracking().FirstAsync(c => c.IdContactoExterno == id);
        Assert.Equal(("pendiente", "solicitud_empleado", 3), (pedido.Estado, pedido.Origen, pedido.SolicitadoPor));
        Assert.Contains(await lista.MisSolicitudesAsync(3), s => s.Id == id && s.Motivo == "Presupuesto de cajas");
        Assert.DoesNotContain(await lista.MisSolicitudesAsync(4), s => s.Id == id);   // cada uno ve solo las suyas
        Assert.Contains(await lista.ListarAsync("pendiente"), c => c.Id == id && c.Motivo == "Presupuesto de cajas" && c.SolicitadoPor != null);

        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.SolicitarAsync(3, new PeticionSolicitudContacto("otro@ejemplo.com", null, " ")))).Estado);
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.SolicitarAsync(3, new PeticionSolicitudContacto("lucia.fernandez@gmail.com", null, "Cliente")))).Estado);
        Assert.Equal(400, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.SolicitarAsync(3, new PeticionSolicitudContacto("rosa@amason.com", null, "Compañera")))).Estado);
        // Elena no puede escribir fuera: tampoco pedir contactos
        Assert.Equal(403, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.SolicitarAsync(6, new PeticionSolicitudContacto("otro@ejemplo.com", null, "Proveedor")))).Estado);

        var retenido = await bd.MensajeRetenido.AsNoTracking().FirstAsync(r => r.Asunto == "Oferta de cajas al por mayor");
        await lista.DescartarAsync(retenido.IdMensajeRetenido);
        Assert.Equal("descartado", (await bd.MensajeRetenido.AsNoTracking().FirstAsync(r => r.IdMensajeRetenido == retenido.IdMensajeRetenido)).Estado);
        Assert.Equal("pendiente", (await bd.ContactoExterno.AsNoTracking().FirstAsync(c => c.IdContactoExterno == retenido.IdContactoExterno)).Estado);
        Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.DescartarAsync(retenido.IdMensajeRetenido))).Estado);
    }

    [FactBd]
    public async Task Las_contrasenas_bcrypt_entran_sin_cambiarse_y_un_punto_sin_aprobar_no_entra()
    {
        using var ambito = api.Services.CreateScope();
        var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
        var auth = ambito.ServiceProvider.GetRequiredService<AmaSon.Aplicacion.Autenticacion.ServicioAutenticacion>();
        await using var t = await bd.Database.BeginTransactionAsync();
        await bd.Usuario.Where(u => u.Email == "lucia.fernandez@gmail.com")
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.PasswordHash, BCrypt.Net.BCrypt.HashPassword("Amason2026!", 10)));

        var sesion = await auth.IniciarSesionAsync(new AmaSon.Aplicacion.Autenticacion.PeticionLogin("lucia.fernandez@gmail.com", "Amason2026!"));
        Assert.NotEmpty(sesion.TokenAcceso);
        Assert.StartsWith("$2", await bd.Usuario.AsNoTracking().Where(u => u.Email == "lucia.fernandez@gmail.com").Select(u => u.PasswordHash).FirstAsync());

        var punto = await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
            auth.IniciarSesionAsync(new AmaSon.Aplicacion.Autenticacion.PeticionLogin("bazar.luna@gmail.com", "Amason2026!")));
        Assert.Equal(403, punto.Estado);
    }

    private static Task<(AmasonContext, ServicioCorreo)> PrepararAsync(IServiceScope ambito) => Task.FromResult((
        ambito.ServiceProvider.GetRequiredService<AmasonContext>(), ambito.ServiceProvider.GetRequiredService<ServicioCorreo>()));
}
