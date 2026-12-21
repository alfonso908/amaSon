using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Comun;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Historicos;
using Microsoft.EntityFrameworkCore;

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
        catch (BadHttpRequestException ex)
        {
            await Respuestas.ErrorAsync(contexto, ex.StatusCode,
                ex.StatusCode == 413 ? "Lo que envías ocupa demasiado. Un fichero puede tener como mucho 10 MB." : "La petición no es válida.");
        }
        catch (AlmacenNoDisponibleException ex)
        {
            log.LogError(ex, "El servidor de archivos no responde en {Metodo} {Ruta}", contexto.Request.Method, contexto.Request.Path);
            await Respuestas.ErrorAsync(contexto, 503, ex.Message);
        }
        catch (HistoricoNoDisponibleException ex)
        {
            log.LogError(ex, "Un histórico no responde en {Metodo} {Ruta}", contexto.Request.Method, contexto.Request.Path);
            await Respuestas.ErrorAsync(contexto, 503, ex.Message);
        }
        catch (Exception ex) when (TraductorErroresBd.Traducir(ex) is { } error)
        {
            await Respuestas.ErrorAsync(contexto, error.Estado, await TextoAsync(contexto, error.Mensaje));
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !contexto.RequestAborted.IsCancellationRequested)
        {
            log.LogError(ex, "Error no controlado en {Metodo} {Ruta}", contexto.Request.Method, contexto.Request.Path);
            await Respuestas.ErrorAsync(contexto, 500, "Ha ocurrido un error inesperado. Inténtalo de nuevo más tarde.");
        }
    }

    private const string SinTexto = "No se ha podido hacer el cambio: no cumple las reglas de la aplicación.";

    /// <summary>
    /// Desde la v10 los triggers devuelven una clave (error.stock.insuficiente). Su texto está en la base de datos,
    /// en el idioma del usuario o, si no tiene, en el de por defecto.
    /// </summary>
    private async Task<string> TextoAsync(HttpContext contexto, string mensaje)
    {
        if (!TraductorErroresBd.EsClave(mensaje)) return mensaje;
        try
        {
            var bd = contexto.RequestServices.GetRequiredService<AmasonContext>();
            var idUsuario = contexto.User.IdUsuario();
            var texto = await bd.Database
                .SqlQuery<string>($"SELECT fn_texto({mensaje}, fn_idioma_usuario({idUsuario})) AS Value")
                .FirstOrDefaultAsync();
            // fn_texto devuelve la propia clave si no tiene texto: al usuario no se le enseña
            return texto is null || texto == mensaje ? SinTexto : texto;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "No se ha podido leer el texto de {Clave}", mensaje);
            return SinTexto;
        }
    }
}
