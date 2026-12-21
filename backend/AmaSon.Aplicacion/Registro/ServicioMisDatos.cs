using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Registro;

/// <summary>
/// Datos que el cliente cambia él mismo en Mi cuenta. El NIF/CIF y el correo no: identifican la cuenta.
/// Apellidos solo en los particulares; en las empresas el nombre es la razón social.
/// </summary>
public sealed record MisDatos(
    string Tipo, string Nombre, string? Apellidos, string NifCif, string Email, string? Telefono, string? Direccion, string? Ciudad, string? CodigoPostal);

public sealed record PeticionMisDatos(string? Nombre, string? Apellidos, string? Telefono, string? Direccion, string? Ciudad, string? CodigoPostal);

public sealed class ServicioMisDatos(AmasonContext bd)
{
    public async Task<MisDatos> LeerAsync(int yo, CancellationToken ct = default)
    {
        var c = await ClienteAsync(yo, ct);
        return new MisDatos(c.Tipo, c.IdUsuarioNavigation!.Nombre, c.IdUsuarioNavigation.Apellidos, c.NifCif, c.Email, c.Telefono,
            c.Direccion, c.Ciudad, c.CodigoPostal);
    }

    /// <summary>Guarda los datos en la cuenta, en el cliente y en su dirección principal, para que el próximo pedido ya los use.</summary>
    public async Task<MisDatos> GuardarAsync(int yo, PeticionMisDatos p, CancellationToken ct = default)
    {
        var c = await ClienteAsync(yo, ct);
        var empresa = c.Tipo == "empresa";
        var nombre = ServicioFichas.Texto(p.Nombre, 100, empresa ? "la razón social" : "tu nombre", obligatorio: true)!;
        var apellidos = empresa ? null : ServicioFichas.Texto(p.Apellidos, 150, "tus apellidos", obligatorio: true);
        var telefono = Validaciones.TelefonoLimpio(p.Telefono);
        var direccion = ServicioFichas.Texto(p.Direccion, 255, "la dirección", obligatorio: true)!;
        var ciudad = ServicioFichas.Texto(p.Ciudad, 100, "la ciudad", obligatorio: true)!;
        if (!Validaciones.EsCodigoPostal(p.CodigoPostal))
            throw new ExcepcionNegocio(400, "El código postal no es válido: son 5 cifras, por ejemplo 28013.");
        var cp = p.CodigoPostal!.Trim();

        var u = c.IdUsuarioNavigation!;
        u.Nombre = nombre;
        u.Apellidos = apellidos;
        u.Telefono = telefono;
        c.Nombre = apellidos is null ? nombre : $"{nombre} {apellidos}";
        c.Telefono = telefono;
        c.Direccion = direccion;
        c.Ciudad = ciudad;
        c.CodigoPostal = cp;
        var principal = c.DireccionNavigation.FirstOrDefault(d => d.Principal);
        if (principal is null)
            c.DireccionNavigation.Add(new Direccion { Direccion1 = direccion, Ciudad = ciudad, CodigoPostal = cp, Principal = true });
        else
        {
            principal.Direccion1 = direccion;
            principal.Ciudad = ciudad;
            principal.CodigoPostal = cp;
        }
        await bd.SaveChangesAsync(ct);
        return new MisDatos(c.Tipo, nombre, apellidos, c.NifCif, c.Email, telefono, direccion, ciudad, cp);
    }

    private async Task<Cliente> ClienteAsync(int yo, CancellationToken ct) =>
        await bd.Cliente.Include(c => c.IdUsuarioNavigation).Include(c => c.DireccionNavigation).FirstOrDefaultAsync(c => c.IdUsuario == yo, ct)
        ?? throw new ExcepcionNegocio(404, "Tu cuenta no es de cliente.");
}
