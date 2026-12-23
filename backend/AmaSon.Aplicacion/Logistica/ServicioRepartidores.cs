using System.Text.Json;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Oficina;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Logistica;

/// <param name="IdRuta">La ruta que tiene hoy sin terminar, si la tiene.</param>
/// <param name="AvisosSinLeer">Los que le ha mandado logística y todavía no ha marcado como leídos.</param>
public sealed record RepartidorVista(
    int Id, string Nombre, string? Apellidos, string? Telefono, string? Dni, string Cuenta, string? NombreUsuario, string? Disponibilidad, bool Ausente,
    bool Activo, bool DebeCambiarPassword, int? IdRuta, string? EstadoRuta, string? Matricula, int AvisosSinLeer);

public sealed record PeticionRepartidor(
    string? Nombre, string? Apellidos, string? Dni, string? Telefono, string? Cuenta = null, string? NombreUsuario = null, string? Password = null);

public sealed record PeticionAviso(string? Mensaje);

/// <summary>
/// Los repartidores, que lleva logística sin pasar por administración: altas, datos, bajas y avisos. Solo cuentas con el rol
/// Repartidor: con esto no se puede tocar ni dar de alta a ningún otro trabajador.
/// </summary>
public sealed class ServicioRepartidores(AmasonContext bd, ServicioEmpleados empleados)
{
    public const string ClaveAviso = "alerta.logistica.mensaje";
    public const string Rol = "Repartidor";

    private IQueryable<Empleado> Todos() => bd.Empleado.Where(e => e.IdUsuarioNavigation.IdRolNavigation.Nombre == Rol);

    public Task<List<RepartidorVista>> ListarAsync(CancellationToken ct = default)
    {
        var hoy = DateOnly.FromDateTime(DateTime.Now);
        return Todos().AsNoTracking()
            .OrderBy(e => e.IdUsuarioNavigation.Activo == false).ThenBy(e => e.IdUsuarioNavigation.Nombre)
            .Select(e => new
            {
                E = e, U = e.IdUsuarioNavigation,
                Ausente = e.AusenciaEmpleadoIdUsuarioNavigation.Any(a => a.FechaInicio <= hoy && (a.FechaFin == null || a.FechaFin >= hoy)),
                Ruta = e.RutaIdRepartidorNavigation.Where(r => r.Estado == "en_curso" || (r.Estado == "planificada" && r.Fecha == hoy))
                    .OrderBy(r => r.Estado == "en_curso" ? 0 : 1).ThenByDescending(r => r.IdRuta)
                    .Select(r => new { r.IdRuta, r.Estado, r.IdVehiculoNavigation.Matricula }).FirstOrDefault(),
                Avisos = bd.Alerta.Count(a => a.IdUsuario == e.IdUsuario && !a.Leida && a.ClaveTexto == ClaveAviso),
            })
            .Select(x => new RepartidorVista(x.E.IdUsuario, x.U.Nombre, x.U.Apellidos, x.U.Telefono, x.U.Dni, x.U.Email!, x.U.NombreUsuario,
                x.E.Disponibilidad, x.Ausente, x.U.Activo != false, x.U.DebeCambiarPassword,
                x.Ruta == null ? null : x.Ruta.IdRuta, x.Ruta == null ? null : x.Ruta.Estado, x.Ruta == null ? null : x.Ruta.Matricula, x.Avisos))
            .ToListAsync(ct);
    }

    /// <summary>Alta con el rol Repartidor y su plantilla de permisos. La contraseña es provisional: la cambia al entrar.</summary>
    public async Task<int> CrearAsync(int yo, PeticionRepartidor p, CancellationToken ct = default)
    {
        TelefonoObligatorio(p.Telefono);
        var rol = await bd.Rol.Where(r => r.Nombre == Rol).Select(r => (int?)r.IdRol).FirstOrDefaultAsync(ct);
        return await empleados.CrearAsync(yo, new PeticionEmpleado(p.Nombre, p.Apellidos, p.Dni, p.Telefono, p.Cuenta, p.NombreUsuario, p.Password, rol, Rol), ct);
    }

    public async Task EditarAsync(int id, PeticionRepartidor p, CancellationToken ct = default)
    {
        await SuyoAsync(id, ct);
        TelefonoObligatorio(p.Telefono);
        var ahora = await bd.Empleado.Where(e => e.IdUsuario == id).Select(e => new { e.Puesto, e.IdUsuarioNavigation.NombreUsuario }).FirstAsync(ct);
        await empleados.EditarAsync(id, new DatosEmpleado(p.Nombre, p.Apellidos, p.Dni, p.Telefono, ahora.Puesto, ahora.NombreUsuario), ct);
    }

    /// <summary>Dar de baja (o volver a dar de alta) su cuenta. Con una ruta sin terminar, no.</summary>
    public async Task ActivarAsync(int yo, int id, bool activo, CancellationToken ct = default)
    {
        await SuyoAsync(id, ct);
        if (!activo && await bd.Ruta.AnyAsync(r => r.IdRepartidor == id && r.Estado != "finalizada", ct))
            throw new ExcepcionNegocio(409, "Tiene una ruta sin terminar. Termínala o pásala a otra persona antes de darle de baja.");
        await empleados.ActivarAsync(yo, id, activo, ct);
    }

    /// <summary>Un aviso corto que le sale al repartidor en su pantalla del reparto hasta que lo marca como leído.</summary>
    public async Task AvisarAsync(int id, PeticionAviso p, CancellationToken ct = default)
    {
        await SuyoAsync(id, ct);
        var mensaje = Validaciones.Limpio(p.Mensaje) ?? throw new ExcepcionNegocio(400, "Escribe el aviso.");
        if (mensaje.Length > 200) throw new ExcepcionNegocio(400, "El aviso puede tener como mucho 200 caracteres.");
        bd.Alerta.Add(new Alerta
        {
            // El ENUM de alerta no tiene un tipo para esto y no se toca el esquema: se distingue por la clave
            IdUsuario = id, Tipo = "cambio_datos", Fecha = DateTime.Now, ClaveTexto = ClaveAviso,
            Parametros = JsonSerializer.Serialize(new { mensaje }), Mensaje = $"Logística: {mensaje}",
        });
        await bd.SaveChangesAsync(ct);
    }

    private async Task SuyoAsync(int id, CancellationToken ct)
    {
        if (!await Todos().AnyAsync(e => e.IdUsuario == id, ct)) throw new ExcepcionNegocio(404, "No existe ese repartidor.");
    }

    private static void TelefonoObligatorio(string? telefono)
    {
        if (Validaciones.Limpio(telefono) is null) throw new ExcepcionNegocio(400, "Escribe su teléfono: es como se le localiza durante el reparto.");
    }
}
