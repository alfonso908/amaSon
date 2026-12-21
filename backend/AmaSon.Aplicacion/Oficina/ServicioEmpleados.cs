using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Oficina;

public sealed record EmpleadoVista(
    int Id, string Nombre, string? Usuario, string? Email, string Rol, string Departamento, string? Puesto,
    bool Activo, bool Bloqueado, bool DebeCambiarPassword, DateTime? UltimoAcceso, int Permisos);

public sealed record PermisoEmpleado(string Codigo, string Modulo, string? Descripcion, string? Nivel, string? Plantilla);

public sealed record EmpleadoFicha(EmpleadoVista Empleado, List<PermisoEmpleado> Permisos, DatosEmpleado Datos);

/// <summary>Datos personales del trabajador que se pueden corregir. La cuenta amaSón y el rol no cambian aquí.</summary>
public sealed record DatosEmpleado(string? Nombre, string? Apellidos, string? Dni, string? Telefono, string? Puesto, string? NombreUsuario);

public sealed record RolOpcion(int Id, string Nombre, string Departamento);

public sealed record PeticionEmpleado(
    string? Nombre, string? Apellidos, string? Dni, string? Telefono, string? Cuenta, string? NombreUsuario,
    string? Password, int? IdRol, string? Puesto, bool CopiarPermisos = true);

public sealed record NivelEmpleado(string Codigo, string? Nivel);

public sealed record NuevaPlantilla(string Nombre);

public sealed record PeticionPermisos(List<NivelEmpleado>? Permisos);

public sealed record PeticionPassword(string? Password);

/// <summary>
/// Trabajadores: alta rápida, estado de su cuenta y permisos. Los permisos reales son los de usuario_permiso;
/// rol_permiso es solo la plantilla que se puede copiar. Nadie cambia sus propios permisos ni desactiva su cuenta.
/// </summary>
public sealed class ServicioEmpleados(AmasonContext bd, IPasswordHasher<Usuario> hasher)
{
    private static readonly int[] RolesNoEmpleado = [6, 7];   // PuntoRecogida y Cliente
    private static readonly string[] Niveles = ["leer", "editar", "total"];

    public async Task<int> CrearPlantillaAsync(int id, NuevaPlantilla p, CancellationToken ct = default)
    {
        var nombre = p.Nombre.Trim();
        if (nombre.Length is 0 or > 50) throw new ExcepcionNegocio(400, "El nombre del rol debe tener entre 1 y 50 caracteres.");
        var empleado = await bd.Empleado.AsNoTracking().SingleOrDefaultAsync(e => e.IdUsuario == id, ct)
            ?? throw new ExcepcionNegocio(404, "No existe ese trabajador.");
        if (await bd.Rol.AnyAsync(r => r.Nombre == nombre, ct)) throw new ExcepcionNegocio(409, "Ya existe ese rol.");
        var rol = new Rol { Nombre = nombre, IdDepartamento = empleado.IdDepartamento };
        foreach (var permiso in await bd.UsuarioPermiso.AsNoTracking().Where(p => p.IdUsuario == id).ToListAsync(ct))
            rol.RolPermiso.Add(new RolPermiso { IdPermiso = permiso.IdPermiso, Nivel = permiso.Nivel });
        bd.Rol.Add(rol);
        await bd.SaveChangesAsync(ct);
        return rol.IdRol;
    }

    public Task<List<RolOpcion>> RolesAsync(CancellationToken ct = default) =>
        bd.Rol.AsNoTracking().Where(r => !RolesNoEmpleado.Contains(r.IdRol) && r.IdDepartamento != null).OrderBy(r => r.Nombre)
            .Select(r => new RolOpcion(r.IdRol, r.Nombre, r.IdDepartamentoNavigation!.Nombre)).ToListAsync(ct);

    public Task<List<EmpleadoVista>> ListarAsync(string? buscar, CancellationToken ct = default)
    {
        var q = bd.Empleado.AsNoTracking();
        if (Validaciones.Limpio(buscar) is { } t)
            q = q.Where(e => e.IdUsuarioNavigation.Nombre.Contains(t) || (e.IdUsuarioNavigation.Apellidos ?? "").Contains(t)
                             || (e.IdUsuarioNavigation.Email ?? "").Contains(t) || (e.IdUsuarioNavigation.NombreUsuario ?? "").Contains(t));
        return q.OrderBy(e => e.IdUsuarioNavigation.Nombre).Select(Vista()).ToListAsync(ct);
    }

