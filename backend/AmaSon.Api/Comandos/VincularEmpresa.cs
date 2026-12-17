using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Registro;

namespace AmaSon.Api.Comandos;

/// <summary>
/// dotnet run -- vincular-empresa B41000004
/// Une la cuenta registrada con ese CIF a su empresa colaboradora, para que vea todos sus paquetes.
/// No se hace solo al registrarse: el CIF es público y cualquiera podría ver los datos de los destinatarios.
/// </summary>
public static class VincularEmpresa
{
    public static async Task<int> EjecutarAsync(IServiceProvider servicios, string cif)
    {
        using var scope = servicios.CreateScope();
        var registro = scope.ServiceProvider.GetRequiredService<ServicioRegistro>();
        try
        {
            var (cliente, empresa) = await registro.CuentaParaVincularAsync(cif);
            Console.WriteLine($"Cuenta:  {cliente.Nombre}, {cliente.Email}");
            Console.WriteLine(empresa is null ? "Empresa: se dará de alta como colaboradora" : $"Empresa: {empresa.Nombre}");
            Console.Write("Esa cuenta verá todos los paquetes de la empresa. ¿Has comprobado que es suya? (s/n): ");
            if (Console.ReadLine()?.Trim().ToLowerInvariant() is not ("s" or "si" or "sí"))
            {
                Console.Error.WriteLine("No se ha cambiado nada.");
                return 1;
            }
            await registro.VincularEmpresaAsync(cif);
            Console.WriteLine("Cuenta vinculada.");
            return 0;
        }
        catch (ExcepcionNegocio ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
}
