using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Oficina;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Aplicacion.Registro;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Correo;

/// <param name="Para">Trabajador al que iba, o la dirección si no tiene una etiqueta válida.</param>
/// <param name="SinDestinatario">No tiene a quién ir: administración elige a quién entregarlo.</param>
public sealed record RetenidoVista(int Id, string Para, string Asunto, string Cuerpo, DateTime Fecha, int Adjuntos, bool SinDestinatario = false);

public sealed record TrabajadorCorreo(int Id, string Nombre, string Email);

/// <param name="SolicitadoPor">Trabajador que pidió añadirlo, si lo pidió alguien.</param>
/// <param name="Motivo">Por qué se pidió.</param>
public sealed record ContactoVista(
    int Id, string Email, string? Nombre, string Origen, string Estado, DateTime FechaAlta,
    string? RevisadoPor, DateTime? FechaRevision, string? ParecidoA, List<RetenidoVista> Retenidos,
    string? SolicitadoPor = null, string? Motivo = null);

/// <param name="Alta">Vacío: solo se aprueba el correo. "cliente": además se le crea su cuenta de cliente con ese correo.
/// "empleado": además se le crea su cuenta nombre@amason.com con el rol elegido (Empleado lleva los datos).</param>
public sealed record PeticionContacto(string? Email, string? Nombre, string? Alta = null, PeticionRegistroCliente? Cliente = null, PeticionEmpleado? Empleado = null);

public sealed record PeticionSolicitudContacto(string? Email, string? Nombre, string? Motivo);

/// <summary>Un contacto que ha pedido un trabajador, con lo que ha decidido administración.</summary>
public sealed record SolicitudContacto(int Id, string Email, string? Nombre, string? Motivo, string Estado, DateTime Fecha, DateTime? FechaRevision);

