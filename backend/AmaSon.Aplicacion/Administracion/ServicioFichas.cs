using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Administracion;

public sealed record ClienteFicha(
    int Id, string Tipo, string Nombre, string NifCif, string Email, string? Telefono, string? Direccion, string? Ciudad, string? CodigoPostal,
    string ModalidadPago, int? DiaCobro, bool Especial, bool Activo, DateTime FechaAlta, bool TieneCuenta, List<string> FormasPago, int Pedidos);

public sealed record DatosCliente(
    string? Tipo, string? Nombre, string? NifCif, string? Email, string? Telefono, string? Direccion, string? Ciudad, string? CodigoPostal,
    string? ModalidadPago, int? DiaCobro, bool Especial);

public sealed record PeticionActivo(bool Activo);

public sealed record PeticionFormasPago(List<string>? Formas);

public sealed record EmpresaFicha(int Id, string Nombre, string Cif, string Tipo, string? EmailContacto, string? Telefono, bool Activa, int Productos, int Paquetes);

public sealed record DatosEmpresa(string? Nombre, string? Cif, string? EmailContacto, string? Telefono);

public sealed record CategoriaFicha(int Id, string Nombre, int Productos);

public sealed record DatosCategoria(string? Nombre);

public sealed record ProveedorFicha(int Id, string Nombre, string Cif, string? Email, string? Telefono, string? Direccion, bool Activo, int Productos);

public sealed record DatosProveedor(string? Nombre, string? Cif, string? Email, string? Telefono, string? Direccion);

/// <summary>
/// Fichas de clientes, empresas, categorías y proveedores. Dar de baja es desactivar: no se borra nada que tenga historial.
/// Los cambios de datos importantes avisan solos (triggers de alerta).
/// </summary>
public sealed class ServicioFichas(AmasonContext bd)
{
    // ---- Clientes ----

    public async Task<PaginaDe<ClienteFicha>> ClientesAsync(string? texto, string? estado, int pagina, CancellationToken ct = default)
    {
        var q = Clientes();
        if (Validaciones.Limpio(texto) is { } t)
            q = q.Where(c => c.Nombre.Contains(t) || c.NifCif == t.ToUpper() || c.Email.Contains(t));
        q = estado switch
        {
            "especiales" => q.Where(c => c.Especial),
            "baja" => q.Where(c => c.Activo == false),
            "activos" => q.Where(c => c.Activo != false),
            _ => q,
        };
        return await ServicioPedidosAdmin.PaginarAsync(q.OrderBy(c => c.Nombre), pagina, VistaCliente, ct);
    }

