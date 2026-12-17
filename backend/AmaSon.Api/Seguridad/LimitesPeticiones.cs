using System.Threading.RateLimiting;
using AmaSon.Api.Middleware;

namespace AmaSon.Api.Seguridad;

/// <summary>Frena los intentos de adivinar contraseñas: 10 peticiones por minuto y dirección IP.</summary>
public static class LimitesPeticiones
{
    public const string Sesion = "sesion";

    public static IServiceCollection AddLimitesPeticiones(this IServiceCollection servicios) =>
        servicios.AddRateLimiter(o =>
        {
            o.AddPolicy(Sesion, contexto => RateLimitPartition.GetFixedWindowLimiter(
                contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
                _ => new FixedWindowRateLimiterOptions
                {
                    // Las pruebas lo suben: hacen muchos inicios de sesión seguidos desde la misma "IP"
                    PermitLimit = contexto.RequestServices.GetRequiredService<IConfiguration>().GetValue("Limites:SesionPorMinuto", 10),
                    Window = TimeSpan.FromMinutes(1),
                }));
            o.OnRejected = (c, _) => new ValueTask(Respuestas.ErrorAsync(c.HttpContext, 429,
                "Demasiados intentos. Espera un minuto y vuelve a probar."));
        });
}
