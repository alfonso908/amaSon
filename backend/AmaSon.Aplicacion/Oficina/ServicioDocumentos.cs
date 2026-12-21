using System.Text.RegularExpressions;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Oficina;

/// <param name="Carpeta">Dónde está dentro de su departamento ("" es la carpeta principal), como "Facturas/2026".</param>
/// <param name="Nivel">Hasta dónde llega quien lo pide: "total" en lo que ha subido, "editar" en lo demás de su departamento; en lo compartido, el nivel que le dieron.</param>
/// <param name="Fecha">La última modificación: cuándo se subió la versión que tiene ahora.</param>
public sealed record DocumentoVista(
    int Id, string Nombre, string Tipo, int IdDepartamento, string Departamento, string SubidoPor, DateTime Fecha, int Version, bool Eliminado,
    string Carpeta, string Extension, string Nivel);

/// <param name="Buscar">Con texto, busca en todas las carpetas de lo que puede ver; sin él, lista la carpeta.</param>
/// <param name="Orden">fecha (lo último primero), nombre o tipo.</param>
/// <param name="Compartidos">Solo lo que otros departamentos han compartido con él o con el suyo.</param>
public sealed record FiltroDocumentos(int? Departamento = null, string? Carpeta = null, string? Buscar = null, string? Tipo = null,
    string? Orden = null, bool Eliminados = false, bool Compartidos = false);

public sealed record PeticionCarpetaArchivos(int? Departamento, string? Carpeta, string? Nombre);

public sealed record PeticionMover(string? Carpeta);

public sealed record VersionDocumento(int Version, string SubidoPor, DateTime Fecha, string? Comentario, string Extension);

/// <param name="Con">El departamento o la persona con quien está compartido.</param>
public sealed record PermisoDocumento(int Id, string Con, string Nivel, DateTime Fecha);

/// <param name="Departamentos">Con cuáles se puede compartir: todos menos el suyo y Dirección, que ya lo ven.</param>
/// <param name="Personas">Trabajadores de otros departamentos, para compartirlo solo con uno.</param>
public sealed record PermisosDeDocumento(List<PermisoDocumento> Permisos, List<DepartamentoOpcionOficina> Departamentos, List<DepartamentoOpcionOficina> Personas);

/// <summary>Con un departamento entero o con una persona, no con los dos.</summary>
public sealed record PeticionCompartir(int? Departamento, string? Nivel, int? Usuario = null);

public sealed record AccesoDocumento(DateTime Fecha, string? Usuario, string Accion, string Resultado);

public sealed record FicheroDocumento(int Id, byte[] Contenido, string Nombre);

/// <param name="Carpetas">Todas las carpetas del departamento elegido, para el árbol y para mover.</param>
/// <param name="HayMas">Hay más documentos de los que se devuelven (los primeros 500): hay que buscar por nombre.</param>
public sealed record DocumentosDe(List<DocumentoVista> Documentos, List<DepartamentoOpcionOficina> Departamentos, bool VeTodos,
    int Departamento, string Carpeta, List<string> Carpetas, bool HayMas);

public sealed record DepartamentoOpcionOficina(int Id, string Nombre);

