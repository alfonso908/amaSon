using System.Collections.Concurrent;
using System.Net.Http.Headers;
using Amason.Api.Correo;
using Amason.Api.Domain;
using System.Net.Http.Json;
using System.Text.Json;
using Amason.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Amason.Api.Tests;

// Arranca la API completa en memoria para los tests, con su propia BD SQLite temporal
// (así no se toca la amason.db de desarrollo).
public class FabricaApi : WebApplicationFactory<Program>
{
    private readonly string _rutaBd = Path.Combine(Path.GetTempPath(), $"amason-test-{Guid.NewGuid():N}.db");

    // Límite del formulario público. Alto por defecto para que no moleste al resto de tests.
    public int SolicitudesPorHora { get; init; } = 1000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development"); // carga datos de prueba y la clave JWT de desarrollo
        builder.UseSetting("FormularioPublico:SolicitudesPorHora", SolicitudesPorHora.ToString());
        builder.UseSetting("DatosPrueba:Conjunto", "Tests"); // juan, laura, ana... (no la copia de la BD MySQL)

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<AmasonDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AmasonDbContext>>();
            services.AddDbContext<AmasonDbContext>(o => o.UseSqlite($"Data Source={_rutaBd};Pooling=False"));

            // Nada sale por SMTP en los tests: se queda apuntado en EnvioFalso
            services.RemoveAll<IEnvioCorreo>();
            services.AddSingleton<IEnvioCorreo>(EnvioFalso);
        });
    }

    public EnvioCorreoFalso EnvioFalso { get; } = new();

    // Hace como si llegara un correo por IMAP a la cuenta de empresa.
    public async Task<ResultadoRecepcion> RecibirAsync(CorreoRecibido correo)
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<RecepcionCorreo>().ProcesarAsync(correo);
    }

    // https porque la cookie de sesión es Secure y solo viaja por https.
    public HttpClient CrearCliente(bool conCookies = true) => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = conCookies
    });

    // Cliente de la web con la sesión (cookie) ya iniciada.
    public async Task<HttpClient> ClienteWebAsync(string email, string password = DatosPrueba.PasswordPruebas)
    {
        var cliente = CrearCliente();
        var login = await cliente.PostAsJsonAsync("/api/auth/login", new { email, password });
        login.EnsureSuccessStatusCode();
        return cliente;
    }

    // Cliente de la app con un JWT.
    public async Task<HttpClient> ClienteAppAsync(string email, string password = DatosPrueba.PasswordPruebas)
    {
        var cliente = CrearCliente(conCookies: false);
        var respuesta = await cliente.PostAsJsonAsync("/api/auth/token", new { email, password });
        respuesta.EnsureSuccessStatusCode();
        var token = (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    // Para comprobar en la BD lo que no se ve por la API.
    public T ConBd<T>(Func<AmasonDbContext, T> consulta)
    {
        using var scope = Services.CreateScope();
        return consulta(scope.ServiceProvider.GetRequiredService<AmasonDbContext>());
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { File.Delete(_rutaBd); } catch { /* da igual si no se puede borrar */ }
    }
}

// Sustituye al SMTP: apunta lo que se habría enviado. Con Fallar = true hace como si Gmail no respondiera.
public class EnvioCorreoFalso : IEnvioCorreo
{
    public ConcurrentQueue<(Usuario Remitente, IReadOnlyCollection<string> Para, string Asunto, string? EnRespuestaA)> Enviados { get; } = new();
    public bool Fallar { get; set; }

    public Task<string> EnviarExternoAsync(Usuario remitente, IReadOnlyCollection<string> para, string asunto,
        string cuerpo, string? enRespuestaA = null, CancellationToken ct = default)
    {
        if (Fallar) throw new IOException("Gmail no responde (simulado)");
        // Construye el correo de verdad: así también salta la barrera de "nunca a @amason.com"
        var mime = EnvioCorreoSmtp.ConstruirMensaje(new OpcionesCuentaEmpresa(), remitente, para, asunto, cuerpo, enRespuestaA);
        Enviados.Enqueue((remitente, para.ToList(), asunto, enRespuestaA));
        return Task.FromResult(mime.MessageId);
    }
}
