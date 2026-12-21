using System.Text.Json;
using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Geo;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Registro;

/// <param name="Tipo">particular, empresa o proveedor: una empresa que además pide vender en la tienda al registrarse.</param>
/// <param name="Descripcion">Qué quiere vender. Solo los proveedores.</param>
public sealed record PeticionRegistroCliente(
    string Tipo, string Nombre, string? Apellidos, string NifCif, string Email, string Password,
    string? Telefono, string Direccion, string Ciudad, string CodigoPostal, string? Provincia, bool AceptaPrivacidad = false,
    string? Descripcion = null);

public sealed record PeticionRegistroPunto(
    string NombreComercial, string Cif, string Email, string Password, string Telefono,
    string Direccion, string Ciudad, string CodigoPostal, string Horario, bool AceptaPrivacidad = false);

/// <summary>
/// Alta de clientes (particulares o empresas) y solicitudes de punto de recogida, siempre con correo personal.
/// Las empresas colaboradoras y los trabajadores no se registran solos.
/// </summary>
public sealed class ServicioRegistro(AmasonContext bd, IPasswordHasher<Usuario> hasher, GeocodificadorNominatim geo)
{
    public const string RolCliente = "Cliente";
    public const string RolPunto = "PuntoRecogida";

    /// <param name="desdeOficina">Lo da de alta un trabajador: no acepta la privacidad por él y tendrá que cambiar la contraseña al entrar.</param>
    public async Task<int> RegistrarClienteAsync(PeticionRegistroCliente p, CancellationToken ct = default, bool desdeOficina = false)
    {
        var tipo = p.Tipo?.Trim().ToLowerInvariant();
        var esProveedor = tipo == "proveedor";
        if (esProveedor) tipo = "empresa";
        if (tipo is not ("particular" or "empresa"))
            throw new ExcepcionNegocio(400, "Elige si te registras como particular, como empresa o como proveedor.");
        var nif = p.NifCif?.Trim().ToUpperInvariant() ?? "";
        if (tipo == "particular" && !Validaciones.EsDniONie(nif))
            throw new ExcepcionNegocio(400, "El DNI o NIE no es válido. Revisa los números y la letra.");
        if (tipo == "empresa" && !Validaciones.EsCif(nif))
            throw new ExcepcionNegocio(400, "El CIF no es válido. Debe tener una letra, 7 números y un carácter de control.");
        var nombre = Obligatorio(p.Nombre, tipo == "empresa" ? "la razón social" : "tu nombre", 100);
        var apellidos = tipo == "particular" ? Obligatorio(p.Apellidos, "tus apellidos", 150) : null;
        var telefono = Validaciones.TelefonoLimpio(p.Telefono);
        ValidarDireccion(p.Direccion, p.Ciudad, p.CodigoPostal);
        var descripcion = esProveedor ? Obligatorio(p.Descripcion, "qué quieres vender", 1000) : null;
        var email = await ValidarAccesoAsync(p.Email, p.Password, ct);

        if (await bd.Cliente.AnyAsync(c => c.NifCif == nif, ct))
            throw new ExcepcionNegocio(409, "Ya hay un cliente registrado con ese NIF o CIF.");
        if (tipo == "particular" && await bd.Usuario.AnyAsync(u => u.Dni == nif, ct))
            throw new ExcepcionNegocio(409, "Ya hay una cuenta con ese DNI o NIE.");

        if (!desdeOficina) ExigirPrivacidad(p.AceptaPrivacidad);
        var usuario = NuevoUsuario(email, p.Password, nombre, apellidos, telefono, await IdRolAsync(RolCliente, ct));
        usuario.Dni = tipo == "particular" ? nif : null;
        if (desdeOficina)
        {
            usuario.FechaAceptacionPrivacidad = null;   // la acepta él al entrar, no quien le da de alta
            usuario.DebeCambiarPassword = true;
        }
        var cliente = new Cliente
        {
            IdUsuarioNavigation = usuario,
            Tipo = tipo,
            Nombre = apellidos is null ? nombre : $"{nombre} {apellidos}",
            NifCif = nif,
            Email = email,
            Telefono = usuario.Telefono,
            Direccion = p.Direccion.Trim(),
            Ciudad = p.Ciudad.Trim(),
            CodigoPostal = p.CodigoPostal.Trim(),
            ModalidadPago = "inmediato",
            FechaAlta = DateTime.Now
        };
        cliente.DireccionNavigation.Add(new Direccion
        {
            Direccion1 = p.Direccion.Trim(),
            Ciudad = p.Ciudad.Trim(),
            CodigoPostal = p.CodigoPostal.Trim(),
            Provincia = Validaciones.Limpio(p.Provincia),
            Principal = true
        });
        // Igual que si la pidiera después en «Vender en amaSón»: la oficina la aprueba o la rechaza
        if (descripcion is not null)
            cliente.Vendedor = new Vendedor
            {
                Descripcion = descripcion, DireccionAlmacen = cliente.Direccion, CiudadAlmacen = cliente.Ciudad, CpAlmacen = cliente.CodigoPostal,
                Estado = "pendiente", FechaSolicitud = DateTime.Now
            };
        bd.Cliente.Add(cliente);
        if (tipo == "empresa" && !desdeOficina) await AvisarOficinaAsync(nombre, esProveedor, ct);
        await bd.SaveChangesAsync(ct);
        return usuario.IdUsuario;
    }

