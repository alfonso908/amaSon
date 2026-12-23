using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Infraestructura.Historicos;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

public sealed record PeticionSimulador(bool Activo);

/// <param name="Disponible">Si este servidor tiene configurado el histórico.</param>
public sealed record RutasTerminadas(bool Disponible, List<RutaTerminada> Rutas);

[ApiController]
[Route("api/logistica")]
public sealed class LogisticaController(ServicioMapa mapa, ServicioSimulador simulador, ServicioRutas rutas, ServicioEmpresasCliente empresas, ServicioDevoluciones devoluciones)
    : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    /// <summary>Las empresas cliente de logística (amaSón y las colaboradoras) con cuántos paquetes tiene de cada una.</summary>
    [HttpGet("empresas")]
    [Permiso("rutas", NivelPermiso.Leer)]
    public Task<List<EmpresaCliente>> Empresas(CancellationToken ct) => empresas.ListarAsync(ct);

    /// <summary>Los paquetes en curso de una empresa cliente.</summary>
    [HttpGet("empresas/{id:int}/paquetes")]
    [Permiso("rutas", NivelPermiso.Leer)]
    public Task<List<PaqueteEmpresaCliente>> PaquetesEmpresa(int id, CancellationToken ct) => empresas.PaquetesAsync(id, ct);

    /// <summary>Rutas de un día, lo que queda sin ruta, repartidores y vehículos.</summary>
    [HttpGet("planificacion")]
    [Permiso("rutas", NivelPermiso.Leer)]
    public Task<Planificacion> Planificacion([FromQuery] DateOnly? fecha, [FromQuery] bool atrasadas, CancellationToken ct) =>
        rutas.PlanificacionAsync(fecha ?? DateOnly.FromDateTime(DateTime.Now), ct, atrasadas);

    /// <summary>Cómo quedaron las rutas terminadas. Con un número de seguimiento, aquellas en las que estuvo ese paquete.</summary>
    [HttpGet("rutas/terminadas")]
    [Permiso("rutas", NivelPermiso.Leer)]
    public async Task<RutasTerminadas> Terminadas([FromQuery] string? numero, [FromServices] HistoricoRutas historico, CancellationToken ct) =>
        new(historico.Configurado, await historico.BuscarAsync(numero?.Trim().ToUpperInvariant(), ct));

    [HttpGet("devoluciones")]
    [Permiso("rutas", NivelPermiso.Leer)]
    public Task<List<DevolucionAdmin>> Devoluciones([FromQuery] string? estado, CancellationToken ct) => devoluciones.ListarAsync(estado, ct);

    /// <summary>Cuánto se devolvería y cómo, antes de confirmar.</summary>
    [HttpGet("devoluciones/{id:int}/reembolso")]
    [Permiso("rutas", NivelPermiso.Total)]
    public Task<Reembolso> Reembolso(int id, CancellationToken ct) => devoluciones.CalcularAsync(id, ct);

    /// <summary>El paquete ha vuelto y está bien: se reembolsa. No se deshace: solo quien tiene el control total.</summary>
    [HttpPost("devoluciones/{id:int}/verificar")]
    [Accion("verificar_devolucion", "devolucion")]
    [Permiso("rutas", NivelPermiso.Total)]
    public Task<Reembolso> Verificar(int id, CancellationToken ct) => devoluciones.VerificarAsync(Yo, id, ct);

    [HttpPost("rutas/proponer")]
    [Accion("proponer_rutas", "ruta")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public Task<ResultadoPropuesta> Proponer([FromQuery] DateOnly? fecha, [FromQuery] string? criterio, CancellationToken ct) =>
        rutas.ProponerAsync(fecha ?? DateOnly.FromDateTime(DateTime.Now), criterio switch
        {
            null or "" or "optimizar" => CriterioReparto.Optimizar,
            "equilibrar" => CriterioReparto.Equilibrar,
            _ => throw new ExcepcionNegocio(400, "El criterio tiene que ser optimizar o equilibrar."),
        }, ct);

    /// <summary>Reordena la ruta por el camino más corto.</summary>
    [HttpPost("rutas/{id:int}/optimizar")]
    [Accion("optimizar_ruta", "ruta")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public Task<ResultadoOrden> Optimizar(int id, CancellationToken ct) => rutas.OptimizarAsync(id, ct);

    /// <summary>Pasa una parada a otra ruta planificada del mismo día.</summary>
    [HttpPost("rutas/{id:int}/paradas/mover")]
    [Accion("mover_parada", "ruta")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public async Task<IActionResult> MoverParada(int id, PeticionMoverParada p, CancellationToken ct)
    {
        await rutas.MoverParadaAsync(id, p, ct);
        return NoContent();
    }

    [HttpPut("rutas/{id:int}")]
    [Accion("cambiar_ruta", "ruta")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public async Task<IActionResult> Cambiar(int id, PeticionCambioRuta p, CancellationToken ct)
    {
        await rutas.CambiarAsync(id, p, ct);
        return NoContent();
    }

    [HttpPost("rutas/{id:int}/revisar")]
    [Accion("revisar_ruta", "ruta")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public async Task<IActionResult> Revisar(int id, CancellationToken ct)
    {
        await rutas.RevisarAsync(id, Yo, ct);
        return NoContent();
    }

    [HttpDelete("rutas/{id:int}")]
    [Accion("borrar_ruta", "ruta")]
    [Permiso("rutas", NivelPermiso.Total)]
    public async Task<IActionResult> Borrar(int id, CancellationToken ct)
    {
        await rutas.BorrarAsync(id, ct);
        return NoContent();
    }

    [HttpPost("rutas/{id:int}/paradas")]
    [Accion("anadir_parada", "ruta")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public async Task<IActionResult> AnadirParada(int id, PeticionParada p, CancellationToken ct)
    {
        await rutas.AnadirParadaAsync(id, p, ct);
        return NoContent();
    }

    [HttpPost("rutas/{id:int}/paradas/quitar")]
    [Accion("quitar_parada", "ruta")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public async Task<IActionResult> QuitarParada(int id, PeticionParada p, CancellationToken ct)
    {
        await rutas.QuitarParadaAsync(id, p, ct);
        return NoContent();
    }

    [HttpPost("vehiculos/{id:int}/taller")]
    [Accion("vehiculo_taller", "vehiculo")]
    [Permiso("vehiculos", NivelPermiso.Editar)]
    public async Task<IActionResult> Taller(int id, PeticionTaller p, CancellationToken ct)
    {
        await rutas.EntrarTallerAsync(id, p, Yo, ct);
        return NoContent();
    }

    [HttpPost("vehiculos/{id:int}/taller/salida")]
    [Accion("vehiculo_sale_taller", "vehiculo")]
    [Permiso("vehiculos", NivelPermiso.Editar)]
    public async Task<IActionResult> SalidaTaller(int id, PeticionSalidaTaller p, CancellationToken ct)
    {
        await rutas.SalirTallerAsync(id, p, ct);
        return NoContent();
    }

    [HttpPut("repartidores/{id:int}/disponibilidad")]
    [Accion("cambiar_disponibilidad", "empleado")]
    [Permiso("repartidores", NivelPermiso.Editar)]
    public async Task<IActionResult> Disponibilidad(int id, PeticionDisponibilidad p, CancellationToken ct)
    {
        await rutas.CambiarDisponibilidadAsync(id, p, ct);
        return NoContent();
    }

    /// <summary>Prueba de entrega de un paquete (DNI de quien lo recogió, hora, lugar y firma).</summary>
    [HttpGet("pruebas-entrega")]
    [Accion("ver_prueba_entrega", "paquete")]
    [Permiso("paquetes", NivelPermiso.Leer)]
    public Task<PruebaEntrega> Prueba([FromQuery] string numero, CancellationToken ct) => rutas.PruebaAsync(numero ?? "", ct);

    [HttpGet("paquetes/{id:int}/firma")]
    [Accion("ver_firma", "paquete")]
    [Permiso("paquetes", NivelPermiso.Leer)]
    public async Task<IActionResult> Firma(int id, CancellationToken ct) => File(await rutas.FirmaAsync(id, ct), "image/png");

    /// <summary>La foto que adjuntó el repartidor a una entrega fallida.</summary>
    [HttpGet("incidencias/{id:int}/foto")]
    [Accion("ver_foto_incidencia", "incidencia_paquete")]
    [Permiso("paquetes", NivelPermiso.Leer)]
    public async Task<IActionResult> FotoIncidencia(int id, CancellationToken ct)
    {
        var (foto, tipo) = await rutas.FotoIncidenciaAsync(id, ct);
        return File(foto, tipo);
    }

    /// <summary>Rutas del día (hoy si no se indica) con posiciones, paradas y desvíos.</summary>
    [HttpGet("mapa/posiciones")]
    [Permiso("rutas", NivelPermiso.Leer)]
    public Task<ActualizacionMapa[]> Posiciones(CancellationToken ct) => mapa.PosicionesAsync(ct);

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
