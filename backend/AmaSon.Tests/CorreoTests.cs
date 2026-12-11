using System.Net;
using System.Net.Http.Json;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Correo;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Seguridad;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AmaSon.Tests;

/// <summary>Sustituye a Gmail en las pruebas: guarda lo que se enviaría, o falla si se le pide.</summary>
public sealed class EnviadorFalso() : EnviadorSmtp(Options.Create(new OpcionesCorreo()))
{
    public List<CorreoSaliente> Enviados { get; } = [];
    public bool Fallar { get; set; }

    public override Task<string> EnviarAsync(string cuenta, string passwordApp, string nombreRemitente, CorreoSaliente correo, CancellationToken ct = default)
    {
        if (Fallar) throw new IOException("Gmail no responde");
        Enviados.Add(correo);
        return Task.FromResult(correo.MessageId ?? "<prueba@amason.local>");
    }
}

public class ParecidosTests
{
    private static readonly string[] Empleados = ["carlos.amason@gmail.com", "laura.amason@gmail.com"];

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

    [Fact]
    public void Del_html_solo_queda_el_texto()
    {
        var texto = LectorImap.SinEtiquetas("<html><head><style>p{}</style></head><body><p>Hola</p><script>alert(1)</script><p>Adiós &amp; gracias</p></body></html>");

        Assert.Equal("Hola\nAdiós & gracias", texto);
    }
}

