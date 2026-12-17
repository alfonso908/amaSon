using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Contenidos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

/// <summary>Textos de la aplicación en cada idioma. Son públicos: los necesita la web antes de iniciar sesión.</summary>
[ApiController]
[Route("api/textos")]
public sealed class TextosController(ServicioTextos textos) : ControllerBase
{
    [HttpGet("idiomas")]
    [AllowAnonymous]
    public Task<List<IdiomaVista>> Idiomas(CancellationToken ct) => textos.IdiomasAsync(ct);

    [HttpGet]
    [AllowAnonymous]
    [ResponseCache(Duration = 60)]
    public Task<Dictionary<string, string>> Textos([FromQuery] string? idioma, CancellationToken ct) => textos.TextosAsync(idioma, ct);

    [HttpPut("mi-idioma")]
    [Authorize]
    [Accion("cambiar_idioma", "usuario")]
    public async Task<IActionResult> CambiarIdioma(PeticionIdioma p, CancellationToken ct)
    {
        await textos.CambiarIdiomaAsync(User.IdUsuario()!.Value, p.Codigo, ct);
        return NoContent();
    }
}