/// <summary>
/// Archivos por departamento, organizados en carpetas como un drive. Las carpetas son carpetas de verdad del FTP:
/// documentos/d{departamento}/{carpeta}/{fichero}. Cada empleado con el permiso de documentos ve los de su departamento;
/// Dirección y quien tiene el permiso en nivel total ven todos. documento_permiso puede abrir un documento a otro
/// departamento o usuario, solo para leerlo o también para subir versiones. Cada apertura queda en la caja negra con tabla_afectada = 'documento' (lo hace el controlador).
/// </summary>
public sealed class ServicioDocumentos(AmasonContext bd, AlmacenAdjuntos almacen, ServicioPermisos permisos)
{
    public const int Direccion = 1;
    private static readonly string[] Tipos = ["factura", "albaran", "reclamacion", "otro"];
    public const long TamanoMaximo = 10 * 1024 * 1024;
    /// <summary>Lo que se puede subir: documentos de oficina, imágenes y texto. Nada que se ejecute.</summary>
    public static readonly string[] Extensiones =
        [".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".odt", ".ods", ".odp", ".txt", ".csv", ".png", ".jpg", ".jpeg", ".gif", ".webp", ".zip"];
    private static readonly Regex NombreCarpeta = new(@"^[\p{L}\p{N} _\-().,]{1,60}$");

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
            || d.DocumentoPermiso.Any(p => p.IdUsuario == q.Id || (p.IdDepartamento != null && p.IdDepartamento == q.Departamento)));
    }

    /// <summary>
    /// Lo que puede hacer con un documento: todo en los que ha subido; en los demás de su departamento, subir versiones pero no
    /// cambiarles el nombre, moverlos ni eliminarlos; en los compartidos, el nivel más alto que le dieron.
    /// </summary>
    /// <param name="dueno">Quien subió la primera versión: subir otra después no lo cambia.</param>
    private static NivelPermiso NivelEn(Quien q, int departamento, int dueno, IEnumerable<string> compartido) =>
        q.VeTodos || (departamento == q.Departamento && dueno == q.Id) ? NivelPermiso.Total
            : departamento == q.Departamento ? NivelPermiso.Editar
            : compartido.Select(NivelesPermiso.Desde).DefaultIfEmpty(NivelPermiso.Leer).Max();

    public async Task<DocumentosDe> ListarAsync(int yo, FiltroDocumentos f, CancellationToken ct = default)
    {
        var q = await QuienAsync(yo, ct);
        var dep = await DepartamentoAsync(q, f.Departamento, ct);
        var carpeta = Carpeta(f.Carpeta);
        var texto = Validaciones.Limpio(f.Buscar);
        if (f.Tipo is { Length: > 0 } t && !Tipos.Contains(t)) throw new ExcepcionNegocio(400, "Ese tipo de documento no existe.");

        var docs = Visibles(q).AsNoTracking().Where(d => d.Eliminado == f.Eliminados);
        if (f.Tipo is { Length: > 0 } tipo) docs = docs.Where(d => d.Tipo == tipo);
        // Con texto se busca en todo lo que puede ver (también lo compartido con él); sin texto, solo su carpeta
        if (f.Compartidos)
            docs = docs.Where(d => d.IdDepartamento != q.Departamento
                && d.DocumentoPermiso.Any(p => p.IdUsuario == q.Id || (p.IdDepartamento != null && p.IdDepartamento == q.Departamento)));
        else if (texto is null)
        {
            // Solo los de la carpeta abierta, no los de sus subcarpetas. En la principal están también los de antes de las carpetas
            var dentro = Ruta(dep, carpeta) + "/";
            docs = docs.Where(d => d.IdDepartamento == dep);
            docs = carpeta == ""
                ? docs.Where(d => !d.RutaFichero.StartsWith(dentro) || !d.RutaFichero.Substring(dentro.Length).Contains("/"))
                : docs.Where(d => d.RutaFichero.StartsWith(dentro) && !d.RutaFichero.Substring(dentro.Length).Contains("/"));
        }
        if (texto is not null) docs = docs.Where(d => d.Nombre.Contains(texto));
        // shortcut: el orden por nombre y por tipo se hace con los 2000 más recientes de la carpeta; con más, ordenar en la base
        // Se ordena por la última modificación: cuándo se subió su última versión
        var lista = (await docs.OrderByDescending(d => d.DocumentoVersion.Max(v => (DateTime?)v.FechaSubida) ?? d.FechaSubida).ThenByDescending(d => d.IdDocumento).Take(2000)
                .Select(d => new { d.IdDocumento, d.Nombre, d.Tipo, d.IdDepartamento, Dep = d.IdDepartamentoNavigation.Nombre,
                    Quien = d.SubidoPorNavigation.Nombre + " " + d.SubidoPorNavigation.Apellidos,
                    Fecha = d.DocumentoVersion.Max(v => (DateTime?)v.FechaSubida) ?? d.FechaSubida, d.Version, d.Eliminado, d.RutaFichero,
                    Dueno = d.DocumentoVersion.OrderBy(v => v.Version).Select(v => (int?)v.SubidoPor).FirstOrDefault() ?? d.SubidoPor,
                    Niveles = d.DocumentoPermiso.Where(p => p.IdUsuario == q.Id || (p.IdDepartamento != null && p.IdDepartamento == q.Departamento)).Select(p => p.Nivel).ToList() })
                .ToListAsync(ct))
            .Select(d => new DocumentoVista(d.IdDocumento, d.Nombre, d.Tipo, d.IdDepartamento, d.Dep, d.Quien, d.Fecha, d.Version, d.Eliminado,
                CarpetaDe(d.RutaFichero, d.IdDepartamento), Extension(d.RutaFichero),
                NivelesPermiso.Texto(NivelEn(q, d.IdDepartamento, d.Dueno, d.Niveles))))
            .Where(d => texto is not null || f.Compartidos || d.Carpeta == carpeta);
        lista = f.Orden switch
        {
            "nombre" => lista.OrderBy(d => d.Nombre, StringComparer.CurrentCultureIgnoreCase),
            "tipo" => lista.OrderBy(d => d.Tipo).ThenBy(d => d.Nombre, StringComparer.CurrentCultureIgnoreCase),
            _ => lista,
        };

        var departamentos = await bd.Departamento.AsNoTracking()
            .Where(d => q.VeTodos || d.IdDepartamento == q.Departamento)
            .OrderBy(d => d.Nombre).Select(d => new DepartamentoOpcionOficina(d.IdDepartamento, d.Nombre)).ToListAsync(ct);
        var documentos = lista.Take(501).ToList();
        return new DocumentosDe(documentos.Take(500).ToList(), departamentos, q.VeTodos, dep, carpeta, await ConLasAutomaticasAsync(dep, ct), documentos.Count > 500);
    }

    /// <summary>Las carpetas del departamento. Si falta una de las automáticas (Facturas, Informes…) se crea aquí: así se ve antes de que llegue nada.</summary>
    private async Task<List<string>> ConLasAutomaticasAsync(int dep, CancellationToken ct)
    {
        var carpetas = await CarpetasAsync(dep, ct);
        var creada = false;
        foreach (var d in await ServicioArchivado.DestinosAsync(bd, ct))
        {
            if (d.Departamento != dep || d.Carpeta.Length == 0 || carpetas.Contains(d.Carpeta)) continue;
            await almacen.CrearCarpetaAsync(Ruta(dep, d.Carpeta), ct);
            creada = true;
        }
        return creada ? await CarpetasAsync(dep, ct) : carpetas;
    }

    public async Task<int> SubirAsync(int yo, string? nombre, string? tipo, int? departamento, Stream contenido, string fichero, long tamano,
        CancellationToken ct = default, string? carpeta = null)
    {
        var q = await QuienAsync(yo, ct);
        var limpio = Validaciones.Limpio(nombre) ?? Validaciones.Limpio(Path.GetFileNameWithoutExtension(fichero))
            ?? throw new ExcepcionNegocio(400, "Escribe el nombre del documento.");
        if (limpio.Length > 150) throw new ExcepcionNegocio(400, "El nombre puede tener como mucho 150 caracteres.");
        var t = tipo ?? "otro";
        if (!Tipos.Contains(t)) throw new ExcepcionNegocio(400, "Elige el tipo de documento.");
        Ficheros.ComprobarDocumento(fichero, tamano, contenido);
        var dep = departamento ?? q.Departamento ?? throw new ExcepcionNegocio(400, "Elige el departamento.");
        if (!q.VeTodos && dep != q.Departamento) throw new ExcepcionNegocio(403, "Solo puedes subir documentos a tu departamento.");
        if (!await bd.Departamento.AnyAsync(d => d.IdDepartamento == dep, ct)) throw new ExcepcionNegocio(400, "Ese departamento no existe.");
        var destino = Ruta(dep, Carpeta(carpeta));

        var ruta = await almacen.GuardarAsync(contenido, fichero, ct, destino);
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

    /// <summary>
    /// Guarda en Archivos un fichero que genera la aplicación (por ejemplo, el PDF de una factura) en la carpeta elegida.
    /// Si ya hay uno con ese nombre en esa carpeta, se guarda como versión nueva de ese documento en vez de duplicarlo.
    /// </summary>
    public async Task<int> GuardarGeneradoAsync(int yo, string nombre, string tipo, int? departamento, string? carpeta, byte[] contenido, string fichero,
        CancellationToken ct = default)
    {
        var q = await QuienAsync(yo, ct);
        var dep = departamento ?? q.Departamento ?? throw new ExcepcionNegocio(400, "Elige el departamento.");
        var destino = Ruta(dep, Carpeta(carpeta)) + "/";
        var mismos = await bd.Documento.AsNoTracking()
            .Where(d => d.Nombre == nombre && d.Tipo == tipo && d.IdDepartamento == dep && !d.Eliminado && d.RutaFichero.StartsWith(destino))
            .Select(d => new { d.IdDocumento, d.RutaFichero }).ToListAsync(ct);
        var ya = mismos.FirstOrDefault(d => !d.RutaFichero[destino.Length..].Contains('/'));   // en esa carpeta, no en una de dentro
        if (ya is not null)
        {
            await NuevaVersionAsync(yo, ya.IdDocumento, new MemoryStream(contenido), fichero, contenido.LongLength, ct);
            return ya.IdDocumento;
        }
        return await SubirAsync(yo, nombre, tipo, dep, new MemoryStream(contenido), fichero, contenido.LongLength, ct, carpeta);
    }

    /// <summary>
    /// Guarda una copia de un fichero que llega de otro sitio (el adjunto de un correo). Dos ficheros distintos con el mismo nombre
    /// no son versiones del mismo documento: el segundo se llama "nombre (2)". Si ya estaba el mismo, no se guarda otra vez.
    /// </summary>
    public async Task<int> GuardarCopiaAsync(int yo, string fichero, int? departamento, string? carpeta, byte[] contenido, CancellationToken ct = default)
    {
        var dep = await DepartamentoAsync(await QuienAsync(yo, ct), departamento, ct);
        var limpia = Carpeta(carpeta);
        var destino = Ruta(dep, limpia) + "/";
        var nombre = Validaciones.Limpio(Path.GetFileNameWithoutExtension(fichero)) ?? "Adjunto";
        if (nombre.Length > 140) nombre = nombre[..140];
        var ya = (await bd.Documento.AsNoTracking().Where(d => d.IdDepartamento == dep && !d.Eliminado && d.RutaFichero.StartsWith(destino) && d.Nombre.StartsWith(nombre))
                .Select(d => new { d.IdDocumento, d.Nombre, d.RutaFichero }).ToListAsync(ct))
            .Where(d => CarpetaDe(d.RutaFichero, dep) == limpia).ToList();
        var libre = nombre;
        for (var n = 2; ya.FirstOrDefault(d => string.Equals(d.Nombre, libre, StringComparison.OrdinalIgnoreCase)) is { } otro; n++)
        {
            if (Extension(otro.RutaFichero) == Extension(fichero) && await almacen.LeerAsync(otro.RutaFichero, ct) is { } suyo && suyo.AsSpan().SequenceEqual(contenido))
                return otro.IdDocumento;
            libre = $"{nombre} ({n})";
        }
        return await SubirAsync(yo, libre, "otro", dep, new MemoryStream(contenido), fichero, contenido.LongLength, ct, limpia);
    }

    /// <summary>Un fichero nuevo es una versión nueva: el trigger sube el número y guarda la anterior en documento_version.</summary>
    public async Task<int> NuevaVersionAsync(int yo, int id, Stream contenido, string fichero, long tamano, CancellationToken ct = default)
    {
        var d = await DeAsync(yo, id, ct, NivelPermiso.Editar);
        if (d.Eliminado) throw new ExcepcionNegocio(409, "Ese documento está eliminado.");
        Ficheros.ComprobarDocumento(fichero, tamano, contenido);
        // La versión nueva se queda en la misma carpeta que la anterior
        var ruta = await almacen.GuardarAsync(contenido, fichero, ct, d.RutaFichero[..d.RutaFichero.LastIndexOf('/')]);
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

    /// <summary>Vuelve a poner una versión anterior como la actual. No se pierde nada: se guarda como versión nueva.</summary>
    public async Task<int> RecuperarVersionAsync(int yo, int id, int version, CancellationToken ct = default)
    {
        var d = await DeAsync(yo, id, ct, NivelPermiso.Editar);
        if (version == d.Version) throw new ExcepcionNegocio(409, "Esa ya es la versión actual.");
        var f = await FicheroAsync(yo, id, version, ct);
        var nueva = await NuevaVersionAsync(yo, id, new MemoryStream(f.Contenido), f.Nombre, f.Contenido.LongLength, ct);
        await ComentarVersionesAsync([d], $"Recuperada la versión {version}", ct);
        return nueva;
    }

    /// <summary>Cambia el nombre de un documento. Su fichero y su historial no se tocan.</summary>
    public async Task RenombrarAsync(int yo, int id, string? nombre, CancellationToken ct = default)
    {
        var d = await DeAsync(yo, id, ct, NivelPermiso.Total);
        var limpio = Validaciones.Limpio(nombre) ?? throw new ExcepcionNegocio(400, "Escribe el nombre del documento.");
        if (limpio.Length > 150) throw new ExcepcionNegocio(400, "El nombre puede tener como mucho 150 caracteres.");
        if (d.Eliminado) throw new ExcepcionNegocio(409, "Ese documento está eliminado.");
        // La ficha de la factura encuentra su PDF por el número: con otro nombre parecería que no está guardado
        if (d.Tipo == "factura" && await bd.Factura.AnyAsync(f => f.Numero == d.Nombre, ct))
            throw new ExcepcionNegocio(409, "El PDF de una factura se llama como su número y no se puede cambiar.");
        d.Nombre = limpio;
        await bd.SaveChangesAsync(ct);
    }

    public async Task CrearCarpetaAsync(int yo, PeticionCarpetaArchivos p, CancellationToken ct = default)
    {
        var dep = await DepartamentoAsync(await QuienAsync(yo, ct), p.Departamento, ct);
        var nueva = Unir(Carpeta(p.Carpeta), NombreDeCarpeta(p.Nombre));
        if ((await CarpetasAsync(dep, ct)).Contains(nueva, StringComparer.OrdinalIgnoreCase))
            throw new ExcepcionNegocio(409, "Ya hay una carpeta con ese nombre aquí.");
        await almacen.CrearCarpetaAsync(Ruta(dep, nueva), ct);
    }

    /// <summary>
    /// Cambia el nombre de una carpeta. Lo que hay dentro se mueve con ella; cada documento guarda en su historial
    /// una versión con el comentario del cambio (el trigger sube la versión al cambiar la ruta del fichero).
    /// </summary>
    public async Task RenombrarCarpetaAsync(int yo, PeticionCarpetaArchivos p, CancellationToken ct = default)
    {
        var q = await QuienAsync(yo, ct);
        var dep = await DepartamentoAsync(q, p.Departamento, ct);
        var vieja = Carpeta(p.Carpeta);
        if (vieja == "") throw new ExcepcionNegocio(400, "La carpeta principal no se puede renombrar.");
        var padre = vieja.Contains('/') ? vieja[..vieja.LastIndexOf('/')] : "";
        var nueva = Unir(padre, NombreDeCarpeta(p.Nombre));
        if (nueva == vieja) return;
        var carpetas = await CarpetasAsync(dep, ct);
        if (!carpetas.Contains(vieja)) throw new ExcepcionNegocio(404, "Esa carpeta no existe.");
        if (carpetas.Contains(nueva, StringComparer.OrdinalIgnoreCase)) throw new ExcepcionNegocio(409, "Ya hay una carpeta con ese nombre aquí.");

        var de = Ruta(dep, vieja) + "/";
        var a = Ruta(dep, nueva) + "/";
        if (!q.VeTodos && await bd.Documento.AnyAsync(d => d.RutaFichero.StartsWith(de) && (d.DocumentoVersion.OrderBy(v => v.Version).Select(v => (int?)v.SubidoPor).FirstOrDefault() ?? d.SubidoPor) != yo, ct))
            throw new ExcepcionNegocio(403, "Dentro hay archivos de otras personas: solo administración puede cambiar el nombre de esta carpeta.");
        await almacen.MoverAsync(Ruta(dep, vieja), Ruta(dep, nueva), true, ct);
        try
        {
            await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
            // Primero las versiones anteriores, que también estaban dentro; luego los documentos (el trigger añade su versión nueva)
            foreach (var v in await bd.DocumentoVersion.Where(v => v.RutaFichero.StartsWith(de)).ToListAsync(ct))
                v.RutaFichero = a + v.RutaFichero[de.Length..];
            await bd.SaveChangesAsync(ct);
            var docs = await bd.Documento.Where(d => d.RutaFichero.StartsWith(de)).ToListAsync(ct);
            foreach (var d in docs) d.RutaFichero = a + d.RutaFichero[de.Length..];
            await bd.SaveChangesAsync(ct);
            await ComentarVersionesAsync(docs, $"Carpeta «{vieja}» renombrada a «{nueva}»", ct);
            // Si ahí se guardan solas las facturas o los informes, el destino también cambia de nombre
            foreach (var c in await bd.Configuracion.Where(c => c.Clave.StartsWith(ServicioArchivado.Prefijo)).ToListAsync(ct))
                if (c.Valor == $"{dep}|{vieja}" || c.Valor.StartsWith($"{dep}|{vieja}/")) c.Valor = $"{dep}|{nueva}" + c.Valor[$"{dep}|{vieja}".Length..];
            await bd.SaveChangesAsync(ct);
            if (transaccion is not null) await transaccion.CommitAsync(ct);
        }
        catch
        {
            await almacen.MoverAsync(Ruta(dep, nueva), Ruta(dep, vieja), true, CancellationToken.None);
            throw;
        }
    }

    /// <summary>Solo se borra una carpeta vacía: sin documentos dentro (tampoco eliminados ni versiones antiguas).</summary>
    public async Task BorrarCarpetaAsync(int yo, int? departamento, string? carpeta, CancellationToken ct = default)
    {
        var dep = await DepartamentoAsync(await QuienAsync(yo, ct), departamento, ct);
        var c = Carpeta(carpeta);
        if (c == "") throw new ExcepcionNegocio(400, "La carpeta principal no se puede borrar.");
        var prefijo = Ruta(dep, c) + "/";
        if (await bd.Documento.AnyAsync(d => d.RutaFichero.StartsWith(prefijo), ct)
            || await bd.DocumentoVersion.AnyAsync(v => v.RutaFichero.StartsWith(prefijo), ct))
            throw new ExcepcionNegocio(409, "La carpeta no está vacía. Mueve antes sus documentos (también los eliminados).");
        await almacen.BorrarCarpetaAsync(Ruta(dep, c), ct);
    }

    /// <summary>Mueve un documento a otra carpeta de su departamento. En su historial queda una versión con el cambio.</summary>
    public async Task MoverAsync(int yo, int id, PeticionMover p, CancellationToken ct = default)
    {
        var d = await DeAsync(yo, id, ct, NivelPermiso.Total);
        var destino = Carpeta(p.Carpeta);
        if (destino != "" && !(await CarpetasAsync(d.IdDepartamento, ct)).Contains(destino)) throw new ExcepcionNegocio(404, "Esa carpeta no existe.");
        var vieja = d.RutaFichero;
        var nueva = Ruta(d.IdDepartamento, destino) + "/" + vieja[(vieja.LastIndexOf('/') + 1)..];
        if (nueva == vieja) return;
        // Todo o nada: si algo falla, la base no cambia y los ficheros que ya se habían movido vuelven a su sitio
        var movidos = new List<(string De, string A)>();
        async Task Llevar(string de, string a)
        {
            await almacen.MoverAsync(de, a, false, ct);
            movidos.Add((de, a));
        }
        await Llevar(vieja, nueva);
        try
        {
            await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
            d.RutaFichero = nueva;
            await bd.SaveChangesAsync(ct);
            // Las versiones anteriores se van con él, para que la carpeta de antes quede vacía y se pueda borrar
            foreach (var v in await bd.DocumentoVersion.Where(v => v.IdDocumento == id && v.RutaFichero != vieja && v.RutaFichero != nueva).ToListAsync(ct))
            {
                var a = Ruta(d.IdDepartamento, destino) + "/" + v.RutaFichero[(v.RutaFichero.LastIndexOf('/') + 1)..];
                if (v.RutaFichero == a) continue;
                // Dos versiones pueden ser el mismo fichero (al moverlo solo cambia de sitio): ya se ha llevado
                if (!movidos.Any(m => m.De == v.RutaFichero) && await almacen.ExisteAsync(v.RutaFichero, ct)) await Llevar(v.RutaFichero, a);
                v.RutaFichero = a;
            }
            foreach (var v in await bd.DocumentoVersion.Where(v => v.IdDocumento == id && v.RutaFichero == vieja).ToListAsync(ct))
                v.RutaFichero = nueva;
            await bd.SaveChangesAsync(ct);
            await ComentarVersionesAsync([d], destino == "" ? "Movido a la carpeta principal" : $"Movido a «{destino}»", ct);
            if (transaccion is not null) await transaccion.CommitAsync(ct);
        }
        catch
        {
            foreach (var (de, a) in Enumerable.Reverse(movidos)) await almacen.MoverAsync(a, de, false, CancellationToken.None);
            throw;
        }
    }

    /// <summary>Se marca como eliminado; el fichero y su historial se quedan.</summary>
    public async Task EliminarAsync(int yo, int id, bool eliminar, CancellationToken ct = default)
    {
        var d = await DeAsync(yo, id, ct, NivelPermiso.Total);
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
        return (await bd.DocumentoVersion.AsNoTracking().Where(v => v.IdDocumento == id).OrderByDescending(v => v.Version)
                .Select(v => new { v.Version, Quien = v.SubidoPorNavigation.Nombre + " " + v.SubidoPorNavigation.Apellidos, v.FechaSubida, v.Comentario, v.RutaFichero })
                .ToListAsync(ct))
            .Select(v => new VersionDocumento(v.Version, v.Quien, v.FechaSubida, v.Comentario, Extension(v.RutaFichero))).ToList();
    }

    /// <summary>Con quién está compartido. Lo ve y lo cambia quien lleva el documento, no quien lo recibe.</summary>
    public async Task<PermisosDeDocumento> PermisosAsync(int yo, int id, CancellationToken ct = default)
    {
        var d = await MioAsync(yo, id, ct);
        var lista = await bd.DocumentoPermiso.AsNoTracking().Where(p => p.IdDocumento == id).OrderBy(p => p.IdDocumentoPermiso)
            .Select(p => new PermisoDocumento(p.IdDocumentoPermiso,
                p.IdDepartamentoNavigation != null ? p.IdDepartamentoNavigation.Nombre : p.IdUsuarioNavigation!.Nombre + " " + (p.IdUsuarioNavigation.Apellidos ?? ""),
                p.Nivel, p.Fecha)).ToListAsync(ct);
        return new PermisosDeDocumento(lista, await bd.Departamento.AsNoTracking()
            .Where(x => x.IdDepartamento != d.IdDepartamento && x.IdDepartamento != Direccion)
            .OrderBy(x => x.Nombre).Select(x => new DepartamentoOpcionOficina(x.IdDepartamento, x.Nombre)).ToListAsync(ct),
            await bd.Empleado.AsNoTracking().Where(e => e.IdDepartamento != d.IdDepartamento && e.IdDepartamento != Direccion && e.IdUsuarioNavigation.Activo != false)
                .OrderBy(e => e.IdUsuarioNavigation.Nombre)
                .Select(e => new DepartamentoOpcionOficina(e.IdUsuario, (e.IdUsuarioNavigation.Nombre + " " + (e.IdUsuarioNavigation.Apellidos ?? "")).Trim())).ToListAsync(ct));
    }

    /// <summary>Comparte con otro departamento o con una persona, o cambia el nivel si ya lo estaba. Eliminar sigue siendo cosa de su departamento.</summary>
    public async Task CompartirAsync(int yo, int id, PeticionCompartir p, CancellationToken ct = default)
    {
        var d = await MioAsync(yo, id, ct);
        if (p.Nivel is not ("leer" or "editar")) throw new ExcepcionNegocio(400, "Elige si lo pueden leer o también cambiar.");
        if (d.Eliminado) throw new ExcepcionNegocio(409, "Ese documento está eliminado.");
        if (p.Departamento is null == p.Usuario is null) throw new ExcepcionNegocio(400, "Elige un departamento o una persona.");
        if (p.Usuario is { } persona && !await bd.Empleado.AnyAsync(e => e.IdUsuario == persona && e.IdDepartamento != d.IdDepartamento && e.IdUsuarioNavigation.Activo != false, ct))
            throw new ExcepcionNegocio(400, "Elige a alguien de otro departamento con la cuenta activa.");
        if (p.Departamento == d.IdDepartamento) throw new ExcepcionNegocio(400, "Ese departamento ya ve el documento: es suyo.");
        if (p.Departamento is not null && !await bd.Departamento.AnyAsync(x => x.IdDepartamento == p.Departamento, ct)) throw new ExcepcionNegocio(400, "Ese departamento no existe.");
        var ya = await bd.DocumentoPermiso.FirstOrDefaultAsync(x => x.IdDocumento == id && x.IdDepartamento == p.Departamento && x.IdUsuario == p.Usuario, ct);
        if (ya is null) bd.DocumentoPermiso.Add(ya = new DocumentoPermiso { IdDocumento = id, IdDepartamento = p.Departamento, IdUsuario = p.Usuario });
        ya.Nivel = p.Nivel;
        ya.AsignadoPor = yo;
        ya.Fecha = DateTime.Now;
        await bd.SaveChangesAsync(ct);
    }

    public async Task DejarDeCompartirAsync(int yo, int id, int idPermiso, CancellationToken ct = default)
    {
        await MioAsync(yo, id, ct);
        var p = await bd.DocumentoPermiso.FirstOrDefaultAsync(x => x.IdDocumentoPermiso == idPermiso && x.IdDocumento == id, ct)
            ?? throw new ExcepcionNegocio(404, "Ya no estaba compartido.");
        bd.DocumentoPermiso.Remove(p);
        await bd.SaveChangesAsync(ct);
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

    private async Task<Documento> DeAsync(int yo, int id, CancellationToken ct, NivelPermiso nivel = NivelPermiso.Leer)
    {
        var q = await QuienAsync(yo, ct);
        var d = await Visibles(q).FirstOrDefaultAsync(d => d.IdDocumento == id, ct)
            ?? throw new ExcepcionNegocio(404, "No existe ese documento o no es de tu departamento.");
        if (nivel == NivelPermiso.Leer) return d;
        var compartido = await bd.DocumentoPermiso.Where(p => p.IdDocumento == id
            && (p.IdUsuario == q.Id || (p.IdDepartamento != null && p.IdDepartamento == q.Departamento))).Select(p => p.Nivel).ToListAsync(ct);
        var dueno = await bd.DocumentoVersion.Where(v => v.IdDocumento == id).OrderBy(v => v.Version).Select(v => (int?)v.SubidoPor).FirstOrDefaultAsync(ct) ?? d.SubidoPor;
        return NivelesPermiso.Suficiente(NivelEn(q, d.IdDepartamento, dueno, compartido), nivel) ? d
            : throw new ExcepcionNegocio(403, nivel == NivelPermiso.Total
                ? "Ese archivo no es tuyo: solo quien lo subió o administración pueden cambiarle el nombre, moverlo o eliminarlo."
                : "Ese documento es de otro departamento y solo puedes leerlo.");
    }

    private async Task<Documento> MioAsync(int yo, int id, CancellationToken ct)
    {
        var q = await QuienAsync(yo, ct);
        var d = await DeAsync(yo, id, ct);
        return q.VeTodos || d.IdDepartamento == q.Departamento ? d : throw new ExcepcionNegocio(403, "Solo puede compartirlo el departamento que lleva el documento.");
    }

    private static string Extension(string ruta) => Path.GetExtension(ruta).TrimStart('.').ToLowerInvariant();

    /// <summary>El departamento que se pide, o el suyo. Solo Dirección o el nivel total entran en los de otros.</summary>
    private async Task<int> DepartamentoAsync(Quien q, int? pedido, CancellationToken ct)
    {
        var dep = pedido ?? q.Departamento
            ?? await bd.Departamento.OrderBy(d => d.IdDepartamento).Select(d => (int?)d.IdDepartamento).FirstOrDefaultAsync(ct)
            ?? throw new ExcepcionNegocio(404, "No hay departamentos.");
        if (!q.VeTodos && dep != q.Departamento) throw new ExcepcionNegocio(403, "Solo puedes ver los archivos de tu departamento.");
        if (pedido is not null && !await bd.Departamento.AnyAsync(d => d.IdDepartamento == dep, ct)) throw new ExcepcionNegocio(404, "Ese departamento no existe.");
        return dep;
    }

    /// <summary>Las carpetas del FTP más las que salen de las rutas de los documentos (por si alguna no está en el FTP).</summary>
    private async Task<List<string>> CarpetasAsync(int dep, CancellationToken ct)
    {
        var rutas = await bd.Documento.Where(d => d.IdDepartamento == dep).Select(d => d.RutaFichero).ToListAsync(ct);
        var deDocumentos = rutas.Select(r => CarpetaDe(r, dep)).Where(c => c != "")
            .SelectMany(c => c.Split('/').Select((_, i) => string.Join('/', c.Split('/').Take(i + 1))));
        return (await almacen.CarpetasAsync(Ruta(dep, ""), ct)).Concat(deDocumentos).Distinct()
            .Order(StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private async Task ComentarVersionesAsync(List<Documento> docs, string comentario, CancellationToken ct)
    {
        if (comentario.Length > 255) comentario = comentario[..255];
        foreach (var d in docs)
        {
            await bd.Entry(d).ReloadAsync(ct);
            await bd.DocumentoVersion.Where(v => v.IdDocumento == d.IdDocumento && v.Version == d.Version)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.Comentario, comentario), ct);
        }
    }

    public static string Ruta(int dep, string carpeta) => carpeta == "" ? $"documentos/d{dep}" : $"documentos/d{dep}/{carpeta}";

    /// <summary>La carpeta de un fichero dentro de su departamento. Los que se subieron antes de las carpetas están en la principal.</summary>
    public static string CarpetaDe(string ruta, int dep)
    {
        var raiz = Ruta(dep, "") + "/";
        return ruta.StartsWith(raiz) && ruta.LastIndexOf('/') > raiz.Length - 1 ? ruta[raiz.Length..ruta.LastIndexOf('/')] : "";
    }

    /// <summary>Ruta de carpeta limpia ("Facturas/2026"); "" es la principal. Cada nombre se valida como al crearlo.</summary>
    public static string Carpeta(string? carpeta) =>
        string.Join('/', (carpeta ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(NombreDeCarpeta));

    private static string NombreDeCarpeta(string? nombre)
    {
        var limpio = Validaciones.Limpio(nombre) ?? throw new ExcepcionNegocio(400, "Escribe el nombre de la carpeta.");
        if (!NombreCarpeta.IsMatch(limpio) || limpio.Trim('.') == "")
            throw new ExcepcionNegocio(400, "El nombre de la carpeta puede tener hasta 60 letras, números, espacios y los signos - _ ( ) . ,");
        return limpio;
    }

    private static string Unir(string padre, string nombre)
    {
        var ruta = padre == "" ? nombre : $"{padre}/{nombre}";
        if (ruta.Length > 150) throw new ExcepcionNegocio(400, "La ruta de carpetas es demasiado larga.");
        return ruta;
    }
}
