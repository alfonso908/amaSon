using AmaSon.Aplicacion.Comun;
using AmaSon.Infraestructura.Datos;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Contenidos;

public sealed record IdiomaVista(string Codigo, string Nombre, bool PorDefecto);

public sealed record PeticionIdioma(string Codigo);

/// <summary>
/// Textos de las pantallas (tabla texto, v10). La web los pide todos de una vez en el idioma elegido;
/// si falta la traducción, la vista v_texto pone el del idioma por defecto. Si la clave ni siquiera está en la
/// base (se añadió a textos.sql y aún no se ha cargado), sale de la copia de textos.sql que lleva la API,
/// para que en pantalla nunca se vea la clave.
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
        var textos = filas.ToDictionary(t => t.Clave, t => t.Valor);
        foreach (var (clave, (es, en)) in DelArchivo.Value)
            textos.TryAdd(clave, idioma == "en" ? en : es);
        return textos;
    }

    // Filas (clave, pantalla, tipo, español, inglés) de database/textos.sql; las comillas van dobladas
    private static readonly Regex Fila = new(@"^\s*\(\s*'([a-z0-9_]+\.[a-z0-9_.]+)'\s*,\s*'(?:[^']|'')*'\s*,\s*'(?:[^']|'')*'\s*,\s*'((?:[^']|'')*)'\s*,\s*'((?:[^']|'')*)'\s*\)", RegexOptions.Multiline);

    public static readonly Lazy<Dictionary<string, (string Es, string En)>> DelArchivo = new(() =>
    {
        using var flujo = typeof(ServicioTextos).Assembly.GetManifestResourceStream("textos.sql");
        if (flujo is null) return [];
        var sql = new StreamReader(flujo).ReadToEnd();
        var textos = new Dictionary<string, (string, string)>();
        foreach (Match m in Fila.Matches(sql))
            textos.TryAdd(m.Groups[1].Value, (m.Groups[2].Value.Replace("''", "'"), m.Groups[3].Value.Replace("''", "'")));
        return textos;
    });

    /// <summary>El idioma del usuario: lo usan sus avisos y los errores que le devuelve la base de datos.</summary>
    public async Task CambiarIdiomaAsync(int idUsuario, string? codigo, CancellationToken ct = default)
    {
        var id = await bd.Idioma.Where(i => i.Activo != false && i.Codigo == codigo).Select(i => (int?)i.IdIdioma).FirstOrDefaultAsync(ct)
                 ?? throw new ExcepcionNegocio(400, "Ese idioma no está disponible.");
        await bd.Usuario.Where(u => u.IdUsuario == idUsuario).ExecuteUpdateAsync(u => u.SetProperty(x => x.IdIdioma, id), ct);
    }
}
