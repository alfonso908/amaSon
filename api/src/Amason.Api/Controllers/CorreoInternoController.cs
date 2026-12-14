using System.ComponentModel.DataAnnotations;
using Amason.Api.Auth;
using Amason.Api.Correo;
using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Controllers;

// Correo interno (chat con forma de correo) entre cuentas amaSón.
// Cada usuario solo ve y toca los mensajes en los que participa: todo pasa por CorreoInterno.Visibles.
// El cuerpo es texto plano: en Angular, mostrarlo siempre como texto (nunca [innerHTML]).
[ApiController]
[Route("api/interno")]
[Authorize]
public class CorreoInternoController(AmasonDbContext db, CorreoInterno correo) : ControllerBase
{
    private const int TamanoMaximoPagina = 100;

    // Para autocompletar el "Para": cuentas amaSón activas. ?buscar= filtra por nombre o correo.
    [HttpGet("destinatarios")]
    public async Task<ActionResult<List<PersonaDto>>> Destinatarios([FromQuery] string? buscar)
    {
        if (await YoAsync() is null) return SinPermiso();

        var consulta = db.Usuarios.AsNoTracking().Where(u => u.TipoEmail == TipoEmail.Amason && u.Activo);
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var texto = buscar.Trim().ToLower();
            consulta = consulta.Where(u => u.Nombre.ToLower().Contains(texto) || u.Email!.ToLower().Contains(texto));
        }
        var usuarios = await consulta.OrderBy(u => u.Nombre).Take(50).ToListAsync();
        return usuarios.Select(u => PersonaDto.Desde(u)!).ToList();
    }

    // Mensajes recibidos. ?carpeta=Entrada (por defecto) | Archivados | Papelera
    [HttpGet("recibidos")]
    public async Task<ActionResult<PaginaDto<MensajeResumenDto>>> Recibidos(
        [FromQuery] CarpetaRecibido carpeta = CarpetaRecibido.Entrada, [FromQuery] int pagina = 1, [FromQuery] int tamano = 20)
    {
        var yo = await YoAsync();
        if (yo is null) return SinPermiso();
        if (PaginaNoValida(pagina, tamano) is { } error) return error;

        var consulta = correo.Visibles(yo.Id)
            .Where(m => m.Destinatarios.Any(d => d.UsuarioId == yo.Id && d.Carpeta == carpeta));
        return await PaginarAsync(consulta, yo.Id, pagina, tamano);
    }

    // Mensajes enviados. ?carpeta=Enviados (por defecto) | Archivados | Papelera
    [HttpGet("enviados")]
    public async Task<ActionResult<PaginaDto<MensajeResumenDto>>> Enviados(
        [FromQuery] CarpetaEnviado carpeta = CarpetaEnviado.Enviados, [FromQuery] int pagina = 1, [FromQuery] int tamano = 20)
    {
        var yo = await YoAsync();
        if (yo is null) return SinPermiso();
        if (PaginaNoValida(pagina, tamano) is { } error) return error;

        var consulta = correo.Visibles(yo.Id).Where(m => m.RemitenteId == yo.Id && m.CarpetaRemitente == carpeta);
        return await PaginarAsync(consulta, yo.Id, pagina, tamano);
    }

    // Para el globo de "tienes N mensajes sin leer"
    [HttpGet("no-leidos")]
    public async Task<ActionResult<NoLeidosDto>> NoLeidos()
    {
        var yo = await YoAsync();
        if (yo is null) return SinPermiso();

        var total = await db.MensajeDestinatarios.CountAsync(d =>
            d.UsuarioId == yo.Id && !d.Leido && d.Carpeta == CarpetaRecibido.Entrada &&
            d.Mensaje!.Origen == OrigenMensaje.Interno);
        return new NoLeidosDto(total);
    }

    // Enviar (o responder, con respuestaA). El remitente es siempre quien ha iniciado sesión.
    // Si algún destinatario no es una cuenta amaSón activa -> 400 con noAutorizados y no se envía nada.
    [HttpPost("mensajes")]
    public async Task<ActionResult<MensajeDto>> Enviar(NuevoMensajeInternoDto dto)
    {
        var yo = await YoAsync();
        if (yo is null) return SinPermiso();

        var resultado = await correo.EnviarAsync(yo, dto.Para, dto.Asunto, dto.Cuerpo, dto.RespuestaA);
        if (resultado.NoEncontrado)
            return NotFound();
        if (resultado.NoAutorizados.Count > 0)
        {
            var problema = new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [nameof(dto.Para)] = ["Estos destinatarios no son cuentas amaSón activas. Para escribir fuera de la empresa usa el correo externo."]
            })
            { Detail = "No se ha enviado el mensaje: hay destinatarios no autorizados." };
            problema.Extensions["noAutorizados"] = resultado.NoAutorizados;
            return BadRequest(problema);
        }
        if (resultado.Problema is not null)
            return this.Invalido(nameof(dto.Para), resultado.Problema);

        var mensaje = resultado.Mensaje!;
        return CreatedAtAction(nameof(Leer), new { id = mensaje.Id }, MensajeDto.Desde(mensaje, yo.Id));
    }

    // Abrir un mensaje. Si lo ha recibido, queda marcado como leído.
    [HttpGet("mensajes/{id:int}")]
    public async Task<ActionResult<MensajeDto>> Leer(int id)
    {
        var yo = await YoAsync();
        if (yo is null) return SinPermiso();

        var mensaje = await CorreoInterno.ConDetalles(correo.Visibles(yo.Id)).FirstOrDefaultAsync(m => m.Id == id);
        if (mensaje is null) return NotFound(); // no existe o no es suyo: la misma respuesta

        var mio = mensaje.Destinatarios.FirstOrDefault(d => d.UsuarioId == yo.Id);
        if (mio is { Leido: false })
        {
            mio.Leido = true;
            await db.SaveChangesAsync();
        }
        return MensajeDto.Desde(mensaje, yo.Id);
    }

    // La conversación entera, con los mensajes en los que participa.
    [HttpGet("mensajes/{id:int}/hilo")]
    public async Task<ActionResult<List<MensajeDto>>> Hilo(int id)
    {
        var yo = await YoAsync();
        if (yo is null) return SinPermiso();

        var hilo = await correo.HiloAsync(id, yo.Id);
        if (hilo.Count == 0) return NotFound();
        return hilo.Select(m => MensajeDto.Desde(m, yo.Id)).ToList();
    }

    [HttpPost("mensajes/{id:int}/no-leido")]
    public Task<IActionResult> MarcarNoLeido(int id) =>
        CambiarAsync(id, recibido: d => d.Leido = false, enviado: null);

    [HttpPost("mensajes/{id:int}/archivar")]
    public Task<IActionResult> Archivar(int id) => CambiarAsync(id,
        recibido: d => d.Carpeta = CarpetaRecibido.Archivados,
        enviado: m => m.CarpetaRemitente = CarpetaEnviado.Archivados);

    // Eliminar: va a la papelera de quien lo elimina. Los demás lo siguen viendo
    // (el mensaje es de todos los que participan).
    [HttpDelete("mensajes/{id:int}")]
    public Task<IActionResult> Eliminar(int id) => CambiarAsync(id,
        recibido: d => d.Carpeta = CarpetaRecibido.Papelera,
        enviado: m => m.CarpetaRemitente = CarpetaEnviado.Papelera);

    // Sacar de archivados o de la papelera: vuelve a entrada / enviados.
    [HttpPost("mensajes/{id:int}/restaurar")]
    public Task<IActionResult> Restaurar(int id) => CambiarAsync(id,
        recibido: d => d.Carpeta = CarpetaRecibido.Entrada,
        enviado: m => m.CarpetaRemitente = CarpetaEnviado.Enviados);

    // Aplica el cambio a lo que es del usuario: su fila de destinatario y/o su carpeta de remitente.
    private async Task<IActionResult> CambiarAsync(int id, Action<MensajeDestinatario> recibido, Action<Mensaje>? enviado)
    {
        var yo = await YoAsync();
        if (yo is null) return SinPermiso();

        var mensaje = await correo.Visibles(yo.Id).Include(m => m.Destinatarios).FirstOrDefaultAsync(m => m.Id == id);
        if (mensaje is null) return NotFound();

        foreach (var mio in mensaje.Destinatarios.Where(d => d.UsuarioId == yo.Id))
            recibido(mio);
        if (mensaje.RemitenteId == yo.Id && enviado is not null)
            enviado(mensaje);

        await db.SaveChangesAsync();
        return NoContent();
    }

    private async Task<ActionResult<PaginaDto<MensajeResumenDto>>> PaginarAsync(IQueryable<Mensaje> consulta, int yoId, int pagina, int tamano)
    {
        var total = await consulta.CountAsync();
        var mensajes = await CorreoInterno.ConDetalles(consulta)
            .OrderByDescending(m => m.Fecha).ThenByDescending(m => m.Id)
            .Skip((pagina - 1) * tamano).Take(tamano)
            .AsNoTracking().ToListAsync();
        return new PaginaDto<MensajeResumenDto>(total, pagina, tamano,
            mensajes.Select(m => MensajeResumenDto.Desde(m, yoId)).ToList());
    }

    private ActionResult? PaginaNoValida(int pagina, int tamano) =>
        pagina < 1 ? this.Invalido(nameof(pagina), "La página empieza en 1.")
        : tamano is < 1 or > TamanoMaximoPagina ? this.Invalido(nameof(tamano), $"El tamaño de página va de 1 a {TamanoMaximoPagina}.")
        : null;

    private async Task<Usuario?> YoAsync()
    {
        var id = ClaimsUsuario.IdUsuario(User);
        var yo = id is null ? null : await db.Usuarios.FindAsync(id.Value);
        return CorreoInterno.PuedeUsarlo(yo) ? yo : null;
    }

    private ObjectResult SinPermiso() => Problem(
        statusCode: StatusCodes.Status403Forbidden,
        title: "Sin permiso",
        detail: "El correo interno es solo para las cuentas amaSón.");
}

