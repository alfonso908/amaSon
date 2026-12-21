using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace AmaSon.Api.Controllers;

public record DatosBase(string Nombre, string Direccion, string Ciudad, string CodigoPostal, bool Activo = true);
public record DatosVehiculo(string Matricula, string Tipo, decimal CapacidadKg, int IdAlmacen, bool Baja = false);
public record DatosServicio(string Nombre);

[ApiController, Route("api/logistica")]
public class FlotaController(AmasonContext bd) : ControllerBase
{
    private async Task Guardar(CancellationToken ct)
    {
        try { await bd.SaveChangesAsync(ct); }
        catch (DbUpdateException e) when (e.InnerException is MySqlException { Number: 1062 })
        { throw new ExcepcionNegocio(409, "Ya existe ese nombre o matrícula."); }
        catch (DbUpdateException e) when (e.InnerException is MySqlException { Number: 1451 or 1452 })
        { throw new ExcepcionNegocio(409, "Hay registros asociados. Utiliza la baja para conservar el historial."); }
    }

    [HttpGet("almacenes"), Permiso("vehiculos")]
    public Task<List<Almacen>> Bases(CancellationToken ct) =>
        bd.Almacen.AsNoTracking().OrderBy(a => a.Nombre).ToListAsync(ct);

    [HttpPost("almacenes"), Permiso("vehiculos", NivelPermiso.Editar), Accion("crear_base", "almacen")]
    public Task<int> CrearBase(DatosBase p, CancellationToken ct) => Base(null, p, ct);

    [HttpPut("almacenes/{id:int}"), Permiso("vehiculos", NivelPermiso.Editar), Accion("editar_base", "almacen")]
    public Task<int> EditarBase(int id, DatosBase p, CancellationToken ct) => Base(id, p, ct);

    private async Task<int> Base(int? id, DatosBase p, CancellationToken ct)
    {
        if (p.Nombre.Trim().Length is 0 or > 100 || p.Direccion.Trim().Length is 0 or > 255 ||
            p.Ciudad.Trim().Length is 0 or > 100 || p.CodigoPostal.Length != 5 || !p.CodigoPostal.All(char.IsAsciiDigit))
            throw new ExcepcionNegocio(400, "Completa la dirección y el código postal de cinco cifras.");
        var a = id == null ? bd.Almacen.Add(new Almacen()).Entity :
            await bd.Almacen.FindAsync([id], ct) ?? throw new ExcepcionNegocio(404, "Base inexistente.");
        a.Nombre = p.Nombre.Trim();
        a.Direccion = p.Direccion.Trim();
        a.Ciudad = p.Ciudad.Trim();
        a.CodigoPostal = p.CodigoPostal;
        a.Activo = p.Activo;
        await Guardar(ct);
        return a.IdAlmacen;
    }

    [HttpDelete("almacenes/{id:int}"), Permiso("vehiculos", NivelPermiso.Total), Accion("eliminar_base", "almacen")]
    public async Task BorrarBase(int id, CancellationToken ct)
    {
        bd.Remove(await bd.Almacen.FindAsync([id], ct) ?? throw new ExcepcionNegocio(404, "Base inexistente."));
        await Guardar(ct);
    }

    [HttpGet("vehiculos"), Permiso("vehiculos")]
    public Task<List<Vehiculo>> Vehiculos(CancellationToken ct) =>
        bd.Vehiculo.AsNoTracking().OrderBy(v => v.Matricula).ToListAsync(ct);

    [HttpPost("vehiculos"), Permiso("vehiculos", NivelPermiso.Editar), Accion("crear_vehiculo", "vehiculo")]
    public Task<int> CrearVehiculo(DatosVehiculo p, CancellationToken ct) => Vehiculo(null, p, ct);

    [HttpPut("vehiculos/{id:int}"), Permiso("vehiculos", NivelPermiso.Editar), Accion("editar_vehiculo", "vehiculo")]
    public Task<int> EditarVehiculo(int id, DatosVehiculo p, CancellationToken ct) => Vehiculo(id, p, ct);

