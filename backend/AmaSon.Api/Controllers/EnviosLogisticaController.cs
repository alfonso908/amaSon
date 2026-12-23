using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Aplicacion.Permisos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AmaSon.Api.Controllers;

/// <summary>Los envíos desde la aplicación de logística: todo el recorrido con una sola sesión.</summary>
[ApiController]
[Route("api/logistica")]
public sealed class EnviosLogisticaController(ServicioEnviosLogistica envios, ServicioRutas rutas, ServicioReparto reparto) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet("envios")]
    [Permiso("paquetes")]
    public Task<EnviosPagina> Listar([FromQuery] string? situacion, [FromQuery] string? q, [FromQuery] int pagina = 1, CancellationToken ct = default) =>
        envios.ListarAsync(situacion, q, pagina, ct);

    [HttpGet("envios/{numero}")]
    [Permiso("paquetes")]
    public Task<EnvioDetalle> Detalle(string numero, CancellationToken ct) => envios.DetalleAsync(numero, ct);

    [HttpPost("envios/{id:int}/confirmar")]
    [Accion("confirmar_pedido", "paquete")]
    [Permiso("paquetes", NivelPermiso.Editar)]
    public async Task<IActionResult> Confirmar(int id, CancellationToken ct)
    {
        await envios.ConfirmarAsync(Yo, id, ct);
        return NoContent();
    }

    [HttpPost("envios/{id:int}/cancelar")]
    [Accion("cancelar_pedido", "paquete")]
    [Permiso("paquetes", NivelPermiso.Total)]
    public async Task<IActionResult> Cancelar(int id, CancellationToken ct)
    {
        await envios.CancelarAsync(Yo, id, ct);
        return NoContent();
    }

    [HttpPut("envios/{id:int}/recogida")]
    [Accion("cambiar_recogida", "paquete")]
    [Permiso("paquetes", NivelPermiso.Editar)]
    public async Task<IActionResult> Recogida(int id, PeticionRecogida p, CancellationToken ct)
    {
        await envios.CambiarRecogidaAsync(id, p, ct);
        return NoContent();
    }

    /// <summary>Cargarlo en la furgoneta, recogerlo por el camino o dejarlo en su punto, según por dónde vaya.</summary>
    [HttpPost("envios/{id:int}/escanear")]
    [Accion("escanear_paquete", "paquete")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public Task<ResultadoEscaneo> Escanear(int id, CancellationToken ct) => envios.EscanearAsync(Yo, id, ct);

    /// <summary>Con el código del cliente, el DNI y la firma, igual que el repartidor. En el historial queda quien lo hace.</summary>
    [HttpPost("envios/{id:int}/entregar")]
    [Accion("entregar_paquete", "paquete")]
    [Permiso("rutas", NivelPermiso.Editar)]
    [EnableRateLimiting(LimitesPeticiones.Codigo)]
    [RequestSizeLimit(1024 * 1024)]
    public async Task<IActionResult> Entregar(int id, PeticionEntrega p, CancellationToken ct)
    {
        await reparto.EntregarAsync(id, p, Yo, ct, oficina: true);
        return NoContent();
    }

    [HttpPost("envios/{id:int}/incidencia")]
    [Accion("incidencia_paquete", "paquete")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public Task<ResultadoIncidencia> Incidencia(int id, PeticionIncidencia p, CancellationToken ct) => reparto.IncidenciaAsync(id, p, Yo, ct, oficina: true);

    [HttpPost("rutas")]
    [Accion("crear_ruta", "ruta")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public async Task<Creado> CrearRuta(PeticionRutaNueva p, CancellationToken ct)
    {
        var id = await rutas.CrearAsync(p, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)id;
        return new Creado(id);
    }

    [HttpPost("rutas/{id:int}/cargar")]
    [Accion("cargar_ruta", "ruta")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public async Task<object> Cargar(int id, CancellationToken ct) => new { cargados = await envios.CargarRutaAsync(Yo, id, ct) };

    [HttpPost("rutas/{id:int}/salir")]
    [Accion("empezar_ruta", "ruta")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public Task<ResultadoInicio> Salir(int id, CancellationToken ct) => envios.SalirAsync(Yo, id, ct);

    [HttpPost("rutas/{id:int}/terminar")]
    [Accion("terminar_ruta", "ruta")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public Task<ResultadoFin> Terminar(int id, CancellationToken ct) => reparto.TerminarAsync(id, Yo, ct, oficina: true);

    /// <summary>Recoger una devolución de una ruta que está en la calle.</summary>
    [HttpPost("devoluciones/{id:int}/recoger")]
    [Accion("recoger_devolucion", "devolucion")]
    [Permiso("rutas", NivelPermiso.Editar)]
    public async Task<IActionResult> Recoger(int id, CancellationToken ct)
    {
        await reparto.RecogerAsync(id, Yo, ct, oficina: true);
        return NoContent();
    }
}

/// <summary>Los repartidores, desde logística (permiso de repartidores). Su disponibilidad sigue en LogisticaController.</summary>
[ApiController]
[Route("api/logistica/repartidores")]
public sealed class RepartidoresController(ServicioRepartidores repartidores) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet]
    [Permiso("repartidores")]
    public Task<List<RepartidorVista>> Listar(CancellationToken ct) => repartidores.ListarAsync(ct);

    [HttpPost]
    [Accion("crear_repartidor", "empleado")]
    [Permiso("repartidores", NivelPermiso.Total)]
    public async Task<Creado> Crear(PeticionRepartidor p, CancellationToken ct)
    {
        var id = await repartidores.CrearAsync(Yo, p, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)id;
        return new Creado(id);
    }

    [HttpPut("{id:int}")]
    [Accion("modificar_repartidor", "empleado")]
    [Permiso("repartidores", NivelPermiso.Editar)]
    public async Task<IActionResult> Editar(int id, PeticionRepartidor p, CancellationToken ct)
    {
        await repartidores.EditarAsync(id, p, ct);
        return NoContent();
    }

    [HttpPut("{id:int}/activo")]
    [Accion("activar_repartidor", "empleado")]
    [Permiso("repartidores", NivelPermiso.Total)]
    public async Task<IActionResult> Activar(int id, PeticionActivo p, CancellationToken ct)
    {
        await repartidores.ActivarAsync(Yo, id, p.Activo, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/avisos")]
    [Accion("avisar_repartidor", "empleado")]
    [Permiso("repartidores", NivelPermiso.Editar)]
    public async Task<IActionResult> Avisar(int id, PeticionAviso p, CancellationToken ct)
    {
        await repartidores.AvisarAsync(id, p, ct);
        return NoContent();
    }
}
