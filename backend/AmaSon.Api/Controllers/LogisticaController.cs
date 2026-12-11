using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Aplicacion.Permisos;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

public sealed record PeticionSimulador(bool Activo);

[ApiController]
[Route("api/logistica")]
public sealed class LogisticaController(ServicioMapa mapa, ServicioSimulador simulador) : ControllerBase
{
    /// <summary>Rutas del día (hoy si no se indica) con posiciones, paradas y desvíos.</summary>
    [HttpGet("mapa")]
    [Permiso("rutas", NivelPermiso.Leer)]
    public Task<Mapa> Mapa([FromQuery] DateOnly? fecha, CancellationToken ct) =>
        mapa.DelDiaAsync(fecha ?? DateOnly.FromDateTime(DateTime.Now), ct);

    [HttpPost("rutas/{id:int}/iniciar")]
    [Accion("iniciar_ruta", "ruta")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public async Task<IActionResult> Iniciar(int id, CancellationToken ct)
    {
        await mapa.IniciarRutaAsync(id, ct);
        return NoContent();
    }

    [HttpGet("simulador")]
    [Permiso("rutas", NivelPermiso.Leer)]
    public Task<EstadoSimulador> Simulador(CancellationToken ct) => simulador.EstadoAsync(ct);

    [HttpPost("simulador")]
    [Permiso("rutas", NivelPermiso.Editar)]
    [Accion("cambiar_simulador", "configuracion")]
    public async Task<EstadoSimulador> CambiarSimulador(PeticionSimulador peticion, CancellationToken ct)
    {
        await simulador.ActivarAsync(peticion.Activo, User.IdUsuario()!.Value, ct);
        return await simulador.EstadoAsync(ct);
    }

    /// <summary>Saca la furgoneta de su ruta unos pasos, para comprobar que llega el aviso.</summary>
    [HttpPost("simulador/rutas/{id:int}/desvio")]
    [Accion("simular_desvio", "ruta")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public async Task<IActionResult> Desvio(int id, CancellationToken ct)
    {
        await simulador.ForzarDesvioAsync(id, ct);
        return NoContent();
    }

    [HttpPost("simulador/rutas/{id:int}/reiniciar")]
    [Accion("reiniciar_simulacion", "ruta")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public async Task<IActionResult> Reiniciar(int id, CancellationToken ct)
    {
        await simulador.ReiniciarAsync(id, ct);
        return NoContent();
    }
}
