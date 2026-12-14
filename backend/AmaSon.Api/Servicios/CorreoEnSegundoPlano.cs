using AmaSon.Aplicacion.Correo;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Api.Servicios;

/// <summary>
/// Revisa por IMAP las cuentas de correo cada "minutos_revision_imap" (configuracion).
/// Se puede apagar con Correo:RevisarImap = false (las pruebas lo hacen).
/// </summary>
public sealed class CorreoEnSegundoPlano(IServiceScopeFactory ambitos, IConfiguration configuracion, ILogger<CorreoEnSegundoPlano> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!configuracion.GetValue("Correo:RevisarImap", true)) return;
        while (!ct.IsCancellationRequested)
        {
            var minutos = 1;
            try
            {
                using var ambito = ambitos.CreateScope();
                var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
                var valor = await bd.Configuracion.Where(c => c.Clave == "minutos_revision_imap").Select(c => c.Valor).FirstOrDefaultAsync(ct);
                minutos = int.TryParse(valor, out var m) ? Math.Clamp(m, 1, 60) : 1;
                await ambito.ServiceProvider.GetRequiredService<ServicioRecepcion>().RevisarTodasAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                log.LogWarning(e, "No se han podido revisar las cuentas de correo");
            }
            await Task.Delay(TimeSpan.FromMinutes(minutos), ct).ContinueWith(_ => { }, CancellationToken.None);
        }
    }
}
