using System.ComponentModel.DataAnnotations;
using Amason.Api.Correo;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Amason.Api.Controllers;

// SOLO EN DESARROLLO (en producción responde 404). Mailpit no tiene IMAP, así que para probar
// la bandeja del correo externo sin la cuenta real de Gmail, esto hace como si hubiera llegado
// un correo a la cuenta de empresa. Pasa por la misma RecepcionCorreo que el lector IMAP.
[ApiController]
[Route("api/dev")]
[Authorize(Roles = nameof(Rol.JefeAdministracion))]
public class DesarrolloController(IWebHostEnvironment entorno, RecepcionCorreo recepcion) : ControllerBase
{
    [HttpPost("correo-entrante")]
    public async Task<ActionResult<CorreoSimuladoDto>> SimularCorreoEntrante(SimularCorreoDto dto)
    {
        if (!entorno.IsDevelopment()) return NotFound();

        var correo = new CorreoRecibido(dto.De, dto.Nombre, dto.Para, dto.Asunto, dto.Cuerpo ?? "",
            DateTime.UtcNow, $"{Guid.NewGuid():N}@simulado.amason.local", dto.EnRespuestaA);
        return new CorreoSimuladoDto(await recepcion.ProcesarAsync(correo), correo.MessageId!);
    }
}

// Para: la dirección a la que "escribe", p. ej. amason.empresa+juan@gmail.com
// EnRespuestaA: el Message-ID de un correo que enviamos (para probar los hilos)
public record SimularCorreoDto(
    [Required] string De,
    string? Nombre,
    [Required, MinLength(1)] List<string> Para,
    [Required] string Asunto,
    string? Cuerpo,
    string? EnRespuestaA);

public record CorreoSimuladoDto(ResultadoRecepcion Resultado, string MessageId);