    public Task AvisarOficinaAsync(string empresa, bool quiereVender, CancellationToken ct) => quiereVender
        ? AvisarAsync("empresas", "alerta.empresa_vender", new { empresa }, $"{empresa} pide vender en la tienda y espera tu aprobación.", ct)
        : AvisarAsync("empresas", "alerta.empresa_nueva", new { empresa }, $"{empresa} se ha registrado como empresa y espera tu aprobación.", ct);

    /// <summary>
    /// Una alerta para cada trabajador que puede aprobar algo (tiene ese permiso para editar), sea del departamento que sea.
    /// No guarda: lo hace quien llama.
    /// </summary>
    private async Task AvisarAsync(string permiso, string clave, object parametros, string mensaje, CancellationToken ct)
    {
        var quienes = await bd.UsuarioPermiso
            .Where(p => p.IdPermisoNavigation.Codigo == permiso && (p.Nivel == "editar" || p.Nivel == "total") && p.IdUsuarioNavigation.Activo != false)
            .Select(p => p.IdUsuario).ToListAsync(ct);
        foreach (var id in quienes)
            bd.Alerta.Add(new Alerta
            {
                // El ENUM de alerta no tiene un tipo para esto y no se toca el esquema
                IdUsuario = id, Tipo = "cambio_datos", Fecha = DateTime.Now,
                ClaveTexto = clave, Parametros = JsonSerializer.Serialize(parametros), Mensaje = mensaje,
            });
    }

    /// <summary>La cuenta de empresa con ese CIF y su empresa colaboradora, si ya está dada de alta.</summary>
    public async Task<(Cliente Cliente, Empresa? Empresa)> CuentaParaVincularAsync(string cif, CancellationToken ct = default)
    {
        var limpio = cif.Trim().ToUpperInvariant();
        var cliente = await bd.Cliente.FirstOrDefaultAsync(c => c.NifCif == limpio && c.Tipo == "empresa" && c.IdUsuario != null, ct)
            ?? throw new ExcepcionNegocio(404, "No hay ninguna cuenta de empresa con ese CIF. Tiene que registrarse antes en la web.");
        if (await bd.Empresa.AnyAsync(e => e.IdCliente == cliente.IdCliente, ct))
            throw new ExcepcionNegocio(409, "Esa cuenta ya está vinculada a una empresa.");
        var empresa = await bd.Empresa.FirstOrDefaultAsync(e => e.Cif == limpio, ct);
        if (empresa?.Tipo == "propia")
            throw new ExcepcionNegocio(409, "Ese CIF es de amaSón, no de una empresa colaboradora.");
        if (empresa?.IdCliente is not null)
            throw new ExcepcionNegocio(409, "Esa empresa ya está vinculada a otra cuenta.");
        return (cliente, empresa);
    }

