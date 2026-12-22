using System.Threading.RateLimiting;
using AmaSon.Api.Middleware;

namespace AmaSon.Api.Seguridad;

/// <summary>Peticiones por minuto de cada usuario o, sin sesión, de cada dirección IP.</summary>
public static class LimitesPeticiones
{
    /// <summary>Frena los intentos de adivinar contraseñas: 10 por minuto.</summary>
    public const string Sesion = "sesion";
    /// <summary>Frena a quien recorre los números de seguimiento uno a uno: 60 por minuto.</summary>
    public const string Consulta = "consulta";
    /// <summary>Frena a quien prueba códigos de recogida, que solo tienen 4 cifras: 10 por minuto.</summary>
    public const string Codigo = "codigo";

    public static IServiceCollection AddLimitesPeticiones(this IServiceCollection servicios) =>
        servicios.AddRateLimiter(o =>
        {
            // Las pruebas los suben: hacen muchas peticiones seguidas desde la misma "IP"
            Limitar(Sesion, "Limites:SesionPorMinuto", 10);
            Limitar(Consulta, "Limites:ConsultaPorMinuto", 60);
            Limitar(Codigo, "Limites:CodigoPorMinuto", 10);
            o.OnRejected = (c, _) => new ValueTask(Respuestas.ErrorAsync(c.HttpContext, 429,
                "Demasiados intentos. Espera un minuto y vuelve a probar."));

            void Limitar(string politica, string clave, int normal) => o.AddPolicy(politica, contexto => RateLimitPartition.GetFixedWindowLimiter(
                contexto.User.IdUsuario()?.ToString() ?? "ip " + contexto.Connection.RemoteIpAddress,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = contexto.RequestServices.GetRequiredService<IConfiguration>().GetValue(clave, normal),
                    Window = TimeSpan.FromMinutes(1),
                }));
        });
}