    public async Task<EmpleadoFicha> FichaAsync(int id, CancellationToken ct = default)
    {
        var e = await bd.Empleado.AsNoTracking().Where(x => x.IdUsuario == id).Select(Vista()).FirstOrDefaultAsync(ct)
            ?? throw new ExcepcionNegocio(404, "No existe ese trabajador.");
        var idRol = await bd.Usuario.Where(u => u.IdUsuario == id).Select(u => u.IdRol).FirstAsync(ct);
        var permisos = await bd.Permiso.AsNoTracking().OrderBy(p => p.Modulo).ThenBy(p => p.Codigo)
            .Select(p => new PermisoEmpleado(p.Codigo, p.Modulo, p.Descripcion,
                p.UsuarioPermiso.Where(up => up.IdUsuario == id).Select(up => up.Nivel).FirstOrDefault(),
                p.RolPermiso.Where(rp => rp.IdRol == idRol).Select(rp => rp.Nivel).FirstOrDefault()))
            .ToListAsync(ct);
        var datos = await bd.Empleado.AsNoTracking().Where(x => x.IdUsuario == id)
            .Select(x => new DatosEmpleado(x.IdUsuarioNavigation.Nombre, x.IdUsuarioNavigation.Apellidos, x.IdUsuarioNavigation.Dni,
                x.IdUsuarioNavigation.Telefono, x.Puesto, x.IdUsuarioNavigation.NombreUsuario))
            .FirstAsync(ct);
        return new EmpleadoFicha(e, permisos, datos);
    }