    /// <summary>Une la cuenta con su empresa colaboradora (la da de alta si no existe). Antes hay que comprobar que la cuenta es suya.</summary>
    public async Task VincularEmpresaAsync(string cif, CancellationToken ct = default)
    {
        var (cliente, empresa) = await CuentaParaVincularAsync(cif, ct);
        if (empresa is null)
        {
            empresa = new Empresa
            {
                Nombre = cliente.Nombre, Cif = cliente.NifCif, Tipo = "colaboradora", EmailContacto = cliente.Email,
                Telefono = cliente.Telefono, Activa = true
            };
            bd.Empresa.Add(empresa);
        }
        empresa.IdCliente = cliente.IdCliente;
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>La solicitud queda pendiente hasta que logística la apruebe o la rechace.</summary>
    /// <param name="desdeOficina">Lo da de alta un trabajador: no acepta la privacidad por él y tendrá que cambiar la contraseña al entrar.</param>
    public async Task<int> SolicitarPuntoAsync(PeticionRegistroPunto p, CancellationToken ct = default, bool desdeOficina = false)
    {
        var cif = p.Cif?.Trim().ToUpperInvariant() ?? "";
        if (!Validaciones.EsCif(cif) && !Validaciones.EsDniONie(cif))
            throw new ExcepcionNegocio(400, "El CIF o NIF del local no es válido.");
        var nombre = Obligatorio(p.NombreComercial, "el nombre del local", 150);
        var telefono = Validaciones.TelefonoLimpio(p.Telefono) ?? throw new ExcepcionNegocio(400, "Falta un teléfono de contacto.");
        var horario = Obligatorio(p.Horario, "el horario de apertura", 100);
        ValidarDireccion(p.Direccion, p.Ciudad, p.CodigoPostal);
        var email = await ValidarAccesoAsync(p.Email, p.Password, ct);
        if (await bd.PuntoColaborador.AnyAsync(pc => pc.Cif == cif, ct))
            throw new ExcepcionNegocio(409, "Ya hay un punto de recogida con ese CIF.");

        var coordenadas = await geo.BuscarAsync(p.Direccion.Trim(), p.CodigoPostal.Trim(), p.Ciudad.Trim(), ct);
        if (!desdeOficina) ExigirPrivacidad(p.AceptaPrivacidad);
        var usuario = NuevoUsuario(email, p.Password, nombre, null, telefono, await IdRolAsync(RolPunto, ct));
        if (desdeOficina)
        {
            usuario.FechaAceptacionPrivacidad = null;
            usuario.DebeCambiarPassword = true;
        }
        bd.PuntoColaborador.Add(new PuntoColaborador
        {
            IdUsuarioNavigation = usuario,
            NombreComercial = nombre,
            Cif = cif,
            Direccion = p.Direccion.Trim(),
            Ciudad = p.Ciudad.Trim(),
            CodigoPostal = p.CodigoPostal.Trim(),
            Latitud = coordenadas?.Latitud,
            Longitud = coordenadas?.Longitud,
            Telefono = telefono,
            Horario = horario,
            Propio = false,
            Activo = true,
            Estado = "pendiente",
            FechaSolicitud = DateTime.Now
        });
        if (!desdeOficina) await AvisarAsync("puntos", "alerta.punto_nuevo", new { punto = nombre }, $"{nombre} pide ser punto de recogida y espera tu aprobación.", ct);
        await bd.SaveChangesAsync(ct);
        return usuario.IdUsuario;
    }

    private async Task<string> ValidarAccesoAsync(string? emailTexto, string? password, CancellationToken ct)
    {
        var email = emailTexto?.Trim().ToLowerInvariant();
        if (!Validaciones.EsEmail(email))
            throw new ExcepcionNegocio(400, "Escribe un correo válido.");
        ServicioAutenticacion.ValidarPassword(password);
        var emailBase = ServicioAutenticacion.CorreoBase(email)!;
        if (await bd.Usuario.AnyAsync(u => u.EmailBase == emailBase, ct))
            throw new ExcepcionNegocio(409, "Ya hay una cuenta con ese correo. Inicia sesión o recupera tu contraseña.");
        return email!;
    }

    private static void ExigirPrivacidad(bool acepta)
    {
        if (!acepta) throw new ExcepcionNegocio(400, "Para registrarte tienes que aceptar la política de privacidad.");
    }

    private Usuario NuevoUsuario(string email, string password, string nombre, string? apellidos, string? telefono, int idRol)
    {
        var u = new Usuario
        {
            Email = email,
            TipoEmail = "personal",
            Nombre = nombre,
            Apellidos = apellidos,
            Telefono = telefono,
            IdRol = idRol,
            Activo = true,
            Validado = false,
            FechaAlta = DateTime.Now,
            FechaAceptacionPrivacidad = DateTime.Now
        };
        u.PasswordHash = hasher.HashPassword(u, password);
        return u;
    }

    private async Task<int> IdRolAsync(string nombre, CancellationToken ct) =>
        await bd.Rol.Where(r => r.Nombre == nombre).Select(r => (int?)r.IdRol).FirstOrDefaultAsync(ct)
        ?? throw new InvalidOperationException($"Falta el rol {nombre} en la base de datos.");

    private static void ValidarDireccion(string? direccion, string? ciudad, string? cp)
    {
        Obligatorio(direccion, "la dirección", 255);
        Obligatorio(ciudad, "la ciudad", 100);
        if (!Validaciones.EsCodigoPostal(cp))
            throw new ExcepcionNegocio(400, "El código postal no es válido: son 5 cifras, por ejemplo 28013.");
    }

    private static string Obligatorio(string? valor, string que, int maximo)
    {
        var v = Validaciones.Limpio(valor) ?? throw new ExcepcionNegocio(400, $"Falta {que}.");
        if (v.Length > maximo)
            throw new ExcepcionNegocio(400, $"{char.ToUpper(que[0])}{que[1..]} no puede tener más de {maximo} caracteres.");
        return v;
    }
}
