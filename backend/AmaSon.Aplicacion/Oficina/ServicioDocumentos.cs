using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Oficina;

public sealed record DocumentoVista(
    int Id, string Nombre, string Tipo, int IdDepartamento, string Departamento, string SubidoPor, DateTime Fecha, int Version, bool Eliminado);

public sealed record VersionDocumento(int Version, string SubidoPor, DateTime Fecha, string? Comentario);

public sealed record AccesoDocumento(DateTime Fecha, string? Usuario, string Accion, string Resultado);

public sealed record FicheroDocumento(int Id, byte[] Contenido, string Nombre);

public sealed record DocumentosDe(List<DocumentoVista> Documentos, List<DepartamentoOpcionOficina> Departamentos, bool VeTodos);

public sealed record DepartamentoOpcionOficina(int Id, string Nombre);

/// <summary>
/// Archivo de documentos por departamento. Cada empleado ve los de su departamento; Dirección y quien tiene el
/// permiso de documentos en nivel total ven todos. documento_permiso puede abrir un documento a otro departamento o usuario.
/// Cada apertura queda en la caja negra con tabla_afectada = 'documento' (lo hace el controlador).
/// </summary>
public sealed class ServicioDocumentos(AmasonContext bd, AlmacenAdjuntos almacen, ServicioPermisos permisos)
{
    public const int Direccion = 1;
    private static readonly string[] Tipos = ["factura", "albaran", "reclamacion", "otro"];
    public const long TamanoMaximo = 10 * 1024 * 1024;

    private sealed record Quien(int Id, int? Departamento, bool VeTodos);

    private async Task<Quien> QuienAsync(int yo, CancellationToken ct)
    {
        var departamento = await bd.Empleado.Where(e => e.IdUsuario == yo).Select(e => (int?)e.IdDepartamento).FirstOrDefaultAsync(ct);
        var total = await permisos.TieneAsync(yo, "documentos", NivelPermiso.Total, ct);
        return new Quien(yo, departamento, total || departamento == Direccion);
    }

    private IQueryable<Documento> Visibles(Quien q)
    {
        var docs = bd.Documento.AsQueryable();
        return q.VeTodos ? docs : docs.Where(d => d.IdDepartamento == q.Departamento
            || d.DocumentoPermiso.Any(p => p.IdUsuario == q.Id || p.IdDepartamento == q.Departamento));
    }

    public async Task<DocumentosDe> ListarAsync(int yo, int? departamento, string? buscar, bool eliminados, CancellationToken ct = default)
    {
        var q = await QuienAsync(yo, ct);
        var docs = Visibles(q).AsNoTracking().Where(d => d.Eliminado == eliminados);
        if (departamento is { } dep) docs = docs.Where(d => d.IdDepartamento == dep);
        if (Validaciones.Limpio(buscar) is { } texto) docs = docs.Where(d => d.Nombre.Contains(texto));
        var lista = await docs.OrderByDescending(d => d.FechaSubida).Take(200)
            .Select(d => new DocumentoVista(d.IdDocumento, d.Nombre, d.Tipo, d.IdDepartamento, d.IdDepartamentoNavigation.Nombre,
                d.SubidoPorNavigation.Nombre + " " + d.SubidoPorNavigation.Apellidos, d.FechaSubida, d.Version, d.Eliminado))
            .ToListAsync(ct);
        var departamentos = await bd.Departamento.AsNoTracking()
            .Where(d => q.VeTodos || d.IdDepartamento == q.Departamento)
            .OrderBy(d => d.Nombre).Select(d => new DepartamentoOpcionOficina(d.IdDepartamento, d.Nombre)).ToListAsync(ct);
        return new DocumentosDe(lista, departamentos, q.VeTodos);
    }

    public async Task<int> SubirAsync(int yo, string? nombre, string? tipo, int? departamento, Stream contenido, string fichero, long tamano, CancellationToken ct = default)
    {
        var q = await QuienAsync(yo, ct);
        var limpio = Validaciones.Limpio(nombre) ?? throw new ExcepcionNegocio(400, "Escribe el nombre del documento.");
        if (limpio.Length > 150) throw new ExcepcionNegocio(400, "El nombre puede tener como mucho 150 caracteres.");
        var t = tipo ?? "otro";
        if (!Tipos.Contains(t)) throw new ExcepcionNegocio(400, "Elige el tipo de documento.");
        ComprobarTamano(tamano);
        var dep = departamento ?? q.Departamento ?? throw new ExcepcionNegocio(400, "Elige el departamento.");
        if (!q.VeTodos && dep != q.Departamento) throw new ExcepcionNegocio(403, "Solo puedes subir documentos a tu departamento.");
        if (!await bd.Departamento.AnyAsync(d => d.IdDepartamento == dep, ct)) throw new ExcepcionNegocio(400, "Ese departamento no existe.");

        var ruta = await almacen.GuardarAsync(contenido, fichero, ct, "documentos");
        try
        {
            var d = new Documento { Nombre = limpio, Tipo = t, RutaFichero = ruta, IdDepartamento = dep, SubidoPor = yo, FechaSubida = DateTime.Now, Version = 1 };
            bd.Documento.Add(d);
            await bd.SaveChangesAsync(ct);
            return d.IdDocumento;
        }
        catch
        {
            await almacen.BorrarAsync(ruta, CancellationToken.None);
            throw;
        }
    }

