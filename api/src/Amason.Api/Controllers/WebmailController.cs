using Amason.Api.Auth;
using Amason.Api.Correo;
using Amason.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Amason.Api.Controllers;

[ApiController]
[Route("api/webmail")]
[Authorize] // hace falta haber iniciado sesión (cookie o JWT)
public class WebmailController(AmasonDbContext db, PoliticaCorreo politica) : ControllerBase
{
    // Aviso visual para la web mientras se escribe el destinatario: qué es esa dirección y si
    // el usuario autenticado puede escribirle. La decisión real se vuelve a tomar al enviar.
    [HttpGet("destinatario")]
    public async Task<ActionResult<ComprobacionDestinatarioDto>> ComprobarDestinatario(
        [FromQuery] string email, CancellationToken ct)
    {
        var id = ClaimsUsuario.IdUsuario(User);
        var yo = id is null ? null : await db.Usuarios.FindAsync([id.Value], ct);
        if (yo is null || !yo.Activo) return Unauthorized();

        var tipo = await politica.ClasificarAsync(email, ct);
        var permitido = await politica.PuedeEscribirAsync(yo, email, ct);
        return new ComprobacionDestinatarioDto(email, tipo, permitido);
    }
}

public record ComprobacionDestinatarioDto(string Email, TipoDestinatario Tipo, bool Permitido);
