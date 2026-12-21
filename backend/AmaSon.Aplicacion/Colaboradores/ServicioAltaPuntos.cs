using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Geo;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Colaboradores;

public sealed record PuntoAlta(
    int Id, string Nombre, string Cif, string Email, string? Telefono, string Direccion, string Ciudad, string CodigoPostal, string? Horario,
    bool Propio, decimal? PorcentajeComision, string Estado, bool Activo, DateTime FechaSolicitud, DateTime? FechaAprobacion, string? AprobadoPor,
    bool EnMapa, List<Servicio> Servicios, int Entregados, int Recogidos);

public sealed record PeticionAprobarPunto(decimal? PorcentajeComision);

/// <summary>Datos del punto que logística puede corregir. La comisión solo cuenta en los puntos aprobados que no son propios.</summary>
public sealed record PeticionEditarPunto(
    string NombreComercial, string? Telefono, string Direccion, string Ciudad, string CodigoPostal, string? Horario, decimal? PorcentajeComision);

/// <summary>Si el punto queda en el mapa después de editarlo.</summary>
public sealed record RespuestaEditarPunto(bool EnMapa);

/// <summary>
/// Logística aprueba o rechaza las solicitudes de los puntos de recogida. Al aprobar, el trigger valida su cuenta y lo
/// propone a la lista de confianza; aquí además se sitúa en el mapa si todavía no tiene coordenadas.
/// </summary>
public sealed class ServicioAltaPuntos(AmasonContext bd, GeocodificadorNominatim geo)
{
    public async Task BajaAsync(int id, CancellationToken ct)
    {
        var punto = await bd.PuntoColaborador.FindAsync([id], ct) ?? throw new ExcepcionNegocio(404, "Punto inexistente.");
        if (await bd.Paquete.AnyAsync(p => p.IdPunto == id, ct) || await bd.Devolucion.AnyAsync(d => d.IdPunto == id, ct)
            || await bd.Set<Servicio>().AnyAsync(s => s.IdPunto == id, ct))
            throw new ExcepcionNegocio(409, "El punto tiene paquetes, devoluciones o servicios asociados.");
        if (punto.Estado != "aprobada") throw new ExcepcionNegocio(409, "Solo se puede dar de baja un punto aprobado.");
        punto.Activo = false;
        await bd.SaveChangesAsync(ct);
    }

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
                p.Latitud != null && p.Longitud != null,
                bd.Set<Servicio>().Where(s => s.IdPunto == p.IdUsuario).OrderBy(s => s.Codigo).ToList(),
                bd.Paquete.Count(x => x.IdPunto == p.IdUsuario && (x.Estado == "en_punto_recogida" || x.EntregadoEn == "punto_recogida")),
                bd.Paquete.Count(x => x.IdPunto == p.IdUsuario && x.Estado == "entregado" && x.EntregadoEn == "punto_recogida")))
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

    /// <summary>
    /// Corrige los datos de un punto. Si cambia la dirección (o aún no estaba en el mapa) se vuelve a situar:
    /// sin coordenadas no sale en el mapa público ni en las rutas. Devuelve si queda en el mapa.
    /// </summary>
    public async Task<bool> EditarAsync(int id, PeticionEditarPunto p, CancellationToken ct = default)
    {
        var punto = await bd.PuntoColaborador.Include(x => x.IdUsuarioNavigation).FirstOrDefaultAsync(x => x.IdUsuario == id, ct)
            ?? throw new ExcepcionNegocio(404, "No existe ese punto.");
        var nombre = Obligatorio(p.NombreComercial, "el nombre del local", 150);
        var telefono = Validaciones.TelefonoLimpio(p.Telefono) ?? throw new ExcepcionNegocio(400, "Falta un teléfono de contacto.");
        var horario = Obligatorio(p.Horario, "el horario de apertura", 100);
        var direccion = Obligatorio(p.Direccion, "la dirección", 255);
        var ciudad = Obligatorio(p.Ciudad, "la ciudad", 100);
        if (!Validaciones.EsCodigoPostal(p.CodigoPostal))
            throw new ExcepcionNegocio(400, "El código postal no es válido: son 5 cifras, por ejemplo 28013.");
        var codigoPostal = p.CodigoPostal.Trim();
        if (punto.Estado == "aprobada" && !punto.Propio)
        {
            if (p.PorcentajeComision is not (>= 0 and <= 100))
                throw new ExcepcionNegocio(400, "Escribe la comisión del punto, entre 0 y 100 %.");
            punto.PorcentajeComision = p.PorcentajeComision;
        }

        var otraDireccion = direccion != punto.Direccion || ciudad != punto.Ciudad || codigoPostal != punto.CodigoPostal;
        punto.NombreComercial = nombre;
        punto.Telefono = telefono;
        punto.Horario = horario;
        punto.Direccion = direccion;
        punto.Ciudad = ciudad;
        punto.CodigoPostal = codigoPostal;
        // La cuenta del punto lleva el mismo nombre y teléfono que el local
        punto.IdUsuarioNavigation.Nombre = nombre;
        punto.IdUsuarioNavigation.Telefono = telefono;
        if (otraDireccion || punto.Latitud is null || punto.Longitud is null)
        {
            // Si Nominatim no la encuentra, el punto se guarda igual, pero fuera del mapa hasta que se corrija
            var c = await geo.BuscarAsync(direccion, codigoPostal, ciudad, ct);
            punto.Latitud = c?.Latitud;
            punto.Longitud = c?.Longitud;
        }
        await bd.SaveChangesAsync(ct);
        return punto.Latitud is not null && punto.Longitud is not null;
    }

    private static string Obligatorio(string? valor, string que, int maximo)
    {
        var v = Validaciones.Limpio(valor) ?? throw new ExcepcionNegocio(400, $"Falta {que}.");
        if (v.Length > maximo)
            throw new ExcepcionNegocio(400, $"{char.ToUpper(que[0])}{que[1..]} no puede tener más de {maximo} caracteres.");
        return v;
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
