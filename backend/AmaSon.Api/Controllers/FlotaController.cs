using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Aplicacion.Oficina;
using AmaSon.Aplicacion.Permisos;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

/// <summary>Bases y vehículos.</summary>
[ApiController]
[Route("api/logistica/flota")]
public sealed class FlotaController(ServicioFlota flota) : ControllerBase
{
    [HttpGet]
    [Permiso("vehiculos")]
    public Task<Flota> Listar(CancellationToken ct) => flota.ListarAsync(ct);

    [HttpPost("bases")]
    [Accion("crear_base", "almacen")]
    [Permiso("vehiculos", NivelPermiso.Editar)]
    public async Task<IActionResult> CrearBase(PeticionBase p, CancellationToken ct) => Creado(await flota.GuardarBaseAsync(null, p, ct));

    [HttpPut("bases/{id:int}")]
    [Accion("editar_base", "almacen")]
    [Permiso("vehiculos", NivelPermiso.Editar)]
    public async Task<IActionResult> EditarBase(int id, PeticionBase p, CancellationToken ct)
    {
        await flota.GuardarBaseAsync(id, p, ct);
        return NoContent();
    }

    [HttpDelete("bases/{id:int}")]
    [Accion("borrar_base", "almacen")]
    [Permiso("vehiculos", NivelPermiso.Editar)]
    public async Task<IActionResult> BorrarBase(int id, CancellationToken ct)
    {
        await flota.BorrarBaseAsync(id, ct);
        return NoContent();
    }

    [HttpPost("vehiculos")]
    [Accion("crear_vehiculo", "vehiculo")]
    [Permiso("vehiculos", NivelPermiso.Editar)]
    public async Task<IActionResult> CrearVehiculo(PeticionVehiculo p, CancellationToken ct) => Creado(await flota.GuardarVehiculoAsync(null, p, ct));

    [HttpPut("vehiculos/{id:int}")]
    [Accion("editar_vehiculo", "vehiculo")]
    [Permiso("vehiculos", NivelPermiso.Editar)]
    public async Task<IActionResult> EditarVehiculo(int id, PeticionVehiculo p, CancellationToken ct)
    {
        await flota.GuardarVehiculoAsync(id, p, ct);
        return NoContent();
    }

    [HttpDelete("vehiculos/{id:int}")]
    [Accion("borrar_vehiculo", "vehiculo")]
    [Permiso("vehiculos", NivelPermiso.Editar)]
    public async Task<IActionResult> BorrarVehiculo(int id, CancellationToken ct)
    {
        await flota.BorrarVehiculoAsync(id, ct);
        return NoContent();
    }

    private ObjectResult Creado(int id)
    {
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)id;
        return StatusCode(201, new Creado(id));
    }
}
