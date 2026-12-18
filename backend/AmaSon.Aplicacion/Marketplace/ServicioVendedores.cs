using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Registro;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Marketplace;

/// <param name="Estado">Null si todavía no lo ha pedido (la dirección es entonces la de su cuenta, para no escribirla otra vez).</param>
/// <param name="Activa">False si está aprobada pero la oficina ha dado de baja a la empresa: no puede vender.</param>
public sealed record MiSolicitudVenta(
    string? Estado, string? Descripcion, string? Direccion, string? Ciudad, string? CodigoPostal, DateTime? Fecha, string? MotivoRechazo, bool Activa);

public sealed record PeticionVenta(string? Descripcion, string? Direccion, string? Ciudad, string? CodigoPostal);

public sealed record PeticionRechazo(string? Motivo);

/// <param name="Descripcion">Qué quiere vender. Null si solo es una cuenta de empresa que espera que la aprueben.</param>
/// <param name="Vinculada">Empresa colaboradora con ese CIF que ya existe: al aprobar, la cuenta verá también sus paquetes.</param>
public sealed record VendedorFicha(
    int Id, string Nombre, string Cif, string Email, string? Telefono, string? Descripcion, string Direccion, string Estado, DateTime FechaSolicitud,
    DateTime? FechaRevision, string? RevisadoPor, string? MotivoRechazo, string? Vinculada, int Productos);

/// <summary>
/// Alta de empresas en el marketplace: la cuenta de empresa lo pide, la oficina lo aprueba o lo rechaza, y solo las
/// aprobadas (y con la empresa activa) pueden vender.
/// </summary>
public sealed class ServicioVendedores(AmasonContext bd, ServicioRegistro registro)
{
    public static readonly string[] Estados = ["pendiente", "aprobada", "rechazada"];

    public async Task<MiSolicitudVenta> MiaAsync(int yo, CancellationToken ct = default)
    {
        var c = await CuentaAsync(yo, ct);
        return c.Vendedor is { } v
            ? new MiSolicitudVenta(v.Estado, v.Descripcion, v.DireccionAlmacen, v.CiudadAlmacen, v.CpAlmacen, v.FechaSolicitud, v.MotivoRechazo,
                c.Empresa?.Activa != false)
            : new MiSolicitudVenta(null, null, c.Direccion, c.Ciudad, c.CodigoPostal, null, null, true);
    }

