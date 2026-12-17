using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Correo;

public static class TipoDestinatario
{
    public const string Pertenece = "pertenece";
    public const string EnLista = "en_lista";
    public const string NoPertenece = "no_pertenece";
}

/// <param name="ParecidoA">Correo de un trabajador al que se parece mucho esta dirección sin serlo (juan.amas0n → juan.amason).</param>
public sealed record DestinatarioComprobado(
    string Email, string? Nombre, string Tipo, bool PuedeEnviar, string? Motivo, string? ParecidoA,
    int? IdUsuario = null, int? IdContacto = null)
{
    public bool Externo => Tipo == TipoDestinatario.EnLista;
}

/// <summary>
/// Decide a quién se puede escribir. Nunca por la forma de la dirección: todo se mira en la base de datos.
/// Los triggers de mensaje_destinatario lo vuelven a comprobar al guardar.
/// </summary>
public sealed class ServicioDestinatarios(AmasonContext bd, ServicioPermisos permisos)
{
    public async Task<List<DestinatarioComprobado>> ComprobarAsync(int idRemitente, IEnumerable<string> direcciones, CancellationToken ct = default)
    {
        var lista = direcciones.Select(d => d.Trim()).Where(d => d != "").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var bases = lista.Select(ServicioAutenticacion.CorreoBase).OfType<string>().ToList();
        var puedeFuera = await permisos.TieneAsync(idRemitente, "correo_externo", NivelPermiso.Leer, ct);

        var empleados = await bd.Usuario.AsNoTracking()
            .Where(u => u.EmailBase != null && bases.Contains(u.EmailBase) && u.Empleado != null)
            .Select(u => new { u.IdUsuario, u.EmailBase, u.Nombre, u.Apellidos, u.Activo, u.TipoEmail })
            .ToListAsync(ct);
        var contactos = await bd.ContactoExterno.AsNoTracking().Where(c => bases.Contains(c.EmailBase!)).ToListAsync(ct);
        var correosEmpleados = await CorreosEmpleadosAsync(ct);

        var resultado = new List<DestinatarioComprobado>();
        foreach (var direccion in lista)
        {
            var b = ServicioAutenticacion.CorreoBase(direccion);
            if (b is null)
            {
                resultado.Add(new(direccion, null, TipoDestinatario.NoPertenece, false, "No es una dirección de correo válida.", null));
                continue;
            }
            var parecido = Parecidos.Buscar(b, correosEmpleados);
            if (empleados.FirstOrDefault(e => e.EmailBase == b) is { } e)
            {
                var nombre = $"{e.Nombre} {e.Apellidos}".Trim();
                resultado.Add(e.Activo != false && e.TipoEmail == "corporativo"
                    ? new(b, nombre, TipoDestinatario.Pertenece, true, null, null, IdUsuario: e.IdUsuario)
                    : new(b, nombre, TipoDestinatario.NoPertenece, false, $"{nombre} ya no tiene activa su cuenta de amaSón.", null));
            }
            else if (contactos.FirstOrDefault(c => c.EmailBase == b) is { } c)
            {
                resultado.Add(c.Estado == "aprobado"
                    ? new(c.Email, c.Nombre, TipoDestinatario.EnLista, puedeFuera,
                        puedeFuera ? null : "No tienes permiso para escribir fuera de la empresa.", parecido, IdContacto: c.IdContactoExterno)
                    : new(b, c.Nombre, TipoDestinatario.NoPertenece, false, c.Estado switch
                    {
                        "pendiente" => "Está pendiente de aprobar en la lista de confianza.",
                        "rechazado" => "Administración lo rechazó en la lista de confianza.",
                        _ => "Se quitó de la lista de confianza."
                    }, parecido));
            }
            else
                resultado.Add(new(b, null, TipoDestinatario.NoPertenece, false, "No es de la empresa ni está en la lista de confianza.", parecido));
        }
        return resultado;
    }

    /// <summary>Trabajadores con correo activo y contactos aprobados cuyo nombre o correo contiene el texto.</summary>
    public async Task<List<DestinatarioComprobado>> SugerirAsync(int idRemitente, string texto, CancellationToken ct = default)
    {
        texto = texto.Trim();
        if (texto.Length < 2) return [];
        var empleados = await bd.Usuario.AsNoTracking()
            .Where(u => u.Empleado != null && u.Activo != false && u.TipoEmail == "corporativo"
                        && (u.Nombre.Contains(texto) || (u.Apellidos ?? "").Contains(texto) || (u.Email ?? "").Contains(texto)))
            .OrderBy(u => u.Nombre).Take(8).Select(u => u.EmailBase!).ToListAsync(ct);
        var contactos = await bd.ContactoExterno.AsNoTracking()
            .Where(c => c.Estado == "aprobado" && (c.Email.Contains(texto) || (c.Nombre ?? "").Contains(texto)))
            .OrderBy(c => c.Nombre).Take(8).Select(c => c.Email).ToListAsync(ct);
        return await ComprobarAsync(idRemitente, empleados.Concat(contactos), ct);
    }

    /// <summary>Igual que fn_puede_correo_externo: cuenta amaSón activa y permiso para escribir fuera.</summary>
    public IQueryable<Usuario> ConCorreoExterno() => bd.Usuario.Where(u => u.Empleado != null && u.Activo != false
        && u.TipoEmail == "corporativo" && u.UsuarioPermisoIdUsuarioNavigation.Any(p => p.IdPermisoNavigation.Codigo == "correo_externo"));

    /// <summary>Correos con los que comparar para avisar de imitaciones: las cuentas amaSón y sus direcciones del buzón.</summary>
    public async Task<List<string>> CorreosEmpleadosAsync(CancellationToken ct = default) =>
        (await bd.Usuario.AsNoTracking().Where(u => u.Empleado != null && u.EmailBase != null).Select(u => u.EmailBase!).ToListAsync(ct))
        .Concat(await bd.CuentaCorreo.AsNoTracking().Where(c => c.EmailBase != null).Select(c => c.Email).ToListAsync(ct)).ToList();
}

/// <summary>Direcciones que imitan a la de un trabajador: cambian una o dos letras, o usan 0 por o, 1 por l...</summary>
public static class Parecidos
{
    public static string? Buscar(string email, IEnumerable<string> correosEmpleados)
    {
        var dir = email.ToLowerInvariant();
        foreach (var empleado in correosEmpleados)
        {
            if (empleado == dir) return null;   // es el de verdad
            if (Normalizar(empleado) == Normalizar(dir)) return empleado;
            var (local, dominio) = Partes(dir);
            var (localEmp, dominioEmp) = Partes(empleado);
            if (dominio == dominioEmp && localEmp.Length >= 6 && Distancia(local, localEmp) <= 2) return empleado;
        }
        return null;
    }

    private static (string Local, string Dominio) Partes(string email)
    {
        var arroba = email.IndexOf('@');
        return arroba < 0 ? (email, "") : (email[..arroba], email[(arroba + 1)..]);
    }

    private static string Normalizar(string email) => email.ToLowerInvariant()
        .Replace("rn", "m").Replace("vv", "w").Replace('0', 'o').Replace('1', 'l').Replace('3', 'e').Replace('5', 's').Replace(".", "");

    private static int Distancia(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
            for (var j = 1; j <= b.Length; j++)
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
        return d[a.Length, b.Length];
    }
}