public class CorreoTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    [FactBd]
    public async Task Cada_destinatario_lleva_su_etiqueta()
    {
        var carlos = await api.ClienteDeAsync("carlos");
        var elena = await api.ClienteDeAsync("elena");
        string[] direcciones = ["laura.amason+administracion@gmail.com", "lucia.fernandez@gmail.com", "ofertas@promo-envios.com", "carlos.amas0n@gmail.com", "elena.amason@gmail.com", "no es un correo"];

        var r = await (await carlos.PostAsJsonAsync("/api/correo/destinatarios/comprobar", new { direcciones })).Content.ReadFromJsonAsync<List<DestinatarioComprobado>>();
        var sinPermiso = await (await elena.PostAsJsonAsync("/api/correo/destinatarios/comprobar", new { direcciones = new[] { "lucia.fernandez@gmail.com" } }))
            .Content.ReadFromJsonAsync<List<DestinatarioComprobado>>();

        Assert.Equal(["pertenece", "en_lista", "no_pertenece", "no_pertenece", "no_pertenece", "no_pertenece"], r!.Select(d => d.Tipo));
        Assert.Equal("laura.amason@gmail.com", r[0].Email);
        Assert.True(r[1].PuedeEnviar);
        Assert.Contains("pendiente", r[2].Motivo);
        Assert.Equal("carlos.amason@gmail.com", r[3].ParecidoA);
        Assert.Contains("ya no tiene activo", r[4].Motivo);   // Elena tiene la cuenta de correo desactivada
        Assert.False(sinPermiso!.Single().PuedeEnviar);
    }

    [FactBd]
    public async Task Cada_uno_ve_solo_su_correo_y_lo_de_fuera_viene_marcado()
    {
        var carlos = await api.ClienteDeAsync("carlos");
        var elena = await api.ClienteDeAsync("elena");
        var marta = await api.ClienteDeAsync("marta");

        var entrada = await carlos.GetFromJsonAsync<List<ResumenMensaje>>("/api/correo/carpetas/entrada");
        var pendientes = await carlos.GetFromJsonAsync<List<ResumenMensaje>>("/api/correo/carpetas/pendientes");
        var ajeno = await marta.GetAsync("/api/correo/mensajes/1");
        var sinCuenta = await elena.GetAsync("/api/correo/carpetas/entrada");

        Assert.Contains(entrada!, m => m.Asunto == "Pedidos pendientes de revisar" && !m.Externo);
        Assert.Contains(entrada!, m => m.Asunto == "Consulta sobre un envío" && m.Externo && m.De.Email == "pedidos@modasur.es");
        Assert.Contains(pendientes!, m => m.Asunto == "Oferta de cajas al por mayor");
        Assert.Equal(HttpStatusCode.NotFound, ajeno.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, sinCuenta.StatusCode);
    }

    [FactBd]
    public async Task Lo_interno_se_entrega_aqui_y_lo_de_fuera_sale_por_gmail()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, correo) = await PrepararAsync(ambito);
        await using var t = await bd.Database.BeginTransactionAsync();
        await ConClaveAsync(bd, ambito, 2);
        api.Smtp.Enviados.Clear();

        var id = await correo.EnviarAsync(2, null, new PeticionCorreo(["carlos.amason@gmail.com", "lucia.fernandez@gmail.com"], "Prueba de envío", "Hola"));

        var enviado = Assert.Single(api.Smtp.Enviados);
        Assert.Equal(["lucia.fernandez@gmail.com"], enviado.Envio);   // a Carlos no se le manda por Gmail
        Assert.Contains(enviado.Para, p => p.StartsWith("carlos.amason"));
        Assert.Contains(await correo.ListarAsync(3, "entrada"), m => m.Id == id);
        Assert.Contains(await correo.ListarAsync(2, "enviados"), m => m.Id == id);
    }

    [FactBd]
    public async Task Si_gmail_falla_no_sale_a_nadie_y_queda_en_borradores()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, correo) = await PrepararAsync(ambito);
        await using var t = await bd.Database.BeginTransactionAsync();
        await ConClaveAsync(bd, ambito, 2);
        api.Smtp.Fallar = true;

        try
        {
            var error = await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
                correo.EnviarAsync(2, null, new PeticionCorreo(["carlos.amason@gmail.com", "lucia.fernandez@gmail.com"], "No sale", "Hola")));

            Assert.Equal(502, error.Estado);
            Assert.DoesNotContain(await correo.ListarAsync(3, "entrada"), m => m.Asunto == "No sale");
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
        var soloLeer = await Assert.ThrowsAsync<ExcepcionNegocio>(() => correo.EnviarAsync(5, null, new PeticionCorreo(["carlos.amason@gmail.com"], "Hola", "")));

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

        var borrador = await correo.GuardarBorradorAsync(2, null, new PeticionCorreo(["carlos.amason@gmail.com", "nadie@ejemplo.com"], "Con adjunto", "Va el fichero"));
        var adjunto = await correo.AdjuntarAsync(2, borrador.Id, "notas.txt", 4, new MemoryStream("hola"u8.ToArray()));
        await correo.EnviarAsync(2, borrador.Id, new PeticionCorreo(["carlos.amason@gmail.com"], "Con adjunto", "Va el fichero"));

        Assert.Equal("nadie@ejemplo.com", Assert.Single(borrador.Descartados).Email);
        var (nombre, ruta) = await correo.AdjuntoAsync(3, adjunto.Id);
        Assert.Equal("notas.txt", nombre);
        Assert.Equal("hola", await File.ReadAllTextAsync(ruta));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => correo.AdjuntoAsync(4, adjunto.Id));
    }

    [FactBd]
    public async Task Lo_que_llega_de_fuera_se_reparte_segun_la_lista_de_confianza()
    {
        using var ambito = api.Services.CreateScope();
        var (bd, correo) = await PrepararAsync(ambito);
        var recepcion = ambito.ServiceProvider.GetRequiredService<ServicioRecepcion>();
        var lista = ambito.ServiceProvider.GetRequiredService<ServicioListaConfianza>();
        await using var t = await bd.Database.BeginTransactionAsync();
        var cuenta = await bd.CuentaCorreo.FirstAsync(c => c.IdUsuario == 3);
        CorreoEntrante De(string email, string asunto) => new(1, $"<{Guid.NewGuid():N}@fuera>", email, null, asunto, "Texto", DateTime.Now, []);

        await recepcion.ImportarAsync(cuenta, De("pedidos@modasur.es", "De un contacto aprobado"));
        await recepcion.ImportarAsync(cuenta, De("alguien.nuevo@ejemplo.com", "De alguien nuevo"));
        await recepcion.ImportarAsync(cuenta, De("carlos.amas0n@gmail.com", "Del rechazado"));

        Assert.Contains(await correo.ListarAsync(3, "entrada"), m => m.Asunto == "De un contacto aprobado");
        Assert.Contains(await correo.ListarAsync(3, "pendientes"), m => m.Asunto == "De alguien nuevo");
        Assert.Equal("descartado", (await bd.MensajeRetenido.FirstAsync(r => r.Asunto == "Del rechazado")).Estado);

        var nuevo = await bd.ContactoExterno.FirstAsync(c => c.Email == "alguien.nuevo@ejemplo.com");
        Assert.Equal("pendiente", nuevo.Estado);
        await lista.CambiarEstadoAsync(nuevo.IdContactoExterno, "aprobado", 2);
        Assert.Contains(await correo.ListarAsync(3, "entrada"), m => m.Asunto == "De alguien nuevo" && m.Externo);
        var revocar = await Assert.ThrowsAsync<ExcepcionNegocio>(() => lista.CambiarEstadoAsync(nuevo.IdContactoExterno, "rechazado", 2));
        Assert.Equal(409, revocar.Estado);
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

    private static Task<(AmasonContext, ServicioCorreo)> PrepararAsync(IServiceScope ambito) => Task.FromResult((
        ambito.ServiceProvider.GetRequiredService<AmasonContext>(), ambito.ServiceProvider.GetRequiredService<ServicioCorreo>()));

    /// <summary>Los datos de prueba no traen contraseñas de Gmail válidas: se pone una, dentro de la transacción.</summary>
    private static Task ConClaveAsync(AmasonContext bd, IServiceScope ambito, int idUsuario)
    {
        var cifrada = ambito.ServiceProvider.GetRequiredService<CifradoCorreo>().Cifrar("clave-de-prueba");
        return bd.CuentaCorreo.Where(c => c.IdUsuario == idUsuario).ExecuteUpdateAsync(c => c.SetProperty(x => x.PasswordAppCifrada, cifrada));
    }
}
