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
}
