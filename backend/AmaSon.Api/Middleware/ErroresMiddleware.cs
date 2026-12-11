using AmaSon.Aplicacion.Comun;
using AmaSon.Infraestructura.Datos;

namespace AmaSon.Api.Middleware;

/// <summary>
/// Convierte las excepciones en respuestas claras: errores de negocio con su código,
/// errores de la base de datos (triggers 45000, restricciones) en 400/409, y el resto en 500 sin detalles.
/// </summary>
public sealed class ErroresMiddleware(RequestDelegate next, ILogger<ErroresMiddleware> log)
{
    public async Task InvokeAsync(HttpContext contexto)
    {
        try
        {
            await next(contexto);
        }
        catch (ExcepcionNegocio ex)
        {
            await Respuestas.ErrorAsync(contexto, ex.Estado, ex.Message);
        }
        catch (Exception ex) when (TraductorErroresBd.Traducir(ex) is { } error)
        {
            await Respuestas.ErrorAsync(contexto, error.Estado, error.Mensaje);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !contexto.RequestAborted.IsCancellationRequested)
        {
            log.LogError(ex, "Error no controlado en {Metodo} {Ruta}", contexto.Request.Method, contexto.Request.Path);
            await Respuestas.ErrorAsync(contexto, 500, "Ha ocurrido un error inesperado. Inténtalo de nuevo más tarde.");
        }
    }
}
