using System.Linq.Expressions;
using System.Text;
using AmaSon.Aplicacion.Oficina;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AmaSon.Aplicacion.CajaNegra;

public sealed record EntradaCajaNegra(
    int? IdUsuario, string Accion, string? Tabla, long? IdAfectado, string? Detalle, bool Correcto);

public sealed record FiltroCajaNegra(DateOnly? Desde, DateOnly? Hasta, int? IdUsuario, string? Resultado, int Pagina = 1, int Tamano = 50, string? Tabla = null, string? Accion = null);

public sealed record PersonaCajaNegra(int Id, string Nombre);

/// <summary>Lo que aparece en la caja negra, para elegir por qué filtrar.</summary>
public sealed record OpcionesCajaNegra(List<string> Acciones, List<string> Tablas, List<PersonaCajaNegra> Usuarios);

public sealed record RegistroCajaNegra(
    long Id, DateTime Fecha, int? IdUsuario, string? Usuario, string Accion, string? Tabla, long? IdAfectado, string? Detalle, string Resultado);

/// <summary>Escribe y consulta registro_actividad. La base de datos impide modificarlo o borrarlo.</summary>
public sealed class ServicioCajaNegra(IServiceScopeFactory scopes, ILogger<ServicioCajaNegra> log)
{
    /// <summary>Se guarda con su propio contexto para que un error de la petición no se lleve el registro.</summary>
    public async Task RegistrarAsync(EntradaCajaNegra e)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var bd = scope.ServiceProvider.GetRequiredService<AmasonContext>();
            bd.RegistroActividad.Add(new RegistroActividad
            {
                IdUsuario = e.IdUsuario,
                Accion = Recortar(e.Accion, 50)!,
                TablaAfectada = Recortar(e.Tabla, 50),
                IdAfectado = e.IdAfectado,
                Detalle = e.Detalle,
                Resultado = e.Correcto ? "correcto" : "error",
                Fecha = DateTime.Now
            });
            await bd.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            log.LogError(ex, "No se ha podido escribir en la caja negra: {Accion}", e.Accion);
        }
    }

    /// <summary>shortcut: el CSV lleva como mucho los 50.000 registros más recientes del filtro; con más, acortar las fechas.</summary>
    public const int MaximoCsv = 50_000;

    private static readonly Expression<Func<RegistroActividad, RegistroCajaNegra>> Vista = r => new RegistroCajaNegra(
        r.IdRegistro, r.Fecha, r.IdUsuario,
        r.IdUsuarioNavigation == null ? null : (r.IdUsuarioNavigation.Nombre + " " + (r.IdUsuarioNavigation.Apellidos ?? "")).Trim(),
        r.Accion, r.TablaAfectada, r.IdAfectado, r.Detalle, r.Resultado);

    private static IQueryable<RegistroActividad> Filtrar(AmasonContext bd, FiltroCajaNegra f)
    {
        var q = bd.RegistroActividad.AsNoTracking();
        if (f.Desde is { } desde) q = q.Where(r => r.Fecha >= desde.ToDateTime(TimeOnly.MinValue));
        if (f.Hasta is { } hasta) q = q.Where(r => r.Fecha < hasta.AddDays(1).ToDateTime(TimeOnly.MinValue));
        if (f.IdUsuario is { } id) q = q.Where(r => r.IdUsuario == id);
        if (f.Resultado is "correcto" or "error") q = q.Where(r => r.Resultado == f.Resultado);
        if (!string.IsNullOrWhiteSpace(f.Tabla)) q = q.Where(r => r.TablaAfectada == f.Tabla);
        if (!string.IsNullOrWhiteSpace(f.Accion)) q = q.Where(r => r.Accion == f.Accion);
        return q;
    }

    public static async Task<(List<RegistroCajaNegra> Registros, int Total)> ConsultarAsync(AmasonContext bd, FiltroCajaNegra f, CancellationToken ct = default)
    {
        var q = Filtrar(bd, f);

        var tamano = Math.Clamp(f.Tamano, 1, 200);
        var pagina = Math.Max(f.Pagina, 1);
        var total = await q.CountAsync(ct);
        var registros = await q
            .OrderByDescending(r => r.IdRegistro)
            .Skip((pagina - 1) * tamano).Take(tamano)
            .Select(Vista).ToListAsync(ct);
        return (registros, total);
    }

    public static async Task<OpcionesCajaNegra> OpcionesAsync(AmasonContext bd, CancellationToken ct = default) => new(
        await bd.RegistroActividad.Select(r => r.Accion).Distinct().OrderBy(a => a).ToListAsync(ct),
        await bd.RegistroActividad.Where(r => r.TablaAfectada != null).Select(r => r.TablaAfectada!).Distinct().OrderBy(t => t).ToListAsync(ct),
        await bd.Usuario.Where(u => u.RegistroActividad.Any()).OrderBy(u => u.Nombre).ThenBy(u => u.Apellidos)
            .Select(u => new PersonaCajaNegra(u.IdUsuario, (u.Nombre + " " + (u.Apellidos ?? "")).Trim())).ToListAsync(ct));

    /// <summary>Todo lo que cumple el filtro, no solo la página que se ve.</summary>
    public static async Task<byte[]> CsvAsync(AmasonContext bd, FiltroCajaNegra f, CancellationToken ct = default)
    {
        var csv = new StringBuilder("Fecha;Usuario;Acción;Sobre qué;Número;Resultado;Detalle\r\n");
        foreach (var r in await Filtrar(bd, f).OrderByDescending(r => r.IdRegistro).Take(MaximoCsv).Select(Vista).ToListAsync(ct))
            csv.AppendJoin(';', new[] { r.Fecha.ToString("yyyy-MM-dd HH:mm:ss"), r.Usuario ?? "Sistema", r.Accion, r.Tabla, r.IdAfectado?.ToString(), r.Resultado, r.Detalle }
                .Select(ServicioInformes.Campo)).Append("\r\n");
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    private static string? Recortar(string? texto, int max) => texto is null || texto.Length <= max ? texto : texto[..max];
}
