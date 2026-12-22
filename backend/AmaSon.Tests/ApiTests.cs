using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Infraestructura.Datos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Pagos;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

/// <summary>Pruebas contra la base de datos de Docker con los datos de prueba. Necesitan AMASON_TEST_BD.</summary>
public sealed class FactBdAttribute : FactAttribute
{
    public FactBdAttribute()
    {
        if (string.IsNullOrEmpty(ApiAmason.Conexion))
            Skip = "Define AMASON_TEST_BD con la cadena de conexión de la base de datos de pruebas (ver README).";
    }
}

public sealed class ApiAmason : WebApplicationFactory<Program>
{
    public static string? Conexion => Environment.GetEnvironmentVariable("AMASON_TEST_BD");
    public const string PasswordPrueba = "Amason2026!";
    public EnviadorFalso Smtp { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Amason"] = Conexion,
            ["Jwt:Clave"] = "clave-solo-para-las-pruebas-automaticas-0123456789",
            // Las pruebas mueven el simulador a mano, paso a paso
            ["Simulador:EnSegundoPlano"] = "false",
            // Nada de Gmail en las pruebas: ni se revisa por IMAP ni se envía por SMTP (ver EnviadorFalso)
            ["Correo:RevisarImap"] = "false",
            ["Correo:PasswordApp"] = "clave-de-prueba",   // Gmail no se toca: el enviador es falso
            ["Limites:SesionPorMinuto"] = "1000",
            ["Limites:ConsultaPorMinuto"] = "1000",
            ["Limites:CodigoPorMinuto"] = "1000",
            ["Redsys:CodigoComercio"] = "999008881",
            ["Redsys:Clave"] = TiendaTests.ClavePrueba,
            ["Adjuntos:Carpeta"] = Path.Combine(Path.GetTempPath(), "amason-pruebas")
        }));
        builder.ConfigureTestServices(s =>
        {
            s.RemoveAll<EnviadorSmtp>();
            s.AddSingleton<EnviadorSmtp>(Smtp);
            s.RemoveAll<ClienteRedsys>();
            s.AddSingleton<ClienteRedsys>(sp => new RedsysFalso(sp.GetRequiredService<IOptions<OpcionesRedsys>>()));
            // Nada de Nominatim en las pruebas: las direcciones caen alrededor del almacén según su código postal
            s.RemoveAll<AmaSon.Infraestructura.Geo.GeocodificadorNominatim>();
            s.AddSingleton<AmaSon.Infraestructura.Geo.GeocodificadorNominatim>(new GeocodificadorFalso());
        });
    }

    public async Task<HttpClient> ClienteDeAsync(string usuario)
    {
        var cliente = CreateClient();
        var respuesta = await cliente.PostAsJsonAsync("/api/auth/login", new PeticionLogin(usuario, PasswordPrueba));
        respuesta.EnsureSuccessStatusCode();
        var sesion = await respuesta.Content.ReadFromJsonAsync<RespuestaSesion>();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sesion!.TokenAcceso);
        return cliente;
    }

    public AmasonContext Bd() => Services.CreateScope().ServiceProvider.GetRequiredService<AmasonContext>();
}

