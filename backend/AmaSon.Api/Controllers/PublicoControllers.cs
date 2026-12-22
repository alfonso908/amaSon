using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Publico;
using AmaSon.Aplicacion.Registro;
using AmaSon.Aplicacion.Seguimiento;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AmaSon.Api.Controllers;

[ApiController]
[Route("api/registro")]
[AllowAnonymous]
[EnableRateLimiting(LimitesPeticiones.Sesion)]
public sealed class RegistroController(ServicioRegistro registro) : ControllerBase
{
    [HttpPost("cliente")]
    [Accion("registrar_cliente", "usuario")]
    public async Task<IActionResult> Cliente(PeticionRegistroCliente peticion, CancellationToken ct)
    {
        Anotar(await registro.RegistrarClienteAsync(peticion, ct));
        return StatusCode(201, new
        {
            mensaje = peticion.Tipo?.Trim().ToLowerInvariant() == "proveedor"
                ? "Cuenta creada y solicitud para vender enviada. Ya puedes iniciar sesión: en tu cuenta verás si la oficina la aprueba."
                : "Cuenta creada. Ya puedes iniciar sesión."
        });
    }

    [HttpPost("punto")]
    [Accion("solicitar_punto", "punto_colaborador")]
    public async Task<IActionResult> Punto(PeticionRegistroPunto peticion, CancellationToken ct)
    {
        Anotar(await registro.SolicitarPuntoAsync(peticion, ct));
        return StatusCode(201, new { mensaje = "Solicitud enviada. Logística la revisará y podrás ver su estado al iniciar sesión." });
    }

    private void Anotar(int id)
    {
        HttpContext.Items[ClavesContexto.IdUsuario] = id;
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)id;
    }
}

[ApiController]
[Route("api/seguimiento")]
public sealed class SeguimientoController(ServicioSeguimiento seguimiento) : ControllerBase
{
    /// <summary>Sin sesión solo se ve la ciudad; el acceso lo decide la API según quién pregunta.</summary>
    [HttpGet("{numero}")]
    [AllowAnonymous]
    [EnableRateLimiting(LimitesPeticiones.Consulta)]
    public Task<SeguimientoVista> Consultar(string numero, CancellationToken ct) =>
        seguimiento.ConsultarAsync(numero, User.IdUsuario(), ct);

    [HttpGet("mios")]
    [Authorize]
    public Task<List<PaqueteResumen>> Mios(CancellationToken ct) => seguimiento.DelClienteAsync(User.IdUsuario()!.Value, ct);
}

[ApiController]
[Route("api/publico")]
[AllowAnonymous]
public sealed class PublicoController(ServicioPublico publico) : ControllerBase
{
    [HttpGet("puntos")]
    public Task<List<PuntoRecogida>> Puntos([FromQuery] string? buscar, [FromQuery] double? lat, [FromQuery] double? lng, CancellationToken ct) =>
        publico.PuntosAsync(buscar, lat, lng, ct);

    [HttpGet("mas-vendidos")]
    public Task<List<ProductoDestacado>> MasVendidos([FromQuery] int cantidad = 4, CancellationToken ct = default) =>
        publico.MasVendidosAsync(cantidad, ct);

    [HttpGet("contacto")]
    public Task<DatosContacto> Contacto(CancellationToken ct) => publico.ContactoAsync(ct);
}

/// <summary>Mi cuenta: el cliente consulta y corrige sus propios datos.</summary>
[ApiController]
[Route("api/cuenta/datos")]
[Authorize]
public sealed class MisDatosController(ServicioMisDatos misDatos) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet]
    public Task<MisDatos> Leer(CancellationToken ct) => misDatos.LeerAsync(Yo, ct);

    [HttpPut]
    [Accion("modificar_mis_datos", "cliente")]
    public Task<MisDatos> Guardar(PeticionMisDatos p, CancellationToken ct) => misDatos.GuardarAsync(Yo, p, ct);
}
