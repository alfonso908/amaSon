using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Correo;

/// <param name="Para">Trabajador al que iba, o la dirección si no tiene una etiqueta válida.</param>
/// <param name="SinDestinatario">No tiene a quién ir: administración elige a quién entregarlo.</param>
public sealed record RetenidoVista(int Id, string Para, string Asunto, string Cuerpo, DateTime Fecha, int Adjuntos, bool SinDestinatario = false);

public sealed record TrabajadorCorreo(int Id, string Nombre, string Email);

public sealed record ContactoVista(
    int Id, string Email, string? Nombre, string Origen, string Estado, DateTime FechaAlta,
    string? RevisadoPor, DateTime? FechaRevision, string? ParecidoA, List<RetenidoVista> Retenidos);

public sealed record PeticionContacto(string? Email, string? Nombre);

/// <summary>
/// Lista de confianza: contactos de fuera con los que se puede intercambiar correo.
/// Al aprobar, el trigger entrega los retenidos; al rechazar, los descarta.
/// </summary>
public sealed class ServicioListaConfianza(AmasonContext bd, ServicioDestinatarios destinatarios)
{
    private static readonly string[] Estados = ["pendiente", "aprobado", "rechazado", "revocado"];

    public async Task<List<ContactoVista>> ListarAsync(string? estado, CancellationToken ct = default)
    {
        if (estado is not null && !Estados.Contains(estado)) throw new ExcepcionNegocio(400, "Ese estado no existe.");
        var contactos = await bd.ContactoExterno.AsNoTracking().AsSplitQuery()
            .Include(c => c.RevisadoPorNavigation).ThenInclude(e => e!.IdUsuarioNavigation)
            .Include(c => c.MensajeRetenido).ThenInclude(r => r.IdDestinatarioNavigation).ThenInclude(e => e!.IdUsuarioNavigation)
            .Include(c => c.MensajeRetenido).ThenInclude(r => r.Adjunto)
            .Where(c => estado == null || c.Estado == estado)
            .OrderBy(c => c.Estado == "pendiente" ? 0 : 1).ThenByDescending(c => c.FechaAlta)
            .ToListAsync(ct);
        var empleados = await destinatarios.CorreosEmpleadosAsync(ct);
        return contactos.Select(c => new ContactoVista(
            c.IdContactoExterno, c.Email, c.Nombre, c.Origen, c.Estado, c.FechaAlta,
            c.RevisadoPorNavigation is { } r ? $"{r.IdUsuarioNavigation.Nombre} {r.IdUsuarioNavigation.Apellidos}".Trim() : null,
            c.FechaRevision, Parecidos.Buscar(c.Email, empleados),
            c.MensajeRetenido.Where(r => r.Estado == "retenido").OrderByDescending(r => r.FechaRecepcion)
                .Select(r => new RetenidoVista(r.IdMensajeRetenido,
                    r.IdDestinatarioNavigation?.IdUsuarioNavigation is { } u ? $"{u.Nombre} {u.Apellidos}".Trim() : r.DireccionPara,
                    r.Asunto, r.Cuerpo ?? "", r.FechaRecepcion, r.Adjunto.Count, r.IdDestinatario is null)).ToList())).ToList();
    }

    /// <param name="estado">aprobado, rechazado o revocado. Los triggers deciden qué cambios son posibles.</param>
    public async Task CambiarEstadoAsync(int id, string estado, int yo, CancellationToken ct = default)
    {
        if (estado is not ("aprobado" or "rechazado" or "revocado")) throw new ExcepcionNegocio(400, "Solo se puede aprobar, rechazar o revocar.");
        var c = await bd.ContactoExterno.FirstOrDefaultAsync(c => c.IdContactoExterno == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese contacto.");
        if (c.Estado == estado) throw new ExcepcionNegocio(409, $"El contacto ya está {estado}.");
        if (estado == "rechazado" && c.Estado == "aprobado") throw new ExcepcionNegocio(409, "Un contacto aprobado no se rechaza: se revoca.");
        c.Estado = estado;
        c.RevisadoPor = yo;
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Trabajadores que pueden recibir correo de fuera: a ellos se puede entregar un retenido.</summary>
    public Task<List<TrabajadorCorreo>> TrabajadoresAsync(CancellationToken ct = default) =>
        destinatarios.ConCorreoExterno().AsNoTracking().OrderBy(u => u.Nombre)
            .Select(u => new TrabajadorCorreo(u.IdUsuario, (u.Nombre + " " + (u.Apellidos ?? "")).Trim(), u.Email!)).ToListAsync(ct);

    /// <summary>
    /// Entrega un retenido de un contacto ya aprobado a un trabajador (sp_entregar_retenido).
    /// Sirve para los que llegaron sin una etiqueta válida, que al aprobar no tienen a quién ir.
    /// </summary>
    public async Task EntregarAsync(int idRetenido, int idTrabajador, CancellationToken ct = default) =>
        await bd.Database.ExecuteSqlInterpolatedAsync($"CALL sp_entregar_retenido({idRetenido}, {idTrabajador})", ct);

    /// <summary>Añade a mano un contacto (por ejemplo, un cliente) y lo deja aprobado.</summary>
    public async Task<int> AnadirAsync(PeticionContacto p, int yo, CancellationToken ct = default)
    {
        var email = ServicioAutenticacion.CorreoBase(p.Email) ?? throw new ExcepcionNegocio(400, "Escribe un correo válido.");
        if (email.EndsWith("@amason.com", StringComparison.Ordinal))
            throw new ExcepcionNegocio(400, "Las cuentas @amason.com son internas: a los compañeros se les escribe sin la lista de confianza.");
        if (await bd.CuentaCorreo.AnyAsync(c => c.EmailBase == email, ct))
            throw new ExcepcionNegocio(400, "El buzón de empresa no puede ser un contacto de fuera.");
        if (await bd.ContactoExterno.AnyAsync(c => c.EmailBase == email, ct))
            throw new ExcepcionNegocio(409, "Ese correo ya está en la lista de confianza: búscalo y cambia su estado.");
        var usuario = await bd.Usuario.AsNoTracking().Include(u => u.Cliente).FirstOrDefaultAsync(u => u.EmailBase == email, ct);
        var nombre = p.Nombre?.Trim() is { Length: > 0 } n ? n : usuario is null ? null : $"{usuario.Nombre} {usuario.Apellidos}".Trim();
        var contacto = new ContactoExterno
        {
            Email = p.Email!.Trim().ToLowerInvariant(), Nombre = nombre?.Length > 150 ? nombre[..150] : nombre,
            Origen = usuario?.Cliente is not null ? "cliente" : "manual",
            IdCliente = usuario?.Cliente?.IdCliente, IdUsuario = usuario?.Cliente is null ? usuario?.IdUsuario : null,
            Estado = "pendiente", FechaAlta = DateTime.Now,
        };
        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        bd.ContactoExterno.Add(contacto);
        await bd.SaveChangesAsync(ct);   // el trigger rechaza los correos de empleados
        contacto.Estado = "aprobado";
        contacto.RevisadoPor = yo;
        await bd.SaveChangesAsync(ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
        return contacto.IdContactoExterno;
    }
}
