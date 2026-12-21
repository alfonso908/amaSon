using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Geo;
using AmaSon.Infraestructura.Pagos;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Infraestructura;

public static class DependenciasInfraestructura
{
    public static IServiceCollection AddInfraestructura(this IServiceCollection servicios, IConfiguration config)
    {
        // Se lee al crear el contexto, cuando la configuración ya está completa. MySQL 8.4 salvo que se diga otra
        // versión (BD_VERSION del .env o BaseDatos:Version), por ejemplo 11.8.8-mariadb para el servidor del centro.
        servicios.AddDbContext<AmasonContext>((sp, o) =>
        {
            var c = sp.GetRequiredService<IConfiguration>();
            o.UseMySql(
                c.GetConnectionString("Amason")
                    ?? throw new InvalidOperationException("Falta ConnectionStrings:Amason (datos BD_ del .env, user-secrets o variable de entorno)."),
                ServerVersion.Parse(c["BaseDatos:Version"] is { Length: > 0 } v ? v : "8.4.0-mysql"));
        });

        // Las claves de cifrado se guardan fuera del repositorio
        var carpetaClaves = config["DataProtection:Carpeta"];
        if (string.IsNullOrWhiteSpace(carpetaClaves))
            carpetaClaves = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "amason", "claves");
        var dp = servicios.AddDataProtection()
            .SetApplicationName("amason")
            .PersistKeysToFileSystem(new DirectoryInfo(carpetaClaves));
        if (OperatingSystem.IsWindows())
            dp.ProtectKeysWithDpapi();

        servicios.Configure<OpcionesCorreo>(config.GetSection("Correo"));
        servicios.AddHttpContextAccessor();
        servicios.AddScoped<DireccionWeb>();
        servicios.AddSingleton<EnviadorSmtp>();
        servicios.AddSingleton<LectorImap>();
        servicios.AddSingleton<CorreoInterno>();
        servicios.AddSingleton<AlmacenAdjuntos>();
        servicios.AddSingleton<Historicos.HistoricoRutas>();
        servicios.AddHttpClient<Historicos.HistoricoRemesas>(c => c.Timeout = TimeSpan.FromSeconds(10));
        servicios.Configure<OpcionesRedsys>(config.GetSection("Redsys"));
        servicios.AddHttpClient<ClienteRedsys>(c => c.Timeout = TimeSpan.FromSeconds(20));
        servicios.AddHttpClient<GeocodificadorNominatim>(c =>
        {
            c.BaseAddress = new Uri("https://nominatim.openstreetmap.org/");
            c.Timeout = TimeSpan.FromSeconds(5);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("amason-app/1.0");   // Nominatim exige identificar la aplicación
        });
        servicios.AddHttpClient<TrazadoCalles>(c =>
        {
            var url = new Uri((config["OpenRouteService:Url"] ?? "https://api.heigit.org/").TrimEnd('/') + "/");
            c.BaseAddress = url.Host == "api.openrouteservice.org" ? new Uri("https://api.heigit.org/") : url;
            c.Timeout = TimeSpan.FromSeconds(8);
        });
        return servicios;
    }
}
