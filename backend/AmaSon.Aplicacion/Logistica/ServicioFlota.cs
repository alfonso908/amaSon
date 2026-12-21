using System.Text.RegularExpressions;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Geo;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Logistica;

public sealed record BaseFlota(int Id, string Nombre, string Direccion, string Ciudad, string CodigoPostal, bool Activa, bool EnMapa, int Vehiculos, int Rutas);

public sealed record VehiculoFlota(
    int Id, string Matricula, string Tipo, decimal CapacidadKg, int Kilometros, string Estado, int? IdBase, string? Base, int Rutas, DateOnly? ProximaRuta);

public sealed record Flota(List<BaseFlota> Bases, List<VehiculoFlota> Vehiculos);

public sealed record PeticionBase(string? Nombre, string? Direccion, string? Ciudad, string? CodigoPostal, bool Activa = true);

/// <param name="DeBaja">Un vehículo de baja no se puede poner en rutas nuevas.</param>
public sealed record PeticionVehiculo(string? Matricula, string? Tipo, decimal? CapacidadKg, int? Kilometros, int? IdBase, bool DeBaja = false);

/// <summary>Bases (almacenes) y vehículos: altas, cambios y bajas. A cada ruta se le pone el vehículo en el planificador.</summary>
public sealed partial class ServicioFlota(AmasonContext bd, GeocodificadorNominatim geo)
{
    /// <summary>Los que se pueden dar de alta. La moto y el camión que ya había siguen como están.</summary>
    public static readonly string[] Tipos = ["furgoneta", "monovolumen"];

    [GeneratedRegex("^[0-9]{4}[BCDFGHJKLMNPRSTVWXYZ]{3}$")]
    private static partial Regex Matricula();

    public async Task<Flota> ListarAsync(CancellationToken ct = default)
    {
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        return new Flota(
            await bd.Almacen.AsNoTracking().OrderBy(a => a.Nombre)
                .Select(a => new BaseFlota(a.IdAlmacen, a.Nombre, a.Direccion, a.Ciudad, a.CodigoPostal, a.Activo != false,
                    a.Latitud != null && a.Longitud != null, a.Vehiculo.Count, a.Ruta.Count)).ToListAsync(ct),
            await bd.Vehiculo.AsNoTracking().OrderBy(v => v.Matricula)
                .Select(v => new VehiculoFlota(v.IdVehiculo, v.Matricula, v.Tipo, v.CapacidadKg, v.Kilometros, v.Estado, v.IdAlmacen,
                    v.IdAlmacenNavigation!.Nombre, v.Ruta.Count, v.Ruta.Where(r => r.Fecha >= hoy && r.Estado != "finalizada").Min(r => (DateOnly?)r.Fecha)))
                .ToListAsync(ct));
    }

    /// <summary>Crea la base (sin id) o la cambia. Si la dirección no se encuentra en el mapa, se guarda igual.</summary>
    public async Task<int> GuardarBaseAsync(int? id, PeticionBase p, CancellationToken ct = default)
    {
        var nombre = ServicioFichas.Texto(p.Nombre, 100, "el nombre de la base", obligatorio: true)!;
        var direccion = ServicioFichas.Texto(p.Direccion, 255, "la dirección", obligatorio: true)!;
        var ciudad = ServicioFichas.Texto(p.Ciudad, 100, "la ciudad", obligatorio: true)!;
        if (!Validaciones.EsCodigoPostal(p.CodigoPostal)) throw new ExcepcionNegocio(400, "El código postal no es válido: son 5 cifras, por ejemplo 28013.");
        var cp = p.CodigoPostal!.Trim();
        if (await bd.Almacen.AnyAsync(a => a.Nombre == nombre && a.IdAlmacen != id, ct)) throw new ExcepcionNegocio(409, "Ya hay una base con ese nombre.");

        var b = id is null ? bd.Almacen.Add(new Almacen()).Entity : await BaseAsync(id.Value, ct);
        if (id is not null && !p.Activa && b.Activo != false) await QuedaOtraActivaAsync(b.IdAlmacen, ct);
        if (b.Latitud is null || b.Longitud is null || b.Direccion != direccion || b.Ciudad != ciudad || b.CodigoPostal != cp)
        {
            var c = await geo.BuscarAsync(direccion, cp, ciudad, ct);
            b.Latitud = c?.Latitud;
            b.Longitud = c?.Longitud;
        }
        (b.Nombre, b.Direccion, b.Ciudad, b.CodigoPostal, b.Activo) = (nombre, direccion, ciudad, cp, p.Activa);
        await bd.SaveChangesAsync(ct);
        return b.IdAlmacen;
    }

