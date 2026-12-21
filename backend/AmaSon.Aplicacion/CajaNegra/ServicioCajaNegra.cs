using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AmaSon.Aplicacion.CajaNegra;

public sealed record EntradaCajaNegra(
    int? IdUsuario, string Accion, string? Tabla, long? IdAfectado, string? Detalle, bool Correcto);

public sealed record FiltroCajaNegra(DateOnly? Desde, DateOnly? Hasta, int? IdUsuario, string? Resultado, int Pagina = 1, int Tamano = 50, string? Tabla = null, string? Accion = null);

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

    public static async Task<(List<RegistroCajaNegra> Registros, int Total)> ConsultarAsync(AmasonContext bd, FiltroCajaNegra f, CancellationToken ct = default)
    {
        var q = Filtrar(bd, f);
        var tamano = Math.Clamp(f.Tamano, 1, 200);
        var pagina = Math.Max(f.Pagina, 1);
        return (await q.Skip((pagina - 1) * tamano).Take(tamano).ToListAsync(ct), await q.CountAsync(ct));
    }

    public static IQueryable<RegistroCajaNegra> Filtrar(AmasonContext bd, FiltroCajaNegra f)
    {
        var q = bd.RegistroActividad.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(f.Accion)) q = q.Where(r => r.Accion == f.Accion.Trim());
        if (f.Desde is { } desde) q = q.Where(r => r.Fecha >= desde.ToDateTime(TimeOnly.MinValue));
        if (f.Hasta is { } hasta) q = q.Where(r => r.Fecha < hasta.AddDays(1).ToDateTime(TimeOnly.MinValue));
        if (f.IdUsuario is { } id) q = q.Where(r => r.IdUsuario == id);
        if (f.Resultado is "correcto" or "error") q = q.Where(r => r.Resultado == f.Resultado);
        if (!string.IsNullOrWhiteSpace(f.Tabla)) q = q.Where(r => r.TablaAfectada == f.Tabla);

        return q.OrderByDescending(r => r.IdRegistro)
            .Select(r => new RegistroCajaNegra(
                r.IdRegistro, r.Fecha, r.IdUsuario,
                r.IdUsuarioNavigation == null ? null : r.IdUsuarioNavigation.Nombre + " " + r.IdUsuarioNavigation.Apellidos,
                r.Accion, r.TablaAfectada, r.IdAfectado, r.Detalle, r.Resultado));
    }

    private static string? Recortar(string? texto, int max) => texto is null || texto.Length <= max ? texto : texto[..max];
}
