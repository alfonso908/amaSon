using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Geo;
using AmaSon.Infraestructura.Pagos;
using AmaSon.Infraestructura.Seguridad;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Infraestructura;

public static class DependenciasInfraestructura
{
    public static IServiceCollection AddInfraestructura(this IServiceCollection servicios, IConfiguration config)
    {
        // Se lee al crear el contexto, cuando la configuración ya está completa
        servicios.AddDbContext<AmasonContext>((sp, o) => o.UseMySql(
            sp.GetRequiredService<IConfiguration>().GetConnectionString("Amason")
                ?? throw new InvalidOperationException("Falta ConnectionStrings:Amason (datos BD_ del .env, user-secrets o variable de entorno)."),
            ServerVersion.Parse("8.4.0-mysql")));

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
        servicios.AddSingleton<CifradoCorreo>();
        servicios.AddSingleton<EnviadorSmtp>();
        servicios.AddSingleton<LectorImap>();
        servicios.AddSingleton<AlmacenAdjuntos>();
        servicios.Configure<OpcionesRedsys>(config.GetSection("Redsys"));
        servicios.AddHttpClient<ClienteRedsys>(c => c.Timeout = TimeSpan.FromSeconds(20));
        servicios.AddHttpClient<GeocodificadorNominatim>(c =>
        {
            c.BaseAddress = new Uri("https://nominatim.openstreetmap.org/");
            c.Timeout = TimeSpan.FromSeconds(5);
            c.DefaultRequestHeaders.UserAgent.ParseAdd("amason-app/1.0");   // Nominatim exige identificar la aplicación
        });
        return servicios;
    }
}
