using System.ComponentModel.DataAnnotations;
using Amason.Api.Auth;
using Amason.Api.Correo;
using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Controllers;

// Lo que comparten el buzón interno (/api/interno) y el externo (/api/externo): bandejas,
// leer, hilos y carpetas. Cada uno dice qué mensajes son visibles y quién puede usarlo;
// TODO pasa por Visibles, así nadie ve ni toca mensajes en los que no participa (IDOR).
// El cuerpo es texto plano: en Angular, mostrarlo siempre como texto (nunca [innerHTML]).
[ApiController]
[Authorize]
public abstract class ControladorBuzon(AmasonDbContext db) : ControllerBase
{
    private const int TamanoMaximoPagina = 100;

    protected AmasonDbContext Db => db;

    // Los mensajes de este buzón en los que participa el usuario
    protected abstract IQueryable<Mensaje> Visibles(int usuarioId);
    protected abstract Task<List<Mensaje>> HiloAsync(int mensajeId, int usuarioId);
    protected abstract bool PuedeUsar(Usuario usuario);
    protected abstract string MotivoSinPermiso { get; }

    // Recibidos. ?carpeta=Entrada (por defecto) | Archivados | Papelera
    [HttpGet("recibidos")]
    public async Task<ActionResult<PaginaDto<MensajeResumenDto>>> Recibidos(
        [FromQuery] CarpetaRecibido carpeta = CarpetaRecibido.Entrada, [FromQuery] int pagina = 1, [FromQuery] int tamano = 20)
    {
        var yo = await YoAsync();
        if (yo is null) return SinPermiso();
        if (PaginaNoValida(pagina, tamano) is { } error) return error;

        var consulta = Visibles(yo.Id)
            .Where(m => m.Destinatarios.Any(d => d.UsuarioId == yo.Id && d.Carpeta == carpeta));
        return await PaginarAsync(consulta, yo.Id, pagina, tamano);
    }

    // Enviados. ?carpeta=Enviados (por defecto) | Archivados | Papelera
    [HttpGet("enviados")]
    public async Task<ActionResult<PaginaDto<MensajeResumenDto>>> Enviados(
        [FromQuery] CarpetaEnviado carpeta = CarpetaEnviado.Enviados, [FromQuery] int pagina = 1, [FromQuery] int tamano = 20)
    {
        var yo = await YoAsync();
        if (yo is null) return SinPermiso();
        if (PaginaNoValida(pagina, tamano) is { } error) return error;

        var consulta = Visibles(yo.Id).Where(m => m.RemitenteId == yo.Id && m.CarpetaRemitente == carpeta);
        return await PaginarAsync(consulta, yo.Id, pagina, tamano);
    }

    // Para el globo de "tienes N mensajes sin leer"
    [HttpGet("no-leidos")]
    public async Task<ActionResult<NoLeidosDto>> NoLeidos()
    {
        var yo = await YoAsync();
        if (yo is null) return SinPermiso();

        var total = await Visibles(yo.Id).SelectMany(m => m.Destinatarios)
            .CountAsync(d => d.UsuarioId == yo.Id && !d.Leido && d.Carpeta == CarpetaRecibido.Entrada);
        return new NoLeidosDto(total);
    }

    // Abrir un mensaje. Si lo ha recibido, queda marcado como leído.
    [HttpGet("mensajes/{id:int}")]
    public async Task<ActionResult<MensajeDto>> Leer(int id)
    {
        var yo = await YoAsync();
        if (yo is null) return SinPermiso();

        var mensaje = await Buzon.ConDetalles(Visibles(yo.Id)).FirstOrDefaultAsync(m => m.Id == id);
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

        var hilo = await HiloAsync(id, yo.Id);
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

    // Respuesta a un envío (interno o externo)
    protected async Task<ActionResult<MensajeDto>> RespuestaEnvioAsync(ResultadoEnvio resultado, Usuario yo, string motivoNoAutorizados)
    {
        if (resultado.NoEncontrado)
            return NotFound();
        if (resultado.FalloServidor)
            return Problem(statusCode: StatusCodes.Status502BadGateway, title: "No se ha podido enviar", detail: resultado.Problema);
        if (resultado.NoAutorizados.Count > 0)
        {
            var problema = new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                [nameof(NuevoMensajeDto.Para)] = [motivoNoAutorizados]
            })
            { Detail = "No se ha enviado el mensaje: hay destinatarios no autorizados." };
            problema.Extensions["noAutorizados"] = resultado.NoAutorizados;
            return BadRequest(problema);
        }
        if (resultado.Problema is not null)
            return this.Invalido(nameof(NuevoMensajeDto.Para), resultado.Problema);

