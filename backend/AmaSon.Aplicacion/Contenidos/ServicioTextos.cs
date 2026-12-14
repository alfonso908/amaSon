using AmaSon.Aplicacion.Comun;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Contenidos;

public sealed record IdiomaVista(string Codigo, string Nombre, bool PorDefecto);

public sealed record PeticionIdioma(string Codigo);

/// <summary>
/// Textos de las pantallas (tabla texto, v10). La web los pide todos de una vez en el idioma elegido;
/// si falta la traducción, la vista v_texto pone el del idioma por defecto.
/// </summary>
public sealed class ServicioTextos(AmasonContext bd)
{
    public Task<List<IdiomaVista>> IdiomasAsync(CancellationToken ct = default) =>
        bd.Idioma.AsNoTracking().Where(i => i.Activo != false)
            .OrderByDescending(i => i.PorDefecto).ThenBy(i => i.Nombre)
            .Select(i => new IdiomaVista(i.Codigo, i.Nombre, i.PorDefecto))
            .ToListAsync(ct);

    /// <summary>Clave y texto. Con un idioma que no existe o no está activo, los del idioma por defecto.</summary>
    public async Task<Dictionary<string, string>> TextosAsync(string? codigo, CancellationToken ct = default)
    {
        var idioma = await bd.Idioma.Where(i => i.Activo != false && i.Codigo == codigo).Select(i => i.Codigo).FirstOrDefaultAsync(ct)
                     ?? await bd.Idioma.Where(i => i.PorDefecto).Select(i => i.Codigo).FirstAsync(ct);
        var filas = await bd.VTexto.AsNoTracking().Where(t => t.Idioma == idioma).Select(t => new { t.Clave, t.Valor }).ToListAsync(ct);
        return filas.ToDictionary(t => t.Clave, t => t.Valor);
    }

    /// <summary>El idioma del usuario: lo usan sus avisos y los errores que le devuelve la base de datos.</summary>
    public async Task CambiarIdiomaAsync(int idUsuario, string? codigo, CancellationToken ct = default)
    {
        var id = await bd.Idioma.Where(i => i.Activo != false && i.Codigo == codigo).Select(i => (int?)i.IdIdioma).FirstOrDefaultAsync(ct)
                 ?? throw new ExcepcionNegocio(400, "Ese idioma no está disponible.");
        await bd.Usuario.Where(u => u.IdUsuario == idUsuario).ExecuteUpdateAsync(u => u.SetProperty(x => x.IdIdioma, id), ct);
    }
}
