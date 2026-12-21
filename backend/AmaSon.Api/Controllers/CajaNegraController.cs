using AmaSon.Api.Middleware;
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

    [HttpGet("opciones")]
    public Task<OpcionesCajaNegra> Opciones(CancellationToken ct) => ServicioCajaNegra.OpcionesAsync(bd, ct);

    /// <summary>El resultado del filtro en un CSV. Exportarlo también queda registrado.</summary>
    [HttpGet("csv")]
    [Accion("exportar_caja_negra", "registro_actividad")]
    public async Task<IActionResult> Csv([FromQuery] FiltroCajaNegra filtro, CancellationToken ct) =>
        File(await ServicioCajaNegra.CsvAsync(bd, filtro, ct), "text/csv; charset=utf-8", $"caja_negra_{DateTime.Now:yyyyMMdd_HHmm}.csv");
}