public class ApiTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    [FactBd]
    public async Task Se_entra_con_email_o_con_nombre_de_usuario()
    {
        var cliente = api.CreateClient();

        var porEmail = await cliente.PostAsJsonAsync("/api/auth/login", new PeticionLogin("carlos@amason.com", ApiAmason.PasswordPrueba));
        var repartidor = await cliente.PostAsJsonAsync("/api/auth/login", new PeticionLogin("pedro.reparto", ApiAmason.PasswordPrueba));

        Assert.True(porEmail.IsSuccessStatusCode, await porEmail.Content.ReadAsStringAsync());
        Assert.True(repartidor.IsSuccessStatusCode, await repartidor.Content.ReadAsStringAsync());
        var sesion = await repartidor.Content.ReadFromJsonAsync<RespuestaSesion>();
        Assert.Equal("repartidor", sesion!.Perfil.Rol);
        Assert.Contains(sesion.Perfil.Permisos, p => p.Codigo == "reparto");
    }

    [FactBd]
    public async Task Un_login_incorrecto_da_401_y_queda_en_la_caja_negra()
    {
        var antes = await api.Bd().RegistroActividad.MaxAsync(r => r.IdRegistro);

        var respuesta = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new PeticionLogin("carlos", "incorrecta"));

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        var problema = await respuesta.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("Usuario o contraseña incorrectos.", problema!.Title);
        var registro = await api.Bd().RegistroActividad.Where(r => r.IdRegistro > antes).SingleAsync();
        Assert.Equal(("iniciar_sesion", "error"), (registro.Accion, registro.Resultado));
        Assert.DoesNotContain("incorrecta", registro.Detalle);   // nunca se guarda la contraseña
    }

    [FactBd]
    public async Task Un_empleado_sin_permisos_no_ve_la_caja_negra_y_el_administrador_si()
    {
        var sergio = await api.ClienteDeAsync("sergio");
        var laura = await api.ClienteDeAsync("laura");

        var perfilSergio = await sergio.GetFromJsonAsync<PerfilUsuario>("/api/auth/yo");
        Assert.True(perfilSergio!.EsEmpleado);
        Assert.Empty(perfilSergio.Permisos);
        Assert.Equal(HttpStatusCode.Forbidden, (await sergio.GetAsync("/api/caja-negra")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await laura.GetAsync("/api/caja-negra?tamano=5")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/caja-negra")).StatusCode);
    }

    [FactBd]
    public async Task Un_refresh_da_una_sesion_nueva()
    {
        var login = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new PeticionLogin("elena", ApiAmason.PasswordPrueba));
        var sesion = await login.Content.ReadFromJsonAsync<RespuestaSesion>();

        var refresh = await api.CreateClient().PostAsJsonAsync("/api/auth/refresh", new PeticionRefresh(sesion!.TokenRefresh));
        var falso = await api.CreateClient().PostAsJsonAsync("/api/auth/refresh", new PeticionRefresh(sesion.TokenAcceso));

        Assert.True(refresh.IsSuccessStatusCode, await refresh.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, falso.StatusCode);

        // Cada token de refresco vale una vez, y al cerrar sesión deja de valer
        var otraVez = await api.CreateClient().PostAsJsonAsync("/api/auth/refresh", new PeticionRefresh(sesion.TokenRefresh));
        Assert.Equal(HttpStatusCode.Unauthorized, otraVez.StatusCode);
        var nueva = await refresh.Content.ReadFromJsonAsync<RespuestaSesion>();
        await api.CreateClient().PostAsJsonAsync("/api/auth/salir", new PeticionRefresh(nueva!.TokenRefresh));
        var trasSalir = await api.CreateClient().PostAsJsonAsync("/api/auth/refresh", new PeticionRefresh(nueva.TokenRefresh));
        Assert.Equal(HttpStatusCode.Unauthorized, trasSalir.StatusCode);
    }

    [FactBd]
    public async Task Demasiados_fallos_bloquean_la_cuenta_un_rato()
    {
        try
        {
            for (var i = 0; i < 4; i++)
                Assert.Equal(HttpStatusCode.Unauthorized,
                    (await api.CreateClient().PostAsJsonAsync("/api/auth/login", new PeticionLogin("sergio", "MalaClave1"))).StatusCode);
            var quinto = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new PeticionLogin("sergio", "MalaClave1"));
            var buena = await api.CreateClient().PostAsJsonAsync("/api/auth/login", new PeticionLogin("sergio", ApiAmason.PasswordPrueba));

            Assert.Equal(HttpStatusCode.TooManyRequests, quinto.StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, buena.StatusCode);   // ni con la buena hasta que pase el bloqueo
        }
        finally
        {
            using var bd = api.Bd();
            await bd.Usuario.Where(u => u.NombreUsuario == "sergio")
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.BloqueadoHasta, (DateTime?)null).SetProperty(x => x.IntentosFallidos, (sbyte)0));
        }
    }

    [FactBd]
    public async Task La_caja_negra_no_se_puede_modificar()
    {
        using var bd = api.Bd();

        var ex = await Assert.ThrowsAnyAsync<Exception>(() =>
            bd.Database.ExecuteSqlRawAsync("UPDATE registro_actividad SET detalle = 'cambiado' WHERE id_registro = 1"));

        Assert.Equal((409, "error.actividad.no_se_puede_modificar"), TraductorErroresBd.Traducir(ex));
    }

    [FactBd]
    public async Task El_error_de_un_trigger_llega_como_409_con_su_clave_de_texto()
    {
        using var bd = api.Bd();
        bd.ContactoExterno.Add(new AmaSon.Dominio.Entidades.ContactoExterno
        {
            Email = "Amason.Empresa+ventas@gmail.com",   // es el buzón de empresa: el trigger lo rechaza
            Origen = "manual",
            Estado = "pendiente"
        });

        var ex = await Assert.ThrowsAnyAsync<Exception>(() => bd.SaveChangesAsync());

        Assert.Equal((409, "error.correo.contacto_es_cuenta_empresa"), TraductorErroresBd.Traducir(ex));
    }
}