    /// <summary>Un fichero nuevo es una versión nueva: el trigger sube el número y guarda la anterior en documento_version.</summary>
    public async Task<int> NuevaVersionAsync(int yo, int id, Stream contenido, string fichero, long tamano, CancellationToken ct = default)
    {
        var d = await DeAsync(yo, id, ct);
        if (d.Eliminado) throw new ExcepcionNegocio(409, "Ese documento está eliminado.");
        ComprobarTamano(tamano);
        var ruta = await almacen.GuardarAsync(contenido, fichero, ct, "documentos");
        try
        {
            d.RutaFichero = ruta;
            d.SubidoPor = yo;
            await bd.SaveChangesAsync(ct);
            await bd.Entry(d).ReloadAsync(ct);
            return d.Version;
        }
        catch
        {
            await almacen.BorrarAsync(ruta, CancellationToken.None);
            throw;
        }
    }

    /// <summary>Se marca como eliminado; el fichero y su historial se quedan.</summary>
    public async Task EliminarAsync(int yo, int id, bool eliminar, CancellationToken ct = default)
    {
        var d = await DeAsync(yo, id, ct);
        d.Eliminado = eliminar;
        await bd.SaveChangesAsync(ct);
    }

    public async Task<FicheroDocumento> FicheroAsync(int yo, int id, int? version, CancellationToken ct = default)
    {
        var d = await DeAsync(yo, id, ct);
        var ruta = d.RutaFichero;
        if (version is { } v && v != d.Version)
            ruta = await bd.DocumentoVersion.Where(x => x.IdDocumento == id && x.Version == v).Select(x => x.RutaFichero).FirstOrDefaultAsync(ct)
                ?? throw new ExcepcionNegocio(404, "Esa versión no existe.");
        var contenido = await almacen.LeerAsync(ruta, ct) ?? throw new ExcepcionNegocio(404, "El fichero del documento no está en este servidor.");
        var nombre = string.Concat(d.Nombre.Split(Path.GetInvalidFileNameChars())) + (version is { } n ? $" v{n}" : "") + Path.GetExtension(ruta);
        return new FicheroDocumento(d.IdDocumento, contenido, nombre);
    }

    public async Task<List<VersionDocumento>> VersionesAsync(int yo, int id, CancellationToken ct = default)
    {
        await DeAsync(yo, id, ct);
        return await bd.DocumentoVersion.AsNoTracking().Where(v => v.IdDocumento == id).OrderByDescending(v => v.Version)
            .Select(v => new VersionDocumento(v.Version, v.SubidoPorNavigation.Nombre + " " + v.SubidoPorNavigation.Apellidos, v.FechaSubida, v.Comentario))
            .ToListAsync(ct);
    }

    /// <summary>Registro de accesos del documento: lo que la caja negra guardó con tabla_afectada = 'documento'.</summary>
    public async Task<List<AccesoDocumento>> AccesosAsync(int yo, int id, CancellationToken ct = default)
    {
        await DeAsync(yo, id, ct);
        return await bd.RegistroActividad.AsNoTracking()
            .Where(r => r.TablaAfectada == "documento" && r.IdAfectado == id)
            .OrderByDescending(r => r.IdRegistro).Take(200)
            .Select(r => new AccesoDocumento(r.Fecha,
                r.IdUsuarioNavigation == null ? null : r.IdUsuarioNavigation.Nombre + " " + r.IdUsuarioNavigation.Apellidos, r.Accion, r.Resultado))
            .ToListAsync(ct);
    }

    private async Task<Documento> DeAsync(int yo, int id, CancellationToken ct)
    {
        var q = await QuienAsync(yo, ct);
        return await Visibles(q).FirstOrDefaultAsync(d => d.IdDocumento == id, ct)
            ?? throw new ExcepcionNegocio(404, "No existe ese documento o no es de tu departamento.");
    }

    private static void ComprobarTamano(long tamano)
    {
        if (tamano <= 0) throw new ExcepcionNegocio(400, "Elige un fichero.");
        if (tamano > TamanoMaximo) throw new ExcepcionNegocio(400, "El fichero puede tener como mucho 10 MB.");
    }
}
