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
/// <param name="Rol">Rol de la cuenta de amaSón que ya tiene con ese correo (o a la que está enlazado); null si no tiene.
/// Sin cuenta, para aprobarlo hay que darle un rol.</param>
public sealed record ContactoVista(
    int Id, string Email, string? Nombre, string Origen, string Estado, DateTime FechaAlta,
    string? RevisadoPor, DateTime? FechaRevision, string? ParecidoA, List<RetenidoVista> Retenidos,
    string? SolicitadoPor = null, string? Motivo = null, string? Rol = null);

/// <summary>Cómo se da de alta a un contacto que aún no tiene cuenta, para poder aprobarlo.</summary>
/// <param name="Alta">"cliente": se le crea su cuenta de cliente con ese correo. "empleado": se le crea su cuenta
/// nombre@amason.com con el rol elegido (Empleado lleva los datos).</param>
public sealed record AltaContacto(string? Alta, PeticionRegistroCliente? Cliente = null, PeticionEmpleado? Empleado = null);

/// <param name="Alta">Igual que en <see cref="AltaContacto"/>. Es obligatorio salvo que el correo ya sea de una cuenta de amaSón.</param>
public sealed record PeticionContacto(string? Email, string? Nombre, string? Alta = null, PeticionRegistroCliente? Cliente = null, PeticionEmpleado? Empleado = null);

