using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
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
        var conexion = config.GetConnectionString("Amason")
            ?? throw new InvalidOperationException("Falta ConnectionStrings:Amason (user-secrets o variable de entorno).");
        servicios.AddDbContext<AmasonContext>(o => o.UseMySql(conexion, ServerVersion.Parse("8.4.0-mysql")));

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
        return servicios;
    }
}