    private async Task<int> Vehiculo(int? id, DatosVehiculo p, CancellationToken ct)
    {
        var matricula = p.Matricula.Trim().Replace(" ", "").Replace("-", "").ToUpperInvariant();
        if (matricula.Length is 0 or > 10 || !matricula.All(char.IsAsciiLetterOrDigit) ||
            p.Tipo is not ("furgoneta" or "moto" or "camion") || p.CapacidadKg is < 0.01m or > 999999.99m)
            throw new ExcepcionNegocio(400, "Revisa matrícula, capacidad y tipo (furgoneta, moto o camión).");
        var v = id == null ? bd.Vehiculo.Add(new Vehiculo { Estado = "disponible" }).Entity :
            await bd.Vehiculo.FindAsync([id], ct) ?? throw new ExcepcionNegocio(404, "Vehículo inexistente.");
        if (!await bd.Almacen.AnyAsync(a => a.IdAlmacen == p.IdAlmacen && a.Activo == true, ct)
            && !(p.Baja && v.IdAlmacen == p.IdAlmacen))
            throw new ExcepcionNegocio(400, "Elige una base activa.");
        if (v.Estado is "en_ruta" or "taller" || (id != null && (p.Baja || p.CapacidadKg < v.CapacidadKg)
            && await bd.Ruta.AnyAsync(r => r.IdVehiculo == id && (r.Estado == "planificada" || r.Estado == "en_curso"), ct)))
            throw new ExcepcionNegocio(409, "Reasigna la ruta o termina el mantenimiento antes de hacer el cambio.");
        v.Matricula = matricula;
        v.Tipo = p.Tipo;
        v.CapacidadKg = p.CapacidadKg;
        v.IdAlmacen = p.IdAlmacen;
        v.Estado = p.Baja ? "baja" : "disponible";
        await Guardar(ct);
        return v.IdVehiculo;
    }

    [HttpDelete("vehiculos/{id:int}"), Permiso("vehiculos", NivelPermiso.Total), Accion("eliminar_vehiculo", "vehiculo")]
    public async Task BorrarVehiculo(int id, CancellationToken ct)
    {
        bd.Remove(await bd.Vehiculo.FindAsync([id], ct) ?? throw new ExcepcionNegocio(404, "Vehículo inexistente."));
        await Guardar(ct);
    }

    [HttpGet("puntos/{id:int}/servicios"), Permiso("puntos")]
    public Task<List<Servicio>> Servicios(int id, CancellationToken ct) =>
        bd.Set<Servicio>().Where(s => s.IdPunto == id).OrderBy(s => s.Codigo).ToListAsync(ct);

    private static string Nombre(DatosServicio p) => p.Nombre.Trim().Length is > 0 and <= 100
        ? p.Nombre.Trim() : throw new ExcepcionNegocio(400, "Escribe un nombre de hasta 100 caracteres.");

    [HttpPost("puntos/{id:int}/servicios"), Permiso("puntos", NivelPermiso.Editar), Accion("crear_servicio", "servicio")]
    public async Task<int> CrearServicio(int id, DatosServicio p, CancellationToken ct)
    {
        var nombre = Nombre(p);
        await using var tx = await bd.Database.BeginTransactionAsync(ct);
        if (!await bd.PuntoColaborador.AnyAsync(x => x.IdUsuario == id && x.Activo == true, ct))
            throw new ExcepcionNegocio(404, "El punto no existe o está de baja.");
        await bd.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO servicio(id_punto,nombre) VALUES ({id},{nombre})", ct);
        var codigo = await bd.Set<Servicio>().Where(s => s.IdPunto == id).MaxAsync(s => s.Codigo, ct);
        await tx.CommitAsync(ct);
        return codigo;
    }

    private async Task<Servicio> Buscar(int id, int codigo, CancellationToken ct) =>
        await bd.Set<Servicio>().FindAsync([id, codigo], ct) ?? throw new ExcepcionNegocio(404, "Servicio inexistente.");

    [HttpPut("puntos/{id:int}/servicios/{codigo:int}"), Permiso("puntos", NivelPermiso.Editar), Accion("editar_servicio", "servicio")]
    public async Task EditarServicio(int id, int codigo, DatosServicio p, CancellationToken ct)
    {
        (await Buscar(id, codigo, ct)).Nombre = Nombre(p);
        await Guardar(ct);
    }

    [HttpDelete("puntos/{id:int}/servicios/{codigo:int}"), Permiso("puntos", NivelPermiso.Total), Accion("eliminar_servicio", "servicio")]
    public async Task BorrarServicio(int id, int codigo, CancellationToken ct)
    {
        bd.Remove(await Buscar(id, codigo, ct));
        await Guardar(ct);
    }
}