    public async Task<ClienteFicha> ClienteAsync(int id, CancellationToken ct = default) =>
        VistaCliente(await Clientes().FirstOrDefaultAsync(c => c.IdCliente == id, ct) ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese cliente."));

    /// <summary>Alta en la oficina (por ejemplo, para un pedido por teléfono). El cliente no tiene cuenta en la web hasta que se registre.</summary>
    public async Task<int> CrearClienteAsync(DatosCliente d, CancellationToken ct = default)
    {
        var c = new Cliente { FechaAlta = DateTime.Now, Activo = true };
        await AplicarAsync(c, d, ct);
        bd.Cliente.Add(c);
        await bd.SaveChangesAsync(ct);
        return c.IdCliente;
    }

    public async Task ModificarClienteAsync(int id, DatosCliente d, CancellationToken ct = default)
    {
        var c = await bd.Cliente.Include(x => x.ClienteFormaPago).FirstOrDefaultAsync(x => x.IdCliente == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese cliente.");
        await AplicarAsync(c, d, ct);
        if (!c.Especial) bd.ClienteFormaPago.RemoveRange(c.ClienteFormaPago);   // sin ser especial no tiene formas especiales
        await bd.SaveChangesAsync(ct);
    }

    public async Task ActivarClienteAsync(int id, bool activo, CancellationToken ct = default)
    {
        var c = await bd.Cliente.FirstOrDefaultAsync(x => x.IdCliente == id, ct) ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese cliente.");
        c.Activo = activo;
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Formas de pago especiales autorizadas. Solo a clientes marcados como especiales.</summary>
    public async Task FormasPagoAsync(int idEmpleado, int id, List<string> formas, CancellationToken ct = default)
    {
        var c = await bd.Cliente.Include(x => x.ClienteFormaPago).FirstOrDefaultAsync(x => x.IdCliente == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese cliente.");
        formas = formas.Distinct().ToList();
        if (formas.Any(f => !ServicioPedidos.FormasEspeciales.Contains(f)))
            throw new ExcepcionNegocio(400, "Las formas de pago especiales son: plazos, fecha indicada y fraccionado.");
        if (formas.Count > 0 && !c.Especial)
            throw new ExcepcionNegocio(409, "Primero marca al cliente como especial.");
        bd.ClienteFormaPago.RemoveRange(c.ClienteFormaPago.Where(f => !formas.Contains(f.FormaPago)));
        foreach (var f in formas.Where(f => c.ClienteFormaPago.All(x => x.FormaPago != f)))
            bd.ClienteFormaPago.Add(new ClienteFormaPago { IdCliente = id, FormaPago = f, AutorizadoPor = idEmpleado, FechaAutorizacion = DateTime.Now });
        await bd.SaveChangesAsync(ct);
    }

    private async Task AplicarAsync(Cliente c, DatosCliente d, CancellationToken ct)
    {
        var tipo = d.Tipo is "particular" or "empresa" ? d.Tipo : throw new ExcepcionNegocio(400, "Elige si es un particular o una empresa.");
        var nombre = Texto(d.Nombre, 150, "el nombre", obligatorio: true)!;
        var nif = d.NifCif?.Trim().ToUpperInvariant() ?? "";
        if (tipo == "particular" ? !Validaciones.EsDniONie(nif) : !Validaciones.EsCif(nif))
            throw new ExcepcionNegocio(400, tipo == "particular" ? "Revisa el DNI o NIE." : "Revisa el CIF.");
        if (!Validaciones.EsEmail(d.Email)) throw new ExcepcionNegocio(400, "Escribe un correo válido.");
        var cp = Validaciones.Limpio(d.CodigoPostal);
        if (cp is not null && !Validaciones.EsCodigoPostal(cp)) throw new ExcepcionNegocio(400, "El código postal no es válido: son 5 cifras, por ejemplo 28013.");
        var modalidad = d.ModalidadPago ?? "inmediato";
        if (modalidad is not ("inmediato" or "acumulado")) throw new ExcepcionNegocio(400, "Elige la modalidad de pago.");
        if (modalidad == "acumulado" && d.DiaCobro is not (>= 1 and <= 31))
            throw new ExcepcionNegocio(400, "Con cobro acumulado, elige el día de cobro (del 1 al 31).");
        if (await bd.Cliente.AnyAsync(x => x.NifCif == nif && x.IdCliente != c.IdCliente, ct))
            throw new ExcepcionNegocio(409, "Ya hay un cliente con ese DNI, NIE o CIF.");

        c.Tipo = tipo;
        c.Nombre = nombre;
        c.NifCif = nif;
        c.Email = d.Email!.Trim();
        c.Telefono = Validaciones.TelefonoLimpio(d.Telefono);
        c.Direccion = Texto(d.Direccion, 255, "la dirección");
        c.Ciudad = Texto(d.Ciudad, 100, "la ciudad");
        c.CodigoPostal = cp;
        c.ModalidadPago = modalidad;
        c.DiaCobro = modalidad == "acumulado" ? (sbyte)d.DiaCobro!.Value : null;
        c.Especial = d.Especial;
    }

    private IQueryable<Cliente> Clientes() => bd.Cliente.AsNoTracking().Include(c => c.ClienteFormaPago).Include(c => c.Pedido);

    private static ClienteFicha VistaCliente(Cliente c) => new(c.IdCliente, c.Tipo, c.Nombre, c.NifCif, c.Email, c.Telefono, c.Direccion, c.Ciudad,
        c.CodigoPostal, c.ModalidadPago, c.DiaCobro, c.Especial, c.Activo != false, c.FechaAlta, c.IdUsuario is not null,
        c.ClienteFormaPago.Select(f => f.FormaPago).OrderBy(f => f).ToList(), c.Pedido.Count);

    // ---- Empresas ----

    public async Task<List<EmpresaFicha>> EmpresasAsync(CancellationToken ct = default) =>
        await bd.Empresa.AsNoTracking().OrderBy(e => e.Tipo).ThenBy(e => e.Nombre)
            .Select(e => new EmpresaFicha(e.IdEmpresa, e.Nombre, e.Cif, e.Tipo, e.EmailContacto, e.Telefono, e.Activa != false, e.Producto.Count, e.Paquete.Count))
            .ToListAsync(ct);

    /// <summary>Alta de una empresa colaboradora (la propia ya existe y es única).</summary>
    public async Task<int> CrearEmpresaAsync(DatosEmpresa d, CancellationToken ct = default)
    {
        var e = new Empresa { Tipo = "colaboradora", Activa = true };
        await AplicarAsync(e, d, ct);
        bd.Empresa.Add(e);
        await bd.SaveChangesAsync(ct);
        return e.IdEmpresa;
    }

    public async Task ModificarEmpresaAsync(int id, DatosEmpresa d, CancellationToken ct = default)
    {
        var e = await bd.Empresa.FirstOrDefaultAsync(x => x.IdEmpresa == id, ct) ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa empresa.");
        await AplicarAsync(e, d, ct);
        await bd.SaveChangesAsync(ct);
    }

    public async Task ActivarEmpresaAsync(int id, bool activa, CancellationToken ct = default)
    {
        var e = await bd.Empresa.FirstOrDefaultAsync(x => x.IdEmpresa == id, ct) ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa empresa.");
        if (e.Tipo == "propia" && !activa) throw new ExcepcionNegocio(409, "La empresa propia no se puede dar de baja.");
        e.Activa = activa;
        await bd.SaveChangesAsync(ct);
    }

    private async Task AplicarAsync(Empresa e, DatosEmpresa d, CancellationToken ct)
    {
        var cif = d.Cif?.Trim().ToUpperInvariant() ?? "";
        if (!Validaciones.EsCif(cif)) throw new ExcepcionNegocio(400, "Revisa el CIF.");
        var email = Validaciones.Limpio(d.EmailContacto);
        if (email is not null && !Validaciones.EsEmail(email)) throw new ExcepcionNegocio(400, "Escribe un correo válido.");
        if (await bd.Empresa.AnyAsync(x => x.Cif == cif && x.IdEmpresa != e.IdEmpresa, ct))
            throw new ExcepcionNegocio(409, "Ya hay una empresa con ese CIF.");
        e.Nombre = Texto(d.Nombre, 150, "el nombre", obligatorio: true)!;
        e.Cif = cif;
        e.EmailContacto = email;
        e.Telefono = Validaciones.TelefonoLimpio(d.Telefono);
    }

    // ---- Categorías ----

    public async Task<List<CategoriaFicha>> CategoriasAsync(CancellationToken ct = default) =>
        await bd.Categoria.AsNoTracking().OrderBy(c => c.Nombre)
            .Select(c => new CategoriaFicha(c.IdCategoria, c.Nombre, c.Producto.Count)).ToListAsync(ct);

    public async Task<int> GuardarCategoriaAsync(int? id, DatosCategoria d, CancellationToken ct = default)
    {
        var nombre = Texto(d.Nombre, 50, "el nombre", obligatorio: true)!;
        if (await bd.Categoria.AnyAsync(c => c.Nombre == nombre && c.IdCategoria != id, ct))
            throw new ExcepcionNegocio(409, "Ya hay una categoría con ese nombre.");
        var c = id is null ? bd.Categoria.Add(new Categoria()).Entity
            : await bd.Categoria.FirstOrDefaultAsync(x => x.IdCategoria == id, ct) ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa categoría.");
        c.Nombre = nombre;
        await bd.SaveChangesAsync(ct);
        return c.IdCategoria;
    }

    /// <summary>Las categorías no tienen baja: solo se borran si no tienen productos.</summary>
    public async Task BorrarCategoriaAsync(int id, CancellationToken ct = default)
    {
        var c = await bd.Categoria.Include(x => x.Producto).FirstOrDefaultAsync(x => x.IdCategoria == id, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado esa categoría.");
        if (c.Producto.Count > 0)
            throw new ExcepcionNegocio(409, $"No se puede borrar: tiene {c.Producto.Count} productos. Cámbialos antes de categoría.");
        bd.Categoria.Remove(c);
        await bd.SaveChangesAsync(ct);
    }

    // ---- Proveedores ----

    public async Task<List<ProveedorFicha>> ProveedoresAsync(CancellationToken ct = default) =>
        await bd.Proveedor.AsNoTracking().OrderBy(p => p.Nombre)
            .Select(p => new ProveedorFicha(p.IdProveedor, p.Nombre, p.Cif, p.Email, p.Telefono, p.Direccion, p.Activo != false, p.Producto.Count))
            .ToListAsync(ct);

    public async Task<int> GuardarProveedorAsync(int? id, DatosProveedor d, CancellationToken ct = default)
    {
        var cif = d.Cif?.Trim().ToUpperInvariant() ?? "";
        if (!Validaciones.EsCif(cif)) throw new ExcepcionNegocio(400, "Revisa el CIF.");
        var email = Validaciones.Limpio(d.Email);
        if (email is not null && !Validaciones.EsEmail(email)) throw new ExcepcionNegocio(400, "Escribe un correo válido.");
        if (await bd.Proveedor.AnyAsync(x => x.Cif == cif && x.IdProveedor != id, ct))
            throw new ExcepcionNegocio(409, "Ya hay un proveedor con ese CIF.");
        var p = id is null ? bd.Proveedor.Add(new Proveedor { Activo = true }).Entity
            : await bd.Proveedor.FirstOrDefaultAsync(x => x.IdProveedor == id, ct) ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese proveedor.");
        p.Nombre = Texto(d.Nombre, 150, "el nombre", obligatorio: true)!;
        p.Cif = cif;
        p.Email = email;
        p.Telefono = Validaciones.TelefonoLimpio(d.Telefono);
        p.Direccion = Texto(d.Direccion, 255, "la dirección");
        await bd.SaveChangesAsync(ct);
        return p.IdProveedor;
    }

    public async Task ActivarProveedorAsync(int id, bool activo, CancellationToken ct = default)
    {
        var p = await bd.Proveedor.FirstOrDefaultAsync(x => x.IdProveedor == id, ct) ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese proveedor.");
        p.Activo = activo;
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Texto limpio con su largo máximo; vacío es null.</summary>
    internal static string? Texto(string? valor, int maximo, string campo, bool obligatorio = false)
    {
        var limpio = Validaciones.Limpio(valor);
        if (limpio is null && obligatorio) throw new ExcepcionNegocio(400, $"Escribe {campo}.");
        if (limpio?.Length > maximo) throw new ExcepcionNegocio(400, $"{char.ToUpper(campo[0])}{campo[1..]} puede tener como mucho {maximo} caracteres.");
        return limpio;
    }
}