    /// <summary>Pide vender en la tienda. Una solicitud rechazada se puede corregir y volver a enviar.</summary>
    public async Task SolicitarAsync(int yo, PeticionVenta p, CancellationToken ct = default)
    {
        var c = await CuentaAsync(yo, ct);
        if (c.Vendedor?.Estado is "pendiente") throw new ExcepcionNegocio(409, "Ya has enviado la solicitud. Te responderemos pronto.");
        if (c.Vendedor?.Estado is "aprobada") throw new ExcepcionNegocio(409, "Tu empresa ya puede vender en amaSón.");
        var descripcion = ServicioFichas.Texto(p.Descripcion, 1000, "qué quieres vender", obligatorio: true)!;
        var direccion = ServicioFichas.Texto(p.Direccion, 255, "la dirección de tu almacén", obligatorio: true)!;
        var ciudad = ServicioFichas.Texto(p.Ciudad, 100, "la ciudad", obligatorio: true)!;
        if (!Validaciones.EsCodigoPostal(p.CodigoPostal)) throw new ExcepcionNegocio(400, "El código postal no es válido: son 5 cifras, por ejemplo 28013.");

        var v = c.Vendedor ?? bd.Vendedor.Add(new Vendedor { IdCliente = c.IdCliente }).Entity;
        v.Descripcion = descripcion;
        v.DireccionAlmacen = direccion;
        v.CiudadAlmacen = ciudad;
        v.CpAlmacen = p.CodigoPostal!.Trim();
        v.Estado = "pendiente";
        v.FechaSolicitud = DateTime.Now;
        v.MotivoRechazo = null;
        v.FechaRevision = null;
        v.RevisadoPor = null;
        await registro.AvisarOficinaAsync(c.Nombre, quiereVender: true, ct);
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>Cuentas de empresa que no han pedido vender y que la oficina todavía no ha unido a su empresa: no ven sus paquetes.</summary>
    internal static IQueryable<Cliente> CuentasPorAprobar(AmasonContext bd) =>
        bd.Cliente.Where(c => c.Tipo == "empresa" && c.IdUsuario != null && c.Activo != false && c.Vendedor == null && c.Empresa == null);

    /// <summary>Las solicitudes para vender y, con las pendientes, las cuentas de empresa por aprobar.</summary>
    public async Task<List<VendedorFicha>> ListarAsync(string? estado, CancellationToken ct = default)
    {
        var todos = string.IsNullOrEmpty(estado);
        if (!todos && !Estados.Contains(estado)) throw new ExcepcionNegocio(400, "El estado no es válido.");
        var lista = await bd.Vendedor.AsNoTracking().Where(v => todos || v.Estado == estado)
            .OrderBy(v => v.Estado == "pendiente" ? 0 : 1).ThenByDescending(v => v.FechaSolicitud)
            .Select(v => new
            {
                V = v, C = v.IdClienteNavigation,
                Quien = v.RevisadoPorNavigation == null ? null : v.RevisadoPorNavigation.IdUsuarioNavigation.Nombre + " " + (v.RevisadoPorNavigation.IdUsuarioNavigation.Apellidos ?? ""),
                Vinculada = bd.Empresa.Where(e => e.Cif == v.IdClienteNavigation.NifCif && e.IdCliente == null).Select(e => e.Nombre).FirstOrDefault(),
                Productos = bd.Producto.Count(p => p.IdEmpresaNavigation.IdCliente == v.IdCliente && p.Precio != null && p.Activo != false),
            }).ToListAsync(ct);
        var cuentas = !todos && estado != "pendiente" ? [] : await CuentasPorAprobar(bd).AsNoTracking().OrderByDescending(c => c.FechaAlta)
            .Select(c => new VendedorFicha(c.IdCliente, c.Nombre, c.NifCif, c.Email, c.Telefono, null, c.Direccion + ", " + c.CodigoPostal + " " + c.Ciudad,
                "pendiente", c.FechaAlta, null, null, null,
                bd.Empresa.Where(e => e.Cif == c.NifCif && e.IdCliente == null).Select(e => e.Nombre).FirstOrDefault(), 0)).ToListAsync(ct);
        return cuentas.Concat(lista.Select(x => new VendedorFicha(x.V.IdCliente, x.C.Nombre, x.C.NifCif, x.C.Email, x.C.Telefono, x.V.Descripcion,
            $"{x.V.DireccionAlmacen}, {x.V.CpAlmacen} {x.V.CiudadAlmacen}", x.V.Estado, x.V.FechaSolicitud, x.V.FechaRevision, x.Quien?.Trim(),
            x.V.MotivoRechazo, x.Vinculada, x.Productos))).ToList();
    }

    /// <summary>
    /// Aprueba la solicitud y une la cuenta con su empresa (la da de alta como colaboradora si no existe).
    /// Si la empresa no ha pedido vender, solo la une: verá sus paquetes, pero no podrá publicar productos.
    /// </summary>
    public async Task AprobarAsync(int id, int yo, CancellationToken ct = default)
    {
        if (await CuentasPorAprobar(bd).Where(c => c.IdCliente == id).Select(c => c.NifCif).FirstOrDefaultAsync(ct) is { } cif)
        {
            await registro.VincularEmpresaAsync(cif, ct);
            return;
        }
        var v = await SolicitudAsync(id, ct);
        if (v.Estado == "aprobada") throw new ExcepcionNegocio(409, "Esta empresa ya está aprobada.");
        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        if (!await bd.Empresa.AnyAsync(e => e.IdCliente == id, ct))
            await registro.VincularEmpresaAsync(v.IdClienteNavigation.NifCif, ct);
        Revisar(v, "aprobada", null, yo);
        await Tienda.AvisosEmpresa.SolicitudAsync(bd, id, true, null, ct);
        await bd.SaveChangesAsync(ct);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
    }

    public async Task RechazarAsync(int id, PeticionRechazo p, int yo, CancellationToken ct = default)
    {
        var v = await SolicitudAsync(id, ct);
        if (v.Estado != "pendiente")
            throw new ExcepcionNegocio(409, "Solo se pueden rechazar las solicitudes pendientes. Para que una empresa deje de vender, dale de baja en Empresas.");
        Revisar(v, "rechazada", ServicioFichas.Texto(p.Motivo, 255, "el motivo", obligatorio: true), yo);
        await Tienda.AvisosEmpresa.SolicitudAsync(bd, id, false, v.MotivoRechazo, ct);
        await bd.SaveChangesAsync(ct);
    }

    private static void Revisar(Vendedor v, string estado, string? motivo, int yo)
    {
        v.Estado = estado;
        v.MotivoRechazo = motivo;
        v.FechaRevision = DateTime.Now;
        v.RevisadoPor = yo;
    }

    private async Task<Vendedor> SolicitudAsync(int id, CancellationToken ct) =>
        await bd.Vendedor.Include(v => v.IdClienteNavigation).FirstOrDefaultAsync(v => v.IdCliente == id, ct)
        ?? throw new ExcepcionNegocio(404, "No existe esa solicitud.");

    private async Task<Cliente> CuentaAsync(int yo, CancellationToken ct) =>
        await bd.Cliente.Include(c => c.Vendedor).Include(c => c.Empresa)
            .FirstOrDefaultAsync(c => c.IdUsuario == yo && c.Tipo == "empresa" && c.Activo != false, ct)
        ?? throw new ExcepcionNegocio(403, "Solo las cuentas de empresa pueden vender en amaSón.");
}
