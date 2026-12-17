using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using AmaSon.Infraestructura.Correo;

namespace AmaSon.Aplicacion.Comun;

/// <summary>
/// El buzón de Gmail de la empresa (v11): por él sale y entra todo el correo de fuera.
/// La dirección está en cuenta_correo (el activo); la contraseña de aplicación, en los secretos de la API.
/// </summary>
public sealed class BuzonEmpresa(AmasonContext bd, IOptions<OpcionesCorreo> opciones)
{
    public Task<CuentaCorreo?> ActivoAsync(CancellationToken ct = default) =>
        bd.CuentaCorreo.FirstOrDefaultAsync(c => c.Activa == true, ct);

    /// <summary>El buzón activo y su contraseña. Si falta alguno, no se puede hablar con Gmail.</summary>
    public async Task<(CuentaCorreo Cuenta, string Password)> ParaGmailAsync(CancellationToken ct = default)
    {
        var cuenta = await ActivoAsync(ct) ?? throw new ExcepcionNegocio(503, "La empresa no tiene un buzón de correo activo.");
        var password = opciones.Value.PasswordApp?.Replace(" ", "");   // Google la muestra en grupos de 4
        if (string.IsNullOrEmpty(password))
            throw new ExcepcionNegocio(503, "Falta la contraseña de aplicación del buzón de empresa en la configuración de la API.");
        return (cuenta, password);
    }

    /// <summary>Igual que fn_direccion_externa: amason.empresa@gmail.com + "juan" → amason.empresa+juan@gmail.com.</summary>
    public static string DireccionExterna(string buzon, string etiqueta)
    {
        var arroba = buzon.IndexOf('@');
        return $"{buzon[..arroba]}+{etiqueta}{buzon[arroba..]}";
    }

    /// <summary>La etiqueta de una dirección del buzón (amason.empresa+juan@gmail.com → juan), o null si no es del buzón.</summary>
    public static string? Etiqueta(string buzon, string direccion)
    {
        var b = buzon.ToLowerInvariant();
        var d = direccion.Trim().ToLowerInvariant();
        var arroba = b.IndexOf('@');
        var prefijo = b[..arroba] + "+";
        var dominio = b[arroba..];
        if (!d.EndsWith(dominio) || !d.StartsWith(prefijo)) return null;
        var etiqueta = d[prefijo.Length..^dominio.Length];
        return etiqueta.Length > 0 ? etiqueta : null;
    }
}
