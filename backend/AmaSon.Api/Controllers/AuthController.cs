using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Autenticacion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AmaSon.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(ServicioAutenticacion auth) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(LimitesPeticiones.Sesion)]
    [Accion("iniciar_sesion", "usuario")]
    public async Task<RespuestaSesion> Login(PeticionLogin peticion, CancellationToken ct)
    {
        HttpContext.Items[ClavesContexto.Cuenta] = peticion.Usuario is { Length: > 150 } largo ? largo[..150] : peticion.Usuario;
        var sesion = await auth.IniciarSesionAsync(peticion, ct);
        AnotarUsuario(sesion.Perfil.Id);
        return sesion;
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(LimitesPeticiones.Consulta)]
    [SinCajaNegra]
    public Task<RespuestaSesion> Refresh(PeticionRefresh peticion, CancellationToken ct) =>
        auth.RefrescarAsync(peticion, ct);

    [HttpPost("salir")]
    [AllowAnonymous]
    [EnableRateLimiting(LimitesPeticiones.Consulta)]
    [Accion("cerrar_sesion", "usuario")]
    public async Task<IActionResult> Salir(PeticionRefresh peticion, CancellationToken ct)
    {
        if (await auth.CerrarSesionAsync(peticion, ct) is { } id) AnotarUsuario(id);
        return NoContent();
    }

    [HttpPost("recuperar")]
    [AllowAnonymous]
    [EnableRateLimiting(LimitesPeticiones.Sesion)]
    [Accion("solicitar_recuperacion", "usuario")]
    public async Task<IActionResult> Recuperar(PeticionRecuperar peticion, CancellationToken ct)
    {
        await auth.SolicitarRecuperacionAsync(peticion, ct);
        return Ok(new { mensaje = "Si el correo corresponde a una cuenta, te hemos enviado un enlace para cambiar la contraseña." });
    }

    [HttpPost("restablecer")]
    [AllowAnonymous]
    [EnableRateLimiting(LimitesPeticiones.Sesion)]
    [Accion("restablecer_password", "usuario")]
    public async Task<IActionResult> Restablecer(PeticionRestablecer peticion, CancellationToken ct)
    {
        AnotarUsuario(await auth.RestablecerAsync(peticion, ct));
        return Ok(new { mensaje = "Contraseña cambiada. Ya puedes iniciar sesión." });
    }

    [HttpGet("yo")]
    [Authorize]
    public Task<PerfilUsuario> Yo(CancellationToken ct) => auth.PerfilAsync(User.IdUsuario()!.Value, ct);

    private void AnotarUsuario(int id)
    {
        HttpContext.Items[ClavesContexto.IdUsuario] = id;
        HttpContext.Items[ClavesContexto.IdAfectado] = (long)id;
    }
}