        var mensaje = await Buzon.ConDetalles(db.Mensajes).AsNoTracking().FirstAsync(m => m.Id == resultado.Mensaje!.Id);
        return CreatedAtAction(nameof(Leer), new { id = mensaje.Id }, MensajeDto.Desde(mensaje, yo.Id));
    }

    // Aplica el cambio a lo que es del usuario: su fila de destinatario y/o su carpeta de remitente.
    private async Task<IActionResult> CambiarAsync(int id, Action<MensajeDestinatario> recibido, Action<Mensaje>? enviado)
    {
        var yo = await YoAsync();
        if (yo is null) return SinPermiso();

        var mensaje = await Visibles(yo.Id).Include(m => m.Destinatarios).FirstOrDefaultAsync(m => m.Id == id);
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
        var mensajes = await Buzon.ConDetalles(consulta)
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

    // El usuario autenticado, si puede usar este buzón (si no, null -> 403)
    protected async Task<Usuario?> YoAsync()
    {
        var id = ClaimsUsuario.IdUsuario(User);
        var yo = id is null ? null : await db.Usuarios.FindAsync(id.Value);
        return yo is not null && PuedeUsar(yo) ? yo : null;
    }

    protected ObjectResult SinPermiso() => Problem(
        statusCode: StatusCodes.Status403Forbidden,
        title: "Sin permiso",
        detail: MotivoSinPermiso);
}

public record NuevoMensajeDto(
    [Required, MinLength(1)] List<string> Para,
    [Required, StringLength(200, MinimumLength = 1)] string Asunto,
    [StringLength(20_000)] string? Cuerpo,
    int? RespuestaA);

public record PaginaDto<T>(int Total, int Pagina, int Tamano, List<T> Elementos);

public record NoLeidosDto(int Total);

// Quien escribe o recibe: un empleado (con Id) o alguien de fuera (Externo = true, sin Id).
public record ParticipanteDto(int? Id, string Nombre, string Email, bool Externo)
{
    public static ParticipanteDto Empleado(Usuario u) => new(u.Id, u.Nombre, u.Email ?? "", false);

    public static ParticipanteDto DeFuera(string email, string? nombre) =>
        new(null, string.IsNullOrWhiteSpace(nombre) ? email : nombre, email, true);

    public static ParticipanteDto? Remitente(Mensaje m) =>
        m.Remitente is not null ? Empleado(m.Remitente)
        : m.ContactoExterno is not null ? DeFuera(m.EmailExterno ?? m.ContactoExterno.Email, m.ContactoExterno.Nombre)
        : null;

    public static List<ParticipanteDto> Destinatarios(Mensaje m) => m.Destinatarios
        .Select(d => d.Usuario is not null ? Empleado(d.Usuario)
            : d.ContactoExterno is not null ? DeFuera(d.DireccionEnvio ?? d.ContactoExterno.Email, d.ContactoExterno.Nombre)
            : null)
        .OfType<ParticipanteDto>()
        .ToList();
}

public record MensajeResumenDto(
    int Id,
    ParticipanteDto? De,
    List<ParticipanteDto> Para,
    string Asunto,
    string Extracto,     // el principio del cuerpo, para la lista
    DateTime Fecha,
    bool? Leido,         // solo si lo ha recibido
    int? RespuestaAId)
{
    public const int LargoExtracto = 120;

    public static MensajeResumenDto Desde(Mensaje m, int yoId) => new(
        m.Id, ParticipanteDto.Remitente(m), ParticipanteDto.Destinatarios(m), m.Asunto,
        Extraer(m.Cuerpo), m.Fecha, m.Destinatarios.FirstOrDefault(d => d.UsuarioId == yoId)?.Leido, m.RespuestaAId);

    public static string Extraer(string cuerpo) =>
        cuerpo.Length <= LargoExtracto ? cuerpo : cuerpo[..LargoExtracto] + "…";
}

public record MensajeDto(
    int Id,
    ParticipanteDto? De,
    List<ParticipanteDto> Para,
    string Asunto,
    string Cuerpo,
    DateTime Fecha,
    bool? Leido,
    int? RespuestaAId,
    bool EnviadoPorMi)
{
    public static MensajeDto Desde(Mensaje m, int yoId) => new(
        m.Id, ParticipanteDto.Remitente(m), ParticipanteDto.Destinatarios(m), m.Asunto, m.Cuerpo, m.Fecha,
        m.Destinatarios.FirstOrDefault(d => d.UsuarioId == yoId)?.Leido, m.RespuestaAId, m.RemitenteId == yoId);
}
