using Amason.Api.Correo;
using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Amason.Api.Controllers;

// Correo externo de cada empleado: lo que envía a contactos aprobados (sale por la cuenta de
// empresa con su etiqueta) y lo que le llega de ellos. Solo para quien tiene PuedeEnviarExterno,
// y cada uno ve únicamente SUS correos (ni la CEO ni administración ven los de otro).
// Los contactos a los que se puede escribir: GET /api/contactos.
[Route("api/externo")]
public class CorreoExternoController(AmasonDbContext db, CorreoExterno correo) : ControladorBuzon(db)
{
    protected override IQueryable<Mensaje> Visibles(int usuarioId) => correo.Visibles(usuarioId);
    protected override Task<List<Mensaje>> HiloAsync(int mensajeId, int usuarioId) => correo.HiloAsync(mensajeId, usuarioId);
    protected override bool PuedeUsar(Usuario usuario) => CorreoExterno.PuedeUsarlo(usuario);
    protected override string MotivoSinPermiso =>
        "Tu cuenta no tiene permiso para el correo externo. Lo concede administración.";

    // Enviar (o responder a un correo externo, con respuestaA). Solo a contactos aprobados.
    // Si alguno no lo está (o es una cuenta amaSón) -> 400 con noAutorizados y no sale nada.
    // Si el servidor de correo falla -> 502 y no se guarda nada.
    [HttpPost("mensajes")]
    public async Task<ActionResult<MensajeDto>> Enviar(NuevoMensajeDto dto, CancellationToken ct)
    {
        var yo = await YoAsync();
        if (yo is null) return SinPermiso();

        var resultado = await correo.EnviarAsync(yo, dto.Para, dto.Asunto, dto.Cuerpo, dto.RespuestaA, ct);
        return await RespuestaEnvioAsync(resultado, yo,
            "Estos destinatarios no están aprobados en la lista de confianza (o son cuentas amaSón, que van por el correo interno). " +
            "Puedes pedir que se añadan en /api/contactos/solicitudes.");
    }
}
