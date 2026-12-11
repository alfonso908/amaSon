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

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development"); // carga datos de prueba y la clave JWT de desarrollo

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

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { File.Delete(_rutaBd); } catch { /* da igual si no se puede borrar */ }
    }
}
