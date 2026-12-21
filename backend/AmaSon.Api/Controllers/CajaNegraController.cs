using AmaSon.Api.Middleware;
using Microsoft.EntityFrameworkCore;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.CajaNegra;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Infraestructura.Datos;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

/// <summary>Caja negra: solo lectura. La base de datos impide modificar o borrar sus registros.</summary>
[ApiController]
[Route("api/caja-negra")]
[Permiso("caja_negra", NivelPermiso.Leer)]
public sealed class CajaNegraController(AmasonContext bd) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Consultar([FromQuery] FiltroCajaNegra filtro, CancellationToken ct)
    {
        var (registros, total) = await ServicioCajaNegra.ConsultarAsync(bd, filtro, ct);
        return Ok(new { registros, total });
    }

    [HttpGet("csv")]
    [Accion("exportar_caja_negra", "registro_actividad")]
    public async Task Exportar([FromQuery] FiltroCajaNegra filtro, CancellationToken ct)
    {
        static string Campo(string? s)
        {
            s ??= "";
            if (s.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@') s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
        Response.ContentType = "text/csv; charset=utf-8";
        Response.Headers.ContentDisposition = "attachment; filename=caja-negra.csv";
        await using var salida = new StreamWriter(Response.Body, new System.Text.UTF8Encoding(true), leaveOpen: true);
        await salida.WriteLineAsync("Id;Fecha;Id usuario;Usuario;Acción;Tabla;Id afectado;Detalle;Resultado");
        await foreach (var r in ServicioCajaNegra.Filtrar(bd, filtro).AsAsyncEnumerable().WithCancellation(ct))
            await salida.WriteLineAsync($"{r.Id};{r.Fecha:yyyy-MM-dd HH:mm:ss};{r.IdUsuario};{Campo(r.Usuario ?? "Sistema")};{Campo(r.Accion)};{Campo(r.Tabla)};{r.IdAfectado};{Campo(r.Detalle)};{Campo(r.Resultado)}");
    }
}