public record NuevoMensajeInternoDto(
    [Required, MinLength(1)] List<string> Para,
    [Required, StringLength(200, MinimumLength = 1)] string Asunto,
    [StringLength(20_000)] string? Cuerpo,
    int? RespuestaA);

public record PaginaDto<T>(int Total, int Pagina, int Tamano, List<T> Elementos);

public record NoLeidosDto(int Total);

// Remitente y destinatarios con lo justo para mostrarlos.
public record MensajeResumenDto(
    int Id,
    PersonaDto? De,
    List<PersonaDto> Para,
    string Asunto,
    string Extracto,     // el principio del cuerpo, para la lista
    DateTime Fecha,
    bool? Leido,         // solo si lo ha recibido
    int? RespuestaAId)
{
    public const int LargoExtracto = 120;

    public static MensajeResumenDto Desde(Mensaje m, int yoId) => new(
        m.Id, PersonaDto.Desde(m.Remitente), DestinatariosDe(m), m.Asunto,
        m.Cuerpo.Length <= LargoExtracto ? m.Cuerpo : m.Cuerpo[..LargoExtracto] + "…",
        m.Fecha, m.Destinatarios.FirstOrDefault(d => d.UsuarioId == yoId)?.Leido, m.RespuestaAId);

    public static List<PersonaDto> DestinatariosDe(Mensaje m) =>
        m.Destinatarios.Where(d => d.Usuario is not null).Select(d => PersonaDto.Desde(d.Usuario)!).ToList();
}

public record MensajeDto(
    int Id,
    PersonaDto? De,
    List<PersonaDto> Para,
    string Asunto,
    string Cuerpo,
    DateTime Fecha,
    bool? Leido,
    int? RespuestaAId,
    bool EnviadoPorMi)
{
    public static MensajeDto Desde(Mensaje m, int yoId) => new(
        m.Id, PersonaDto.Desde(m.Remitente), MensajeResumenDto.DestinatariosDe(m), m.Asunto, m.Cuerpo, m.Fecha,
        m.Destinatarios.FirstOrDefault(d => d.UsuarioId == yoId)?.Leido, m.RespuestaAId, m.RemitenteId == yoId);
}