/// <summary>Textos de la aplicación desde la base de datos (database/textos.sql) y el idioma de cada usuario.</summary>
public class TextosTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    [FactBd]
    public async Task Los_textos_llegan_en_cada_idioma_y_si_no_existe_en_el_de_por_defecto()
    {
        var cliente = api.CreateClient();
        var en = await cliente.GetFromJsonAsync<Dictionary<string, string>>("/api/textos?idioma=en");
        var otro = await cliente.GetFromJsonAsync<Dictionary<string, string>>("/api/textos?idioma=xx");

        Assert.Equal("Create an account", en!["registro.titulo"]);
        Assert.Equal("Crear una cuenta", otro!["registro.titulo"]);
        Assert.Equal("No hay stock suficiente de este producto", otro["error.stock.insuficiente"]);
    }

    [FactBd]
    public async Task Cada_usuario_guarda_su_idioma_y_solo_puede_elegir_uno_que_exista()
    {
        var elena = await api.ClienteDeAsync("elena");
        try
        {
            Assert.Equal(HttpStatusCode.NoContent, (await elena.PutAsJsonAsync("/api/textos/mi-idioma", new { codigo = "en" })).StatusCode);
            Assert.Equal("en", (await elena.GetFromJsonAsync<PerfilUsuario>("/api/auth/yo"))!.Idioma);
            Assert.Equal(HttpStatusCode.BadRequest, (await elena.PutAsJsonAsync("/api/textos/mi-idioma", new { codigo = "fr" })).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await api.CreateClient().PutAsJsonAsync("/api/textos/mi-idioma", new { codigo = "en" })).StatusCode);
        }
        finally
        {
            await elena.PutAsJsonAsync("/api/textos/mi-idioma", new { codigo = "es" });
        }
    }
}

public sealed class GeocodificadorFalso() : AmaSon.Infraestructura.Geo.GeocodificadorNominatim(new HttpClient(), new ConfigurationBuilder().Build(),
    Microsoft.Extensions.Logging.Abstractions.NullLogger<AmaSon.Infraestructura.Geo.GeocodificadorNominatim>.Instance)
{
    /// <summary>"Calle Perdida" no se encuentra; el resto, en un círculo alrededor del almacén según su código postal.</summary>
    public override Task<AmaSon.Infraestructura.Geo.Coordenadas?> BuscarAsync(string direccion, string codigoPostal, string ciudad, CancellationToken ct = default)
    {
        if (direccion.Contains("Perdida")) return Task.FromResult<AmaSon.Infraestructura.Geo.Coordenadas?>(null);
        var angulo = int.Parse(codigoPostal) % 360 * Math.PI / 180;
        return Task.FromResult<AmaSon.Infraestructura.Geo.Coordenadas?>(new(
            (decimal)(40.3925 + 0.03 * Math.Sin(angulo)), (decimal)(-3.695 + 0.03 * Math.Cos(angulo))));
    }
}
