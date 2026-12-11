using AmaSon.Aplicacion.Logistica;
using AmaSon.Infraestructura.Datos;

namespace AmaSon.Api.Servicios;

/// <summary>
/// Mueve las furgonetas simuladas cada "simulador_intervalo_seg" mientras "simulador_activo" sea true.
/// Se puede apagar del todo con Simulador:EnSegundoPlano = false (las pruebas lo hacen).
/// </summary>
public sealed class SimuladorEnSegundoPlano(IServiceScopeFactory ambitos, IConfiguration configuracion, ILogger<SimuladorEnSegundoPlano> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!configuracion.GetValue("Simulador:EnSegundoPlano", true)) return;
        while (!ct.IsCancellationRequested)
        {
            var espera = TimeSpan.FromSeconds(5);
            try
            {
                using var ambito = ambitos.CreateScope();
                var bd = ambito.ServiceProvider.GetRequiredService<AmasonContext>();
                espera = TimeSpan.FromSeconds((await OpcionesLogistica.LeerAsync(bd, ct)).IntervaloSeg);
                await ambito.ServiceProvider.GetRequiredService<ServicioSimulador>().AvanzarAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                // Un fallo (por ejemplo, la base de datos parada) no debe tumbar la API: se reintenta en el siguiente paso
                log.LogWarning(e, "El simulador de furgonetas no ha podido avanzar");
            }
            await Task.Delay(espera, ct).ContinueWith(_ => { }, CancellationToken.None);
        }
    }
}
