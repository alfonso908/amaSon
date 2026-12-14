using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Solicitudes;

public sealed record SolicitudVista(
    int Id, string Etiqueta, string Asunto, string Mensaje, DateTime Fecha, string Estado, string? Respuesta, DateTime? FechaRespuesta);

public sealed record PeticionSolicitud(string? Etiqueta, string? Asunto, string? Mensaje);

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
}