/// <summary>
/// Lista de confianza: contactos de fuera con los que se puede intercambiar correo.
/// Al aprobar, el trigger entrega los retenidos; al rechazar, los descarta.
/// </summary>
public sealed class ServicioListaConfianza(AmasonContext bd, ServicioDestinatarios destinatarios, ServicioPermisos permisos,
    ServicioRegistro registro, ServicioEmpleados empleados)
{
    private static readonly string[] Estados = ["pendiente", "aprobado", "rechazado", "revocado"];

    public async Task<List<ContactoVista>> ListarAsync(string? estado, CancellationToken ct = default)
    {
        if (estado is not null && !Estados.Contains(estado)) throw new ExcepcionNegocio(400, "Ese estado no existe.");
        var contactos = await bd.ContactoExterno.AsNoTracking().AsSplitQuery()
            .Include(c => c.RevisadoPorNavigation).ThenInclude(e => e!.IdUsuarioNavigation)
            .Include(c => c.SolicitadoPorNavigation).ThenInclude(e => e!.IdUsuarioNavigation)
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
                    r.Asunto, r.Cuerpo ?? "", r.FechaRecepcion, r.Adjunto.Count, r.IdDestinatario is null)).ToList(),
            c.SolicitadoPorNavigation is { } s ? $"{s.IdUsuarioNavigation.Nombre} {s.IdUsuarioNavigation.Apellidos}".Trim() : null,
            c.Motivo)).ToList();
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
    /// <summary>Los roles de empleado que se pueden dar al añadir un contacto.</summary>
    public Task<List<RolOpcion>> RolesAsync(CancellationToken ct = default) => empleados.RolesAsync(ct);

    public Task<List<TrabajadorCorreo>> TrabajadoresAsync(CancellationToken ct = default) =>
        destinatarios.ConCorreoExterno().AsNoTracking().OrderBy(u => u.Nombre)
            .Select(u => new TrabajadorCorreo(u.IdUsuario, (u.Nombre + " " + (u.Apellidos ?? "")).Trim(), u.Email!)).ToListAsync(ct);

    /// <summary>
    /// Entrega un retenido de un contacto no rechazado a un trabajador (sp_entregar_retenido).
    /// Sirve para los que llegaron sin una etiqueta válida, que al aprobar no tienen a quién ir.
    /// </summary>
    public async Task EntregarAsync(int idRetenido, int idTrabajador, CancellationToken ct = default) =>
        await bd.Database.ExecuteSqlInterpolatedAsync($"CALL sp_entregar_retenido({idRetenido}, {idTrabajador})", ct);

    /// <summary>
    /// Añade a mano un contacto y lo deja aprobado. Con un rol, además le da de alta de verdad: como cliente (su cuenta
    /// es ese correo) o como empleado (cuenta nombre@amason.com). Todo o nada: si falla el alta, no se añade el contacto.
    /// </summary>
    public async Task<int> AnadirAsync(PeticionContacto p, int yo, CancellationToken ct = default)
    {
        var email = await EmailContactoAsync(p.Email, ct);
        if (await bd.ContactoExterno.AnyAsync(c => c.EmailBase == email, ct))
            throw new ExcepcionNegocio(409, "Ese correo ya está en la lista de confianza: búscalo y cambia su estado.");
        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        int? idEmpleado = null;
        switch (Validaciones.Limpio(p.Alta))
        {
            case null:
                break;
            case "cliente":
                if (!await permisos.TieneAsync(yo, "clientes", NivelPermiso.Editar, ct))
                    throw new ExcepcionNegocio(403, "Para dar de alta a un cliente necesitas el permiso de editar clientes.");
                var datos = p.Cliente ?? throw new ExcepcionNegocio(400, "Faltan los datos del cliente.");
                await registro.RegistrarClienteAsync(datos with { Email = p.Email!.Trim() }, ct, desdeOficina: true);
                break;
            case "empleado":
                if (!await permisos.TieneAsync(yo, "empleados", NivelPermiso.Editar, ct))
                    throw new ExcepcionNegocio(403, "Para dar de alta a un empleado necesitas el permiso de editar empleados.");
                idEmpleado = await empleados.CrearAsync(yo, p.Empleado ?? throw new ExcepcionNegocio(400, "Faltan los datos del empleado."), ct);
                break;
            default:
                throw new ExcepcionNegocio(400, "Elige cómo se da de alta: solo el correo, como cliente o como empleado.");
        }
        var contacto = await NuevoContactoAsync(p.Email!, p.Nombre, email, ct);
        if (idEmpleado is not null)
        {
            contacto.IdUsuario = idEmpleado;
            contacto.Nombre ??= p.Empleado is { } e ? $"{e.Nombre} {e.Apellidos}".Trim() : null;
        }
        bd.ContactoExterno.Add(contacto);
        await bd.SaveChangesAsync(ct);   // el trigger rechaza los correos de empleados
        contacto.Estado = "aprobado";
        contacto.RevisadoPor = yo;
        await bd.SaveChangesAsync(ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
        return contacto.IdContactoExterno;
    }

    /// <summary>
    /// Un trabajador con permiso de correo externo pide que se añada un contacto, y dice por qué. Queda pendiente
    /// hasta que administración lo apruebe o lo rechace (el trigger le avisa con una alerta).
    /// </summary>
    public async Task<int> SolicitarAsync(int yo, PeticionSolicitudContacto p, CancellationToken ct = default)
    {
        if (!await permisos.TieneAsync(yo, "correo_externo", NivelPermiso.Leer, ct))
            throw new ExcepcionNegocio(403, "No tienes permiso para escribir fuera de la empresa.");
        var motivo = Validaciones.Limpio(p.Motivo) ?? throw new ExcepcionNegocio(400, "Explica por qué necesitas escribir a este contacto.");
        if (motivo.Length > 255) throw new ExcepcionNegocio(400, "El motivo puede tener como mucho 255 caracteres.");
        var email = await EmailContactoAsync(p.Email, ct);
        if (await bd.ContactoExterno.AsNoTracking().FirstOrDefaultAsync(c => c.EmailBase == email, ct) is { } ya)
            throw new ExcepcionNegocio(409, ya.Estado switch
            {
                "aprobado" => "Ese contacto ya está aprobado: ya le puedes escribir.",
                "pendiente" => "Ese contacto ya está pedido: administración lo está revisando.",
                _ => "Administración no ha aprobado ese contacto. Si hace falta, pregúntales.",
            });
        var contacto = await NuevoContactoAsync(p.Email!, p.Nombre, email, ct);
        contacto.Origen = "solicitud_empleado";
        contacto.SolicitadoPor = yo;
        contacto.Motivo = motivo;
        bd.ContactoExterno.Add(contacto);
        await bd.SaveChangesAsync(ct);
        return contacto.IdContactoExterno;
    }

    /// <summary>Los contactos que ha pedido un trabajador, del más nuevo al más antiguo.</summary>
    public Task<List<SolicitudContacto>> MisSolicitudesAsync(int yo, CancellationToken ct = default) =>
        bd.ContactoExterno.AsNoTracking().Where(c => c.SolicitadoPor == yo).OrderByDescending(c => c.FechaAlta)
            .Select(c => new SolicitudContacto(c.IdContactoExterno, c.Email, c.Nombre, c.Motivo, c.Estado, c.FechaAlta, c.FechaRevision))
            .ToListAsync(ct);

    /// <summary>Descarta un retenido concreto: no se entrega a nadie, pero el contacto sigue como estaba.</summary>
    public async Task DescartarAsync(int idRetenido, CancellationToken ct = default)
    {
        var cambiados = await bd.MensajeRetenido.Where(r => r.IdMensajeRetenido == idRetenido && r.Estado == "retenido")
            .ExecuteUpdateAsync(r => r.SetProperty(x => x.Estado, "descartado"), ct);
        if (cambiados == 0) throw new ExcepcionNegocio(404, "No se ha encontrado ese correo retenido, o ya se ha entregado o descartado.");
    }

    /// <summary>La forma que se compara del correo, si puede ser un contacto de fuera.</summary>
    private async Task<string> EmailContactoAsync(string? email, CancellationToken ct)
    {
        if (!Validaciones.EsEmail(email)) throw new ExcepcionNegocio(400, "Escribe un correo válido.");
        var basee = ServicioAutenticacion.CorreoBase(email) ?? throw new ExcepcionNegocio(400, "Escribe un correo válido.");
        if (basee.EndsWith("@amason.com", StringComparison.Ordinal))
            throw new ExcepcionNegocio(400, "Las cuentas @amason.com son internas: a los compañeros se les escribe sin la lista de confianza.");
        if (await bd.CuentaCorreo.AnyAsync(c => c.EmailBase == basee, ct))
            throw new ExcepcionNegocio(400, "El buzón de empresa no puede ser un contacto de fuera.");
        return basee;
    }

    /// <summary>Contacto pendiente, enlazado con su cliente o su cuenta si es de la aplicación.</summary>
    private async Task<ContactoExterno> NuevoContactoAsync(string email, string? nombrePedido, string emailBase, CancellationToken ct)
    {
        var usuario = await bd.Usuario.AsNoTracking().Include(u => u.Cliente).FirstOrDefaultAsync(u => u.EmailBase == emailBase, ct);
        var nombre = nombrePedido?.Trim() is { Length: > 0 } n ? n : usuario is null ? null : $"{usuario.Nombre} {usuario.Apellidos}".Trim();
        return new ContactoExterno
        {
            Email = email.Trim().ToLowerInvariant(), Nombre = nombre?.Length > 150 ? nombre[..150] : nombre,
            Origen = usuario?.Cliente is not null ? "cliente" : "manual",
            IdCliente = usuario?.Cliente?.IdCliente, IdUsuario = usuario?.Cliente is null ? usuario?.IdUsuario : null,
            Estado = "pendiente", FechaAlta = DateTime.Now,
        };
    }
}
