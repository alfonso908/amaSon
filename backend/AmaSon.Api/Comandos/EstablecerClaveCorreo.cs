using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Seguridad;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Api.Comandos;

/// <summary>
/// dotnet run -- establecer-clave-correo nombre.amason@gmail.com
/// Pide la contraseña de aplicación de Gmail por la consola, la cifra y la guarda en cuenta_correo.
/// Así la contraseña no pasa nunca por la API ni por Git.
/// </summary>
public static class EstablecerClaveCorreo
{
    public static async Task<int> EjecutarAsync(IServiceProvider servicios, string email)
    {
        using var scope = servicios.CreateScope();
        var bd = scope.ServiceProvider.GetRequiredService<AmasonContext>();
        var cifrado = scope.ServiceProvider.GetRequiredService<CifradoCorreo>();

        var cuenta = await bd.CuentaCorreo.FirstOrDefaultAsync(c => c.Email == email.Trim().ToLower());
        if (cuenta is null)
        {
            Console.Error.WriteLine($"No hay ninguna cuenta de correo {email}. Dala de alta primero.");
            return 1;
        }

        Console.Write($"Contraseña de aplicación de Gmail para {cuenta.Email}: ");
        var password = Console.ReadLine()?.Replace(" ", "");   // Google la muestra en grupos de 4 separados por espacios
        if (string.IsNullOrEmpty(password))
        {
            Console.Error.WriteLine("No se ha cambiado nada.");
            return 1;
        }

        cuenta.PasswordAppCifrada = cifrado.Cifrar(password);
        cuenta.UltimoUidImap = null;   // empieza a leer desde los dos últimos días
        await bd.SaveChangesAsync();
        Console.WriteLine("Guardada y cifrada.");
        return 0;
    }
}