    /// <summary>
    /// La cuenta amaSón es nombre@amason.com: el trigger la da por validada y obliga a cambiar la contraseña provisional al entrar.
    /// El departamento sale del rol.
    /// </summary>
    public async Task<int> CrearAsync(int yo, PeticionEmpleado p, CancellationToken ct = default)
    {
        var nombre = ServicioFichas.Texto(p.Nombre, 100, "el nombre", obligatorio: true)!;
        var apellidos = ServicioFichas.Texto(p.Apellidos, 150, "los apellidos");
        var puesto = ServicioFichas.Texto(p.Puesto, 100, "el puesto");
        var telefono = Validaciones.TelefonoLimpio(p.Telefono);
        var cuenta = Validaciones.Limpio(p.Cuenta)?.ToLowerInvariant() ?? throw new ExcepcionNegocio(400, "Escribe la cuenta amaSón.");
        if (cuenta.EndsWith("@amason.com")) cuenta = cuenta[..^"@amason.com".Length];
        if (!System.Text.RegularExpressions.Regex.IsMatch(cuenta, "^[a-z0-9]([a-z0-9._-]{0,62}[a-z0-9])?$"))
            throw new ExcepcionNegocio(400, "La cuenta solo puede tener letras sin acentos, números, puntos, guiones y guiones bajos.");
        var dni = Validaciones.Limpio(p.Dni)?.ToUpperInvariant();
        if (dni is not null && !Validaciones.EsDniONie(dni)) throw new ExcepcionNegocio(400, "El DNI o NIE no es válido.");
        var usuario = ServicioFichas.Texto(p.NombreUsuario, 50, "el nombre de usuario");
        ServicioAutenticacion.ValidarPassword(p.Password);
        var rol = await bd.Rol.FirstOrDefaultAsync(r => r.IdRol == p.IdRol && !RolesNoEmpleado.Contains(r.IdRol) && r.IdDepartamento != null, ct)
            ?? throw new ExcepcionNegocio(400, "Elige el rol.");

        var email = cuenta + "@amason.com";
        if (await bd.Usuario.AnyAsync(u => u.Email == email || u.EtiquetaCorreo == cuenta, ct))
            throw new ExcepcionNegocio(409, "Esa cuenta amaSón ya existe o ya se usó (no se reutilizan).");
        if (usuario is not null && await bd.Usuario.AnyAsync(u => u.NombreUsuario == usuario, ct))
            throw new ExcepcionNegocio(409, "Ese nombre de usuario ya existe.");
        if (dni is not null && await bd.Usuario.AnyAsync(u => u.Dni == dni, ct))
            throw new ExcepcionNegocio(409, "Ya hay una cuenta con ese DNI o NIE.");

        await using var tx = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        var u = new Usuario
        {
            NombreUsuario = usuario, Email = email, TipoEmail = "corporativo", Nombre = nombre, Apellidos = apellidos,
            Dni = dni, Telefono = telefono, IdRol = rol.IdRol, Activo = true, FechaAlta = DateTime.Now, PasswordHash = "", DebeCambiarPassword = true, Validado = true
        };
        u.PasswordHash = hasher.HashPassword(u, p.Password!);
        bd.Usuario.Add(u);
        await bd.SaveChangesAsync(ct);
        bd.Empleado.Add(new Empleado
        {
            IdUsuario = u.IdUsuario, IdDepartamento = rol.IdDepartamento!.Value, Puesto = puesto,
            FechaContratacion = DateOnly.FromDateTime(DateTime.Today), Disponibilidad = rol.Nombre == "Repartidor" ? "disponible" : null
        });
        await bd.SaveChangesAsync(ct);
        if (p.CopiarPermisos) await CopiarPlantillaAsync(yo, u.IdUsuario, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return u.IdUsuario;
    }

    /// <summary>Corrige los datos personales de un trabajador (también los propios: no dan más permisos).</summary>
    public async Task EditarAsync(int id, DatosEmpleado p, CancellationToken ct = default)
    {
        var e = await bd.Empleado.Include(x => x.IdUsuarioNavigation).FirstOrDefaultAsync(x => x.IdUsuario == id, ct)
            ?? throw new ExcepcionNegocio(404, "No existe ese trabajador.");
        var u = e.IdUsuarioNavigation;
        var nombre = ServicioFichas.Texto(p.Nombre, 100, "el nombre", obligatorio: true)!;
        var apellidos = ServicioFichas.Texto(p.Apellidos, 150, "los apellidos");
        var puesto = ServicioFichas.Texto(p.Puesto, 100, "el puesto");
        var telefono = Validaciones.TelefonoLimpio(p.Telefono);
        var dni = Validaciones.Limpio(p.Dni)?.ToUpperInvariant();
        if (dni is not null && !Validaciones.EsDniONie(dni)) throw new ExcepcionNegocio(400, "El DNI o NIE no es válido.");
        var usuario = ServicioFichas.Texto(p.NombreUsuario, 50, "el nombre de usuario");
        if (usuario is not null && usuario != u.NombreUsuario && await bd.Usuario.AnyAsync(x => x.NombreUsuario == usuario && x.IdUsuario != id, ct))
            throw new ExcepcionNegocio(409, "Ese nombre de usuario ya existe.");
        if (dni is not null && dni != u.Dni && await bd.Usuario.AnyAsync(x => x.Dni == dni && x.IdUsuario != id, ct))
            throw new ExcepcionNegocio(409, "Ya hay una cuenta con ese DNI o NIE.");

        u.Nombre = nombre;
        u.Apellidos = apellidos;
        u.Dni = dni;
        u.Telefono = telefono;
        u.NombreUsuario = usuario;
        e.Puesto = puesto;
        await bd.SaveChangesAsync(ct);
    }

    public async Task GuardarPermisosAsync(int yo, int id, PeticionPermisos p, CancellationToken ct = default)
    {
        await EmpleadoAsync(yo, id, ct);
        var pedidos = (p.Permisos ?? []).Where(x => x.Nivel is not null).ToList();
        if (pedidos.Any(x => !Niveles.Contains(x.Nivel))) throw new ExcepcionNegocio(400, "Nivel de permiso no válido.");
        var codigos = pedidos.Select(x => x.Codigo).ToList();
        var permisos = await bd.Permiso.Where(x => codigos.Contains(x.Codigo)).ToDictionaryAsync(x => x.Codigo, x => x.IdPermiso, ct);
        if (permisos.Count != codigos.Distinct().Count()) throw new ExcepcionNegocio(400, "Hay un permiso que no existe.");

        await using var tx = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        await BorrarPermisosAsync(id, ct);
        foreach (var x in pedidos)
            bd.UsuarioPermiso.Add(new UsuarioPermiso { IdUsuario = id, IdPermiso = permisos[x.Codigo], Nivel = x.Nivel!, AsignadoPor = yo, FechaAsignacion = DateTime.Now });
        await bd.SaveChangesAsync(ct);
        if (tx is not null) await tx.CommitAsync(ct);
    }

    /// <summary>Sustituye sus permisos por los de la plantilla de su rol (rol_permiso).</summary>
    public async Task CopiarPlantillaAsync(int yo, int id, CancellationToken ct = default)
    {
        var u = await EmpleadoAsync(yo, id, ct);
        var plantilla = await bd.RolPermiso.Where(rp => rp.IdRol == u.IdRol).ToListAsync(ct);
        await BorrarPermisosAsync(id, ct);
        foreach (var rp in plantilla)
            bd.UsuarioPermiso.Add(new UsuarioPermiso { IdUsuario = id, IdPermiso = rp.IdPermiso, Nivel = rp.Nivel, AsignadoPor = yo, FechaAsignacion = DateTime.Now });
        await bd.SaveChangesAsync(ct);
    }

    public async Task ActivarAsync(int yo, int id, bool activo, CancellationToken ct = default)
    {
        var u = await EmpleadoAsync(yo, id, ct);
        u.Activo = activo;
        if (!activo) await CerrarSesionesAsync(id, ct);
        await bd.SaveChangesAsync(ct);
    }

    public async Task DesbloquearAsync(int yo, int id, CancellationToken ct = default)
    {
        var u = await EmpleadoAsync(yo, id, ct);
        u.BloqueadoHasta = null;
        u.IntentosFallidos = 0;
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Contraseña provisional: al entrar tendrá que cambiarla. Las sesiones abiertas se cierran.</summary>
    public async Task PasswordProvisionalAsync(int yo, int id, PeticionPassword p, CancellationToken ct = default)
    {
        ServicioAutenticacion.ValidarPassword(p.Password);
        var u = await EmpleadoAsync(yo, id, ct);
        u.PasswordHash = hasher.HashPassword(u, p.Password!);
        u.DebeCambiarPassword = true;
        u.BloqueadoHasta = null;
        u.IntentosFallidos = 0;
        await CerrarSesionesAsync(id, ct);
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>ExecuteDelete no toca lo que EF ya sigue: se suelta para poder añadir las filas de nuevo.</summary>
    private Task<int> BorrarPermisosAsync(int id, CancellationToken ct)
    {
        foreach (var e in bd.ChangeTracker.Entries<UsuarioPermiso>().Where(e => e.Entity.IdUsuario == id).ToList())
            e.State = EntityState.Detached;
        return bd.UsuarioPermiso.Where(x => x.IdUsuario == id).ExecuteDeleteAsync(ct);
    }

    private Task CerrarSesionesAsync(int id, CancellationToken ct) =>
        bd.TokenUsuario.Where(t => t.IdUsuario == id && t.Tipo == "refresco" && !t.Revocado)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.Revocado, true), ct);

    private async Task<Usuario> EmpleadoAsync(int yo, int id, CancellationToken ct)
    {
        if (id == yo) throw new ExcepcionNegocio(403, "No puedes cambiar tu propia cuenta ni tus permisos: pídeselo a otra persona.");
        return await bd.Usuario.FirstOrDefaultAsync(u => u.IdUsuario == id && u.Empleado != null, ct)
            ?? throw new ExcepcionNegocio(404, "No existe ese trabajador.");
    }

    private static System.Linq.Expressions.Expression<Func<Empleado, EmpleadoVista>> Vista() => e => new EmpleadoVista(
        e.IdUsuario, (e.IdUsuarioNavigation.Nombre + " " + (e.IdUsuarioNavigation.Apellidos ?? "")).Trim(),
        e.IdUsuarioNavigation.NombreUsuario, e.IdUsuarioNavigation.Email, e.IdUsuarioNavigation.IdRolNavigation.Nombre,
        e.IdDepartamentoNavigation.Nombre, e.Puesto, e.IdUsuarioNavigation.Activo != false,
        e.IdUsuarioNavigation.BloqueadoHasta > DateTime.Now, e.IdUsuarioNavigation.DebeCambiarPassword,
        e.IdUsuarioNavigation.UltimoAcceso, e.IdUsuarioNavigation.UsuarioPermisoIdUsuarioNavigation.Count);
}
