using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Colaboradores;
using AmaSon.Aplicacion.Permisos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AmaSon.Api.Controllers;

/// <summary>Pantalla del punto de recogida. El servicio comprueba que quien llama es un punto aprobado y que el paquete es suyo.</summary>
[ApiController]
[Route("api/punto")]
[Authorize]
public sealed class PuntoController(ServicioPunto punto) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet]
    public Task<ResumenPunto> Resumen(CancellationToken ct) => punto.ResumenAsync(Yo, ct);

    [HttpPost("entregar")]
    [EnableRateLimiting(LimitesPeticiones.Codigo)]
    [Accion("entregar_en_punto", "paquete")]
    [RequestSizeLimit(1024 * 1024)]
    public async Task<IActionResult> Entregar(PeticionEntregaPunto p, CancellationToken ct) =>
        Ok(new { numero = await punto.EntregarAsync(Yo, p, ct) });

    [HttpPost("devoluciones")]
    [Accion("recibir_devolucion", "devolucion")]
    public async Task<IActionResult> Devolucion(PeticionDevolucionPunto p, CancellationToken ct) =>
        StatusCode(201, new { id = await punto.RecibirDevolucionAsync(Yo, p, ct) });

    /// <summary>El dinero en efectivo de una devolución: primero cuánto es y, con "pagar", queda entregado.</summary>
    [HttpPost("reembolsos")]
    [EnableRateLimiting(LimitesPeticiones.Codigo)]
    [Accion("entregar_reembolso", "devolucion")]
    public Task<ReembolsoPunto> Reembolso(PeticionReembolsoPunto p, CancellationToken ct) => punto.ReembolsarAsync(Yo, p, ct);
}

/// <summary>Facturas de la empresa colaboradora (sus paquetes y su seguimiento están en /api/seguimiento).</summary>
[ApiController]
[Route("api/empresa")]
[Authorize]
public sealed class EmpresaController(ServicioEmpresa empresa) : ControllerBase
{
    [HttpGet("facturas")]
    public Task<FacturasEmpresa> Facturas(CancellationToken ct) => empresa.FacturasAsync(User.IdUsuario()!.Value, ct);

    [HttpPut("domiciliacion")]
    [Accion("autorizar_cobro_banco", "cliente")]
    public async Task<IActionResult> Domiciliar(PeticionDomiciliacion p, CancellationToken ct)
    {
        await empresa.DomiciliarAsync(User.IdUsuario()!.Value, p, ct);
        return NoContent();
    }

    [HttpDelete("domiciliacion")]
    [Accion("quitar_cobro_banco", "cliente")]
    public async Task<IActionResult> QuitarDomiciliacion(CancellationToken ct)
    {
        await empresa.DomiciliarAsync(User.IdUsuario()!.Value, null, ct);
        return NoContent();
    }

    /// <summary>Pasos del seguimiento de sus paquetes desde una fecha, para el programa de la empresa (docs/api-empresas.md).</summary>
    [HttpGet("novedades")]
    public Task<Novedades> Novedades([FromQuery] DateTime? desde, CancellationToken ct) =>
        empresa.NovedadesAsync(User.IdUsuario()!.Value, desde, ct);
}

/// <summary>Altas de puntos de recogida, desde logística.</summary>
[ApiController]
[Route("api/logistica/puntos")]
public sealed class AltaPuntosController(ServicioAltaPuntos altas) : ControllerBase
{
    [HttpGet]
    [Permiso("puntos", NivelPermiso.Leer)]
    public Task<List<PuntoAlta>> Listar([FromQuery] string? estado, CancellationToken ct) => altas.ListarAsync(estado, ct);

    [HttpPost("{id:int}/aprobar")]
    [Accion("aprobar_punto", "punto_colaborador")]
    [Permiso("puntos", NivelPermiso.Editar)]
    public async Task<IActionResult> Aprobar(int id, PeticionAprobarPunto p, CancellationToken ct)
    {
        await altas.AprobarAsync(id, p, User.IdUsuario()!.Value, ct);
        return NoContent();
    }

    /// <summary>Corrige los datos del punto (nombre, contacto, dirección, horario y comisión). Responde si queda en el mapa.</summary>
    [HttpPut("{id:int}")]
    [Accion("editar_punto", "punto_colaborador")]
    [Permiso("puntos", NivelPermiso.Editar)]
    public async Task<RespuestaEditarPunto> Editar(int id, PeticionEditarPunto p, CancellationToken ct) =>
        new(await altas.EditarAsync(id, p, ct));

    [HttpPost]
    [Accion("crear_punto", "punto_colaborador")]
    [Permiso("puntos", NivelPermiso.Editar)]
    public async Task<IActionResult> Crear(PeticionCrearPunto p, CancellationToken ct)
    {
        var id = await altas.CrearAsync(p, User.IdUsuario()!.Value, ct);
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)id;
        return StatusCode(201, new Creado(id));
    }

    [HttpDelete("{id:int}")]
    [Accion("borrar_punto", "punto_colaborador")]
    [Permiso("puntos", NivelPermiso.Editar)]
    public async Task<IActionResult> Borrar(int id, CancellationToken ct)
    {
        await altas.BorrarAsync(id, ct);
        return NoContent();
    }

    /// <summary>Lo que ofrece el punto. El código es suyo: vuelve a empezar en cada punto.</summary>
    [HttpPost("{id:int}/servicios")]
    [Accion("crear_servicio", "servicio")]
    [Permiso("puntos", NivelPermiso.Editar)]
    public async Task<IActionResult> CrearServicio(int id, PeticionServicio p, CancellationToken ct) =>
        StatusCode(201, new { codigo = await altas.CrearServicioAsync(id, p, ct) });

    [HttpPut("{id:int}/servicios/{codigo:int}")]
    [Accion("editar_servicio", "servicio")]
    [Permiso("puntos", NivelPermiso.Editar)]
    public async Task<IActionResult> EditarServicio(int id, int codigo, PeticionServicio p, CancellationToken ct)
    {
        await altas.EditarServicioAsync(id, codigo, p, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}/servicios/{codigo:int}")]
    [Accion("borrar_servicio", "servicio")]
    [Permiso("puntos", NivelPermiso.Editar)]
    public async Task<IActionResult> BorrarServicio(int id, int codigo, CancellationToken ct)
    {
        await altas.BorrarServicioAsync(id, codigo, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/rechazar")]
    [Accion("rechazar_punto", "punto_colaborador")]
    [Permiso("puntos", NivelPermiso.Editar)]
    public async Task<IActionResult> Rechazar(int id, CancellationToken ct)
    {
        await altas.RechazarAsync(id, ct);
        return NoContent();
    }
}