/// <param name="ConSuRol">Ya tenía cuenta en amaSón: se ha aprobado con el rol que tenía y no se ha dado de alta a nadie.</param>
public sealed record ContactoAnadido(int Id, bool ConSuRol);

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
            .Include(c => c.IdUsuarioNavigation).ThenInclude(u => u!.IdRolNavigation)
            .Where(c => estado == null || c.Estado == estado)
            .OrderBy(c => c.Estado == "pendiente" ? 0 : 1).ThenByDescending(c => c.FechaAlta)
            .ToListAsync(ct);
        var empleados = await destinatarios.CorreosEmpleadosAsync(ct);
        // Los que no están enlazados pueden tener ya una cuenta con ese correo (por ejemplo, llegó un correo suyo)
        var sueltos = contactos.Where(c => c.IdUsuario is null && c.IdCliente is null).Select(c => c.EmailBase).ToList();
        var cuentas = (await bd.Usuario.AsNoTracking().Where(u => sueltos.Contains(u.EmailBase))
                .Select(u => new { u.EmailBase, Rol = u.IdRolNavigation.Nombre }).ToListAsync(ct))
            .GroupBy(u => u.EmailBase!).ToDictionary(g => g.Key, g => g.First().Rol);
        string? Rol(ContactoExterno c) =>
            c.IdCliente is not null ? ServicioRegistro.RolCliente
            : c.IdUsuarioNavigation is { } u ? u.IdRolNavigation.Nombre
            : c.EmailBase is not null && cuentas.TryGetValue(c.EmailBase, out var r) ? r : null;
        return contactos.Select(c => new ContactoVista(
            c.IdContactoExterno, c.Email, c.Nombre, c.Origen, c.Estado, c.FechaAlta,
            c.RevisadoPorNavigation is { } r ? $"{r.IdUsuarioNavigation.Nombre} {r.IdUsuarioNavigation.Apellidos}".Trim() : null,
            c.FechaRevision, Parecidos.Buscar(c.Email, empleados),
            c.MensajeRetenido.Where(r => r.Estado == "retenido").OrderByDescending(r => r.FechaRecepcion)
                .Select(r => new RetenidoVista(r.IdMensajeRetenido,
                    r.IdDestinatarioNavigation?.IdUsuarioNavigation is { } u ? $"{u.Nombre} {u.Apellidos}".Trim() : r.DireccionPara,
                    r.Asunto, r.Cuerpo ?? "", r.FechaRecepcion, r.Adjunto.Count, r.IdDestinatario is null)).ToList(),
            c.SolicitadoPorNavigation is { } s ? $"{s.IdUsuarioNavigation.Nombre} {s.IdUsuarioNavigation.Apellidos}".Trim() : null,
            c.Motivo, Rol(c))).ToList();
    }

    /// <param name="estado">aprobado, rechazado o revocado. Los triggers deciden qué cambios son posibles.</param>
    /// <param name="alta">Al aprobar a alguien que no tiene cuenta de amaSón es obligatorio: se le da de alta con ese rol
    /// a la vez que se aprueba. Todo o nada: si el alta falla, el contacto se queda como estaba.</param>
    public async Task CambiarEstadoAsync(int id, string estado, int yo, CancellationToken ct = default, AltaContacto? alta = null)
    {
        if (estado is not ("aprobado" or "rechazado" or "revocado")) throw new ExcepcionNegocio(400, "Solo se puede aprobar, rechazar o revocar.");
        var c = await bd.ContactoExterno.FirstOrDefaultAsync(c => c.IdContactoExterno == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese contacto.");
        if (c.Estado == estado) throw new ExcepcionNegocio(409, $"El contacto ya está {estado}.");
        if (estado == "rechazado" && c.Estado == "aprobado") throw new ExcepcionNegocio(409, "Un contacto aprobado no se rechaza: se revoca.");
        var conAlta = Validaciones.Limpio(alta?.Alta) is not null;
        if (conAlta && estado != "aprobado") throw new ExcepcionNegocio(400, "Solo se da de alta a alguien al aprobarlo.");

        await using var transaccion = conAlta && bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        if (estado == "aprobado" && c.IdUsuario is null && c.IdCliente is null)
        {
            if (await CuentaDeAsync(c.EmailBase, ct) is { } cuenta)
            {
                if (conAlta) throw new ExcepcionNegocio(409, "Ese correo ya es de una cuenta de amaSón: se aprueba con el rol que ya tiene.");
                Enlazar(c, cuenta);
            }
            else
            {
                if (!conAlta) throw new ExcepcionNegocio(400, "Elige el rol que tendrá esta persona: sin rol no se aprueba.");
                var (idUsuario, idCliente, nombre) = await DarDeAltaAsync(c.Email, alta!, yo, ct);
                (c.IdUsuario, c.IdCliente) = (idUsuario, idCliente);
                c.Nombre ??= Recortar(nombre);
            }
        }
        else if (conAlta) throw new ExcepcionNegocio(409, "Este contacto ya tiene cuenta en amaSón: se aprueba con el rol que ya tiene.");
        c.Estado = estado;
        c.RevisadoPor = yo;
        await bd.SaveChangesAsync(ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
    }

    /// <summary>
    /// Da un rol a un contacto que ya está aprobado pero no tiene cuenta (se aprobó antes de que el rol fuera obligatorio,
    /// cuando se podía añadir solo el correo). Se le da de alta como cliente o empleado y se enlaza; el estado no cambia.
    /// Los pendientes no pasan por aquí: se les da el rol al aprobarlos.
    /// </summary>
    public async Task DarRolAsync(int id, AltaContacto alta, int yo, CancellationToken ct = default)
    {
        var c = await bd.ContactoExterno.FirstOrDefaultAsync(c => c.IdContactoExterno == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese contacto.");
        if (c.Estado != "aprobado") throw new ExcepcionNegocio(409, "Solo se da un rol así a un contacto aprobado. A uno pendiente, al aprobarlo.");
        if (c.IdUsuario is not null || c.IdCliente is not null || await CuentaDeAsync(c.EmailBase, ct) is not null)
            throw new ExcepcionNegocio(409, "Este contacto ya tiene cuenta en amaSón y su rol.");
        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        var (idUsuario, idCliente, nombre) = await DarDeAltaAsync(c.Email, alta, yo, ct);
        (c.IdUsuario, c.IdCliente) = (idUsuario, idCliente);
        c.Nombre ??= Recortar(nombre);
        await bd.SaveChangesAsync(ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
    }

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
    /// Añade a mano un contacto y lo deja aprobado. Igual que al aprobar, tiene que tener un rol: si el correo aún no es
    /// de ninguna cuenta, se le da de alta como cliente (su cuenta es ese correo) o como empleado (cuenta nombre@amason.com).
    /// Vale también para quien ya está en la lista (pendiente, rechazado o revocado): queda aprobado. Si ya tenía cuenta,
    /// se aprueba con su rol y el que se haya elegido no se usa. Todo o nada: si falla el alta, no cambia nada.
    /// </summary>
    public async Task<ContactoAnadido> AnadirAsync(PeticionContacto p, int yo, CancellationToken ct = default)
    {
        var email = await EmailContactoAsync(p.Email, ct);
        var conAlta = Validaciones.Limpio(p.Alta) is not null;
        // Ya está en la lista (pidió contacto, se rechazó o se revocó): darle de alta aquí es lo mismo que aprobarlo con
        // ese rol, y su solicitud deja de estar pendiente. Si ya está aprobado sin cuenta, se le da el rol.
        if (await bd.ContactoExterno.AsNoTracking().FirstOrDefaultAsync(c => c.EmailBase == email, ct) is { } ya)
        {
            var tieneCuenta = ya.IdUsuario is not null || ya.IdCliente is not null || await CuentaDeAsync(email, ct) is not null;
            var conRol = new AltaContacto(p.Alta, p.Cliente, p.Empleado);
            if (ya.Estado != "aprobado") await CambiarEstadoAsync(ya.IdContactoExterno, "aprobado", yo, ct, tieneCuenta ? null : conRol);
            else if (!tieneCuenta) await DarRolAsync(ya.IdContactoExterno, conRol, yo, ct);
            else throw new ExcepcionNegocio(409, "Ese correo ya está aprobado en la lista de confianza y tiene su rol.");
            return new ContactoAnadido(ya.IdContactoExterno, tieneCuenta);
        }
        if (!conAlta && await CuentaDeAsync(email, ct) is null)
            throw new ExcepcionNegocio(400, "Elige el rol que tendrá esta persona: sin rol no se añade.");
        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        (int? IdUsuario, int? IdCliente, string? Nombre) alta = conAlta
            ? await DarDeAltaAsync(p.Email!, new AltaContacto(p.Alta, p.Cliente, p.Empleado), yo, ct) : default;
        var contacto = await NuevoContactoAsync(p.Email!, p.Nombre, email, ct);
        if (alta.IdUsuario is not null && alta.IdCliente is null)
        {
            contacto.IdUsuario = alta.IdUsuario;
            contacto.Nombre ??= alta.Nombre;
        }
        bd.ContactoExterno.Add(contacto);
        await bd.SaveChangesAsync(ct);   // el trigger rechaza los correos de empleados
        contacto.Estado = "aprobado";
        contacto.RevisadoPor = yo;
        await bd.SaveChangesAsync(ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
        return new ContactoAnadido(contacto.IdContactoExterno, !conAlta);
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
        var usuario = await CuentaDeAsync(emailBase, ct);
        var nombre = nombrePedido?.Trim() is { Length: > 0 } n ? n : usuario is null ? null : $"{usuario.Nombre} {usuario.Apellidos}".Trim();
        var contacto = new ContactoExterno
        {
            Email = email.Trim().ToLowerInvariant(), Nombre = nombre?.Length > 150 ? nombre[..150] : nombre,
            Origen = usuario?.Cliente is not null ? "cliente" : "manual",
            Estado = "pendiente", FechaAlta = DateTime.Now,
        };
        if (usuario is not null) Enlazar(contacto, usuario);
        return contacto;
    }

    private static string? Recortar(string? nombre) => nombre is { Length: > 150 } ? nombre[..150] : nombre;

    /// <summary>La cuenta de amaSón que ya usa ese correo, si hay alguna (con su ficha de cliente si lo es).</summary>
    private Task<Usuario?> CuentaDeAsync(string? emailBase, CancellationToken ct) =>
        emailBase is null ? Task.FromResult<Usuario?>(null)
            : bd.Usuario.AsNoTracking().Include(u => u.Cliente).FirstOrDefaultAsync(u => u.EmailBase == emailBase, ct);

    /// <summary>Un cliente se enlaza por su ficha de cliente; cualquier otra cuenta, por el usuario.</summary>
    private static void Enlazar(ContactoExterno c, Usuario cuenta)
    {
        c.IdCliente = cuenta.Cliente?.IdCliente;
        c.IdUsuario = cuenta.Cliente is null ? cuenta.IdUsuario : null;
        c.Nombre ??= Recortar($"{cuenta.Nombre} {cuenta.Apellidos}".Trim());
    }

    /// <summary>
    /// Crea la cuenta de quien aún no tiene una, con el rol elegido: cliente (entra con ese correo) o empleado
    /// (cuenta nombre@amason.com). Hace falta el permiso de editar clientes o empleados. No guarda la transacción:
    /// la abre y la confirma quien lo llama, para que el contacto y la cuenta vayan juntos.
    /// </summary>
    /// <returns>Con qué se enlaza el contacto (el usuario del empleado o la ficha del cliente) y su nombre.</returns>
    private async Task<(int? IdUsuario, int? IdCliente, string? Nombre)> DarDeAltaAsync(string email, AltaContacto alta, int yo, CancellationToken ct)
    {
        switch (Validaciones.Limpio(alta.Alta))
        {
            case "cliente":
                if (!await permisos.TieneAsync(yo, "clientes", NivelPermiso.Editar, ct))
                    throw new ExcepcionNegocio(403, "Para dar de alta a un cliente necesitas el permiso de editar clientes.");
                var datos = alta.Cliente ?? throw new ExcepcionNegocio(400, "Faltan los datos del cliente.");
                var idUsuario = await registro.RegistrarClienteAsync(datos with { Email = email.Trim() }, ct, desdeOficina: true);
                var cliente = await bd.Cliente.AsNoTracking().Where(x => x.IdUsuario == idUsuario).Select(x => new { x.IdCliente, x.Nombre }).FirstAsync(ct);
                return (null, cliente.IdCliente, cliente.Nombre);
            case "empleado":
                if (!await permisos.TieneAsync(yo, "empleados", NivelPermiso.Editar, ct))
                    throw new ExcepcionNegocio(403, "Para dar de alta a un empleado necesitas el permiso de editar empleados.");
                var e = alta.Empleado ?? throw new ExcepcionNegocio(400, "Faltan los datos del empleado.");
                return (await empleados.CrearAsync(yo, e, ct), null, $"{e.Nombre} {e.Apellidos}".Trim());
            default:
                throw new ExcepcionNegocio(400, "Elige el rol: cliente o uno de los roles de empleado.");
        }
    }
}
