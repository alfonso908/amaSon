using AmaSon.Aplicacion.Comun;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Geo;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Colaboradores;

public sealed record PuntoAlta(
    int Id, string Nombre, string Cif, string Email, string? Telefono, string Direccion, string Ciudad, string CodigoPostal, string? Horario,
    bool Propio, decimal? PorcentajeComision, string Estado, bool Activo, DateTime FechaSolicitud, DateTime? FechaAprobacion, string? AprobadoPor,
    bool EnMapa);

public sealed record PeticionAprobarPunto(decimal? PorcentajeComision);

/// <summary>
/// Logística aprueba o rechaza las solicitudes de los puntos de recogida. Al aprobar, el trigger valida su cuenta y lo
/// propone a la lista de confianza; aquí además se sitúa en el mapa si todavía no tiene coordenadas.
/// </summary>
public sealed class ServicioAltaPuntos(AmasonContext bd, GeocodificadorNominatim geo)
{
    private static readonly string[] Estados = ["pendiente", "aprobada", "rechazada"];

    public async Task<List<PuntoAlta>> ListarAsync(string? estado, CancellationToken ct = default)
    {
        if (estado is not null && !Estados.Contains(estado)) throw new ExcepcionNegocio(400, "El estado no es válido.");
        return await bd.PuntoColaborador.AsNoTracking()
            .Where(p => estado == null || p.Estado == estado)
            .OrderBy(p => p.Estado == "pendiente" ? 0 : 1).ThenByDescending(p => p.FechaSolicitud)
            .Select(p => new PuntoAlta(p.IdUsuario, p.NombreComercial, p.Cif, p.IdUsuarioNavigation.Email ?? "", p.Telefono, p.Direccion, p.Ciudad,
                p.CodigoPostal, p.Horario, p.Propio, p.PorcentajeComision, p.Estado, p.Activo != false, p.FechaSolicitud, p.FechaAprobacion,
                p.AprobadoPorNavigation != null ? p.AprobadoPorNavigation.IdUsuarioNavigation.Nombre + " " + p.AprobadoPorNavigation.IdUsuarioNavigation.Apellidos : null,
                p.Latitud != null && p.Longitud != null))
            .ToListAsync(ct);
    }

    /// <summary>Aprueba un punto pendiente (o uno rechazado que se reconsidera) con su comisión.</summary>
    public async Task AprobarAsync(int id, PeticionAprobarPunto p, int yo, CancellationToken ct = default)
    {
        var punto = await bd.PuntoColaborador.FirstOrDefaultAsync(x => x.IdUsuario == id, ct) ?? throw new ExcepcionNegocio(404, "No existe ese punto.");
        if (punto.Estado == "aprobada") throw new ExcepcionNegocio(409, "Este punto ya está aprobado.");
        if (!punto.Propio && p.PorcentajeComision is not (>= 0 and <= 100))
            throw new ExcepcionNegocio(400, "Escribe la comisión del punto, entre 0 y 100 %.");
        punto.Estado = "aprobada";
        punto.FechaAprobacion = DateTime.Now;
        punto.AprobadoPor = yo;
        punto.PorcentajeComision = punto.Propio ? null : p.PorcentajeComision;
        if (punto.Latitud is null || punto.Longitud is null)
        {
            // Sin coordenadas no sale en el mapa público ni en las rutas; si Nominatim no responde se puede aprobar igual
            var c = await geo.BuscarAsync(punto.Direccion, punto.CodigoPostal, punto.Ciudad, ct);
            punto.Latitud = c?.Latitud;
            punto.Longitud = c?.Longitud;
        }
        await bd.SaveChangesAsync(ct);
    }

    public async Task RechazarAsync(int id, CancellationToken ct = default)
    {
        var punto = await bd.PuntoColaborador.FirstOrDefaultAsync(x => x.IdUsuario == id, ct) ?? throw new ExcepcionNegocio(404, "No existe ese punto.");
        if (punto.Estado != "pendiente") throw new ExcepcionNegocio(409, "Solo se pueden rechazar las solicitudes pendientes.");
        if (await bd.Paquete.AnyAsync(x => x.IdPunto == id && x.Estado != "entregado" && x.Estado != "cancelado" && x.Estado != "devuelto", ct))
            throw new ExcepcionNegocio(409, "Hay paquetes de camino a este punto.");
        punto.Estado = "rechazada";   // aprobado_por y fecha_aprobacion se quedan vacíos: no se ha aprobado
        await bd.SaveChangesAsync(ct);
    }
}
