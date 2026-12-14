using Amason.Api.Correo;
using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Controllers;

// Correo interno (chat con forma de correo) entre cuentas amaSón. Bandejas, leer, hilos y
// carpetas están en ControladorBuzon; aquí, quién lo usa, a quién se escribe y enviar.
[Route("api/interno")]
public class CorreoInternoController(AmasonDbContext db, CorreoInterno correo) : ControladorBuzon(db)
{
    protected override IQueryable<Mensaje> Visibles(int usuarioId) => correo.Visibles(usuarioId);
    protected override Task<List<Mensaje>> HiloAsync(int mensajeId, int usuarioId) => correo.HiloAsync(mensajeId, usuarioId);
    protected override bool PuedeUsar(Usuario usuario) => CorreoInterno.PuedeUsarlo(usuario);
    protected override string MotivoSinPermiso => "El correo interno es solo para las cuentas amaSón.";

    // Para autocompletar el "Para": cuentas amaSón activas. ?buscar= filtra por nombre o correo.
    [HttpGet("destinatarios")]
    public async Task<ActionResult<List<PersonaDto>>> Destinatarios([FromQuery] string? buscar)
    {
        if (await YoAsync() is null) return SinPermiso();

        var consulta = Db.Usuarios.AsNoTracking().Where(u => u.TipoEmail == TipoEmail.Amason && u.Activo);
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var texto = buscar.Trim().ToLower();
            consulta = consulta.Where(u => u.Nombre.ToLower().Contains(texto) || u.Email!.ToLower().Contains(texto));
        }
        var usuarios = await consulta.OrderBy(u => u.Nombre).Take(50).ToListAsync();
        return usuarios.Select(u => PersonaDto.Desde(u)!).ToList();
    }

    // Enviar (o responder, con respuestaA). El remitente es siempre quien ha iniciado sesión.
    // Si algún destinatario no es una cuenta amaSón activa -> 400 con noAutorizados y no se envía nada.
    [HttpPost("mensajes")]
    public async Task<ActionResult<MensajeDto>> Enviar(NuevoMensajeDto dto)
    {
        var yo = await YoAsync();
        if (yo is null) return SinPermiso();

        var resultado = await correo.EnviarAsync(yo, dto.Para, dto.Asunto, dto.Cuerpo, dto.RespuestaA);
        return await RespuestaEnvioAsync(resultado, yo,
            "Estos destinatarios no son cuentas amaSón activas. Para escribir fuera de la empresa usa el correo externo.");
    }
}
