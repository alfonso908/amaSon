using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Permisos;

public sealed record PermisoUsuario(string Codigo, string Modulo, string Nivel);

/// <summary>Permisos reales de cada usuario (usuario_permiso). rol_permiso es solo una plantilla.</summary>
public sealed class ServicioPermisos(AmasonContext bd)
{
    public async Task<List<PermisoUsuario>> DeUsuarioAsync(int idUsuario, CancellationToken ct = default) =>
        await bd.UsuarioPermiso
            .Where(up => up.IdUsuario == idUsuario)
            .OrderBy(up => up.IdPermisoNavigation.Modulo).ThenBy(up => up.IdPermisoNavigation.Codigo)
            .Select(up => new PermisoUsuario(up.IdPermisoNavigation.Codigo, up.IdPermisoNavigation.Modulo, up.Nivel))
            .ToListAsync(ct);

    /// <summary>True si el usuario está activo y tiene el permiso con, al menos, ese nivel.</summary>
    public async Task<bool> TieneAsync(int idUsuario, string codigo, NivelPermiso requerido, CancellationToken ct = default)
    {
        var nivel = await bd.UsuarioPermiso
            .Where(up => up.IdUsuario == idUsuario
                         && up.IdPermisoNavigation.Codigo == codigo
                         && up.IdUsuarioNavigation.Activo != false)
            .Select(up => up.Nivel)
            .FirstOrDefaultAsync(ct);
        return nivel is not null && NivelesPermiso.Suficiente(NivelesPermiso.Desde(nivel), requerido);
    }
}
