using System.Net.Http.Headers;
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

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<AmasonDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AmasonDbContext>>();
            services.AddDbContext<AmasonDbContext>(o => o.UseSqlite($"Data Source={_rutaBd};Pooling=False"));
        });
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
