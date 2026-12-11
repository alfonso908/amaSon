using Amason.Api.Correo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Amason.Api.Controllers;

[ApiController]
[Route("api/webmail")]
[Authorize] // hace falta haber iniciado sesión (cookie o JWT)
public class WebmailController(PoliticaCorreo politica) : ControllerBase
{
    // Aviso visual para la web mientras se escribe el destinatario.
    // La decisión real se vuelve a tomar en /enviar.
    [HttpGet("destinatario")]
    public async Task<ActionResult<ComprobacionDestinatarioDto>> ComprobarDestinatario(
        [FromQuery] string email, CancellationToken ct)
    {
        var tipo = await politica.ClasificarAsync(email, ct);
        return new ComprobacionDestinatarioDto(email, tipo);
    }
}

public record ComprobacionDestinatarioDto(string Email, TipoDestinatario Tipo);