    public async Task BorrarBaseAsync(int id, CancellationToken ct = default)
    {
        var b = await BaseAsync(id, ct);
        if (await bd.Vehiculo.AnyAsync(v => v.IdAlmacen == id, ct)) throw new ExcepcionNegocio(409, "Esta base tiene vehículos. Pásalos antes a otra base.");
        if (await bd.Ruta.AnyAsync(r => r.IdAlmacen == id, ct)) throw new ExcepcionNegocio(409, "De esta base han salido rutas y no se puede borrar. Puedes marcarla como inactiva.");
        if (b.Activo != false) await QuedaOtraActivaAsync(id, ct);
        bd.Almacen.Remove(b);
        await bd.SaveChangesAsync(ct);
    }

    public async Task<int> GuardarVehiculoAsync(int? id, PeticionVehiculo p, CancellationToken ct = default)
    {
        var v = id is null ? new Vehiculo { Estado = "disponible" } : await VehiculoAsync(id.Value, ct);
        var matricula = Regex.Replace(p.Matricula ?? "", @"[\s-]", "").ToUpperInvariant();
        if (matricula != v.Matricula && !Matricula().IsMatch(matricula)) throw new ExcepcionNegocio(400, "La matrícula no es válida: son 4 números y 3 consonantes, por ejemplo 1234BCD.");
        if (p.Tipo is null || (p.Tipo != v.Tipo && !Tipos.Contains(p.Tipo))) throw new ExcepcionNegocio(400, "El tipo tiene que ser furgoneta o monovolumen.");
        if (p.CapacidadKg is not (> 0 and <= 10000)) throw new ExcepcionNegocio(400, "Escribe la carga máxima en kg, entre 1 y 10.000.");
        if (p.Kilometros is not (>= 0 and <= 2_000_000)) throw new ExcepcionNegocio(400, "Escribe los kilómetros, sin decimales.");
        if (p.IdBase is null || (p.IdBase != v.IdAlmacen && !await bd.Almacen.AnyAsync(a => a.IdAlmacen == p.IdBase && a.Activo != false, ct)))
            throw new ExcepcionNegocio(400, "Elige la base del vehículo.");
        if (await bd.Vehiculo.AnyAsync(x => x.Matricula == matricula && x.IdVehiculo != id, ct)) throw new ExcepcionNegocio(409, "Ya hay un vehículo con esa matrícula.");

        if (p.DeBaja && v.Estado != "baja")
        {
            if (v.Estado == "taller") throw new ExcepcionNegocio(409, "El vehículo está en el taller: sácalo antes de darlo de baja.");
            if (await bd.Ruta.AnyAsync(r => r.IdVehiculo == id && r.Estado != "finalizada", ct))
                throw new ExcepcionNegocio(409, "El vehículo tiene rutas sin terminar: cámbialo en ellas antes.");
            v.Estado = "baja";
        }
        else if (!p.DeBaja && v.Estado == "baja") v.Estado = "disponible";
        (v.Matricula, v.Tipo, v.CapacidadKg, v.Kilometros, v.IdAlmacen) = (matricula, p.Tipo, p.CapacidadKg.Value, p.Kilometros.Value, p.IdBase);
        if (id is null) bd.Vehiculo.Add(v);
        await bd.SaveChangesAsync(ct);
        return v.IdVehiculo;
    }

    /// <summary>Solo se borra el que no se ha usado nunca: el historial de rutas y taller no se pierde.</summary>
    public async Task BorrarVehiculoAsync(int id, CancellationToken ct = default)
    {
        var v = await VehiculoAsync(id, ct);
        if (await bd.Ruta.AnyAsync(r => r.IdVehiculo == id, ct) || await bd.PosicionVehiculo.AnyAsync(x => x.IdVehiculo == id, ct)
            || await bd.MantenimientoVehiculo.AnyAsync(m => m.IdVehiculo == id, ct))
            throw new ExcepcionNegocio(409, "Este vehículo tiene rutas o entradas en el taller y no se puede borrar. Dalo de baja.");
        bd.Vehiculo.Remove(v);
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Las rutas salen de una base activa: siempre tiene que quedar una.</summary>
    private async Task QuedaOtraActivaAsync(int id, CancellationToken ct)
    {
        if (!await bd.Almacen.AnyAsync(a => a.IdAlmacen != id && a.Activo != false, ct))
            throw new ExcepcionNegocio(409, "Es la única base activa: las rutas necesitan una de la que salir.");
    }

    private async Task<Almacen> BaseAsync(int id, CancellationToken ct) =>
        await bd.Almacen.FirstOrDefaultAsync(a => a.IdAlmacen == id, ct) ?? throw new ExcepcionNegocio(404, "No existe esa base.");

    private async Task<Vehiculo> VehiculoAsync(int id, CancellationToken ct) =>
        await bd.Vehiculo.FirstOrDefaultAsync(v => v.IdVehiculo == id, ct) ?? throw new ExcepcionNegocio(404, "No existe ese vehículo.");
}
