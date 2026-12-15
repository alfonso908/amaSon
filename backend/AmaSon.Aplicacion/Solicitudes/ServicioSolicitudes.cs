using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Solicitudes;

public sealed record SolicitudVista(
    int Id, string Etiqueta, string Asunto, string Mensaje, DateTime Fecha, string Estado, string? Respuesta, DateTime? FechaRespuesta);

public sealed record PeticionSolicitud(string? Etiqueta, string? Asunto, string? Mensaje);

public sealed record SolicitudBandeja(
    int Id, string Etiqueta, string Asunto, string Mensaje, DateTime Fecha, string Estado, string? Respuesta, DateTime? FechaRespuesta,
    string De, string Rol, string? RespondidoPor);

public sealed record PeticionRespuesta(string? Respuesta);

/// <summary>Peticiones a administración de cualquier usuario con sesión (un repartidor, un punto, una empresa). Cada uno ve solo las suyas.</summary>
public sealed class ServicioSolicitudes(AmasonContext bd)
{
    private static readonly string[] Etiquetas = ["presupuesto", "cambio_datos", "incidencia", "otro"];

    public Task<List<SolicitudVista>> MiasAsync(int yo, CancellationToken ct = default) =>
        bd.Solicitud.AsNoTracking().Where(s => s.IdUsuario == yo).OrderByDescending(s => s.Fecha).Take(100)
            .Select(s => new SolicitudVista(s.IdSolicitud, s.Etiqueta, s.Asunto, s.Mensaje, s.Fecha, s.Estado, s.Respuesta, s.FechaRespuesta))
            .ToListAsync(ct);

    public async Task<int> CrearAsync(int yo, PeticionSolicitud p, CancellationToken ct = default)
    {
        var etiqueta = p.Etiqueta ?? "otro";
        if (!Etiquetas.Contains(etiqueta)) throw new ExcepcionNegocio(400, "Elige de qué trata.");
        var asunto = Validaciones.Limpio(p.Asunto) ?? throw new ExcepcionNegocio(400, "Escribe un asunto.");
        var mensaje = Validaciones.Limpio(p.Mensaje) ?? throw new ExcepcionNegocio(400, "Escribe el mensaje.");
        if (asunto.Length > 200) throw new ExcepcionNegocio(400, "El asunto puede tener como mucho 200 caracteres.");
        if (mensaje.Length > 5000) throw new ExcepcionNegocio(400, "El mensaje puede tener como mucho 5.000 caracteres.");
        var s = new Solicitud { IdUsuario = yo, Etiqueta = etiqueta, Asunto = asunto, Mensaje = mensaje, Fecha = DateTime.Now, Estado = "enviada" };
        bd.Solicitud.Add(s);
        await bd.SaveChangesAsync(ct);
        return s.IdSolicitud;
    }

    // Bandeja de la oficina (permiso de solicitudes)

    public Task<List<SolicitudBandeja>> BandejaAsync(string? etiqueta, string? estado, CancellationToken ct = default)
    {
        var q = bd.Solicitud.AsNoTracking();
        if (!string.IsNullOrEmpty(etiqueta)) q = q.Where(s => s.Etiqueta == etiqueta);
        if (!string.IsNullOrEmpty(estado)) q = q.Where(s => s.Estado == estado);
        return q.OrderBy(s => s.Estado == "respondida").ThenByDescending(s => s.Fecha).Take(200)
            .Select(s => new SolicitudBandeja(s.IdSolicitud, s.Etiqueta, s.Asunto, s.Mensaje, s.Fecha, s.Estado, s.Respuesta, s.FechaRespuesta,
                (s.IdUsuarioNavigation.Nombre + " " + (s.IdUsuarioNavigation.Apellidos ?? "")).Trim(), s.IdUsuarioNavigation.IdRolNavigation.Nombre,
                s.RespondidoPorNavigation == null ? null : s.RespondidoPorNavigation.IdUsuarioNavigation.Nombre))
            .ToListAsync(ct);
    }

    public async Task EnCursoAsync(int id, CancellationToken ct = default)
    {
        var s = await bd.Solicitud.FindAsync([id], ct) ?? throw new ExcepcionNegocio(404, "No existe esa solicitud.");
        if (s.Estado != "enviada") throw new ExcepcionNegocio(409, "Solo se puede poner en curso una solicitud recién enviada.");
        s.Estado = "en_curso";
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Al pasar a respondida, el trigger pone la fecha y avisa a quien la envió.</summary>
    public async Task ResponderAsync(int yo, int id, PeticionRespuesta p, CancellationToken ct = default)
    {
        var respuesta = Validaciones.Limpio(p.Respuesta) ?? throw new ExcepcionNegocio(400, "Escribe la respuesta.");
        if (respuesta.Length > 5000) throw new ExcepcionNegocio(400, "La respuesta puede tener como mucho 5.000 caracteres.");
        if (!await bd.Empleado.AnyAsync(e => e.IdUsuario == yo, ct)) throw new ExcepcionNegocio(403, "Solo un empleado puede responder.");
        var s = await bd.Solicitud.FindAsync([id], ct) ?? throw new ExcepcionNegocio(404, "No existe esa solicitud.");
        if (s.Estado == "respondida") throw new ExcepcionNegocio(409, "Esa solicitud ya está respondida.");
        s.Estado = "respondida";
        s.Respuesta = respuesta;
        s.RespondidoPor = yo;
        await bd.SaveChangesAsync(ct);
    }
}
