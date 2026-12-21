using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AmaSon.Aplicacion.Oficina;

/// <param name="Departamento">Null en las reclamaciones: cada una va al departamento que tiene que resolverla.</param>
public sealed record DestinoArchivo(string Clase, int? Departamento, string Carpeta);

public sealed record PeticionArchivar(int? Departamento, string? Carpeta);

/// <summary>Dónde está guardado en Archivos un fichero generado.</summary>
public sealed record SitioArchivo(int Id, int IdDepartamento, string Departamento, string Carpeta, int Version);

/// <summary>
/// Guarda solo en Archivos lo que genera la aplicación (facturas, informes, recibos del banco y reclamaciones), en la carpeta
/// elegida para cada clase. El destino se guarda en configuracion ("archivos_factura" = "6|Facturas"); sin él, vale el de por defecto.
/// </summary>
public sealed class ServicioArchivado(AmasonContext bd, AlmacenAdjuntos almacen, ServicioDocumentos documentos, ServicioFacturas facturas,
    ILogger<ServicioArchivado> log)
{
    public const string Prefijo = "archivos_";
    private static readonly Dictionary<string, string> PorDefecto = new()
    {
        ["factura"] = "Facturas", ["informe"] = "Informes", ["recibos"] = "Recibos del banco", ["reclamacion"] = "Reclamaciones",
    };

    public Task<List<DestinoArchivo>> DestinosAsync(CancellationToken ct = default) => DestinosAsync(bd, ct);

    public static async Task<List<DestinoArchivo>> DestinosAsync(AmasonContext bd, CancellationToken ct)
    {
        var lista = new List<DestinoArchivo>();
        foreach (var clase in PorDefecto.Keys) lista.Add(await DestinoAsync(bd, clase, ct));
        return lista;
    }

    /// <summary>A dónde va una clase de fichero. Sin elegir, al departamento que lleva las facturas.</summary>
    public static async Task<DestinoArchivo> DestinoAsync(AmasonContext bd, string clase, CancellationToken ct)
    {
        var valor = await bd.Configuracion.Where(c => c.Clave == Prefijo + clase).Select(c => c.Valor).FirstOrDefaultAsync(ct);
        var partes = valor?.Split('|', 2);
        var carpeta = partes is { Length: 2 } ? partes[1] : PorDefecto[clase];
        if (clase == "reclamacion") return new DestinoArchivo(clase, null, carpeta);
        if (partes is { Length: 2 } && int.TryParse(partes[0], out var dep) && await bd.Departamento.AnyAsync(d => d.IdDepartamento == dep, ct))
            return new DestinoArchivo(clase, dep, carpeta);
        var nombre = await bd.Configuracion.Where(c => c.Clave == "departamento_alertas_facturas").Select(c => c.Valor).FirstOrDefaultAsync(ct);
        return new DestinoArchivo(clase, await bd.Departamento.OrderByDescending(d => d.Nombre == nombre).ThenBy(d => d.IdDepartamento)
            .Select(d => d.IdDepartamento).FirstAsync(ct), carpeta);
    }

    public async Task GuardarDestinoAsync(int yo, string clase, PeticionArchivar p, CancellationToken ct = default)
    {
        if (!PorDefecto.ContainsKey(clase)) throw new ExcepcionNegocio(404, "Ese tipo de archivo no existe.");
        var carpeta = ServicioDocumentos.Carpeta(p.Carpeta);
        if (carpeta.Length > 150) throw new ExcepcionNegocio(400, "La ruta de carpetas es demasiado larga.");
        var dep = "";
        if (clase != "reclamacion")
        {
            if (p.Departamento is not { } d || !await bd.Departamento.AnyAsync(x => x.IdDepartamento == d, ct))
                throw new ExcepcionNegocio(400, "Elige el departamento.");
            await almacen.CrearCarpetaAsync(ServicioDocumentos.Ruta(d, carpeta), ct);
            dep = d.ToString();
        }
        var clave = Prefijo + clase;
        var c = await bd.Configuracion.FirstOrDefaultAsync(x => x.Clave == clave, ct);
        if (c is null) bd.Configuracion.Add(c = new Configuracion { Clave = clave, Descripcion = "Dónde se guarda en Archivos (departamento|carpeta)" });
        c.Valor = $"{dep}|{carpeta}";
        c.ModificadoPor = yo;
        await bd.SaveChangesAsync(ct);
    }

    /// <summary>El PDF de una factura. Con un destino elegido se prueba primero ese; si no se puede, va al de siempre.</summary>
    public async Task<bool> FacturaAsync(int yo, int idFactura, PeticionArchivar? elegido = null, CancellationToken ct = default)
    {
        try
        {
            var (pdf, fichero) = await facturas.PdfAsync(idFactura, ct);
            var nombre = Path.GetFileNameWithoutExtension(fichero);
            if (elegido is null) return await GuardarAsync(yo, "factura", nombre, pdf, fichero, ct);
            try
            {
                await documentos.GuardarGeneradoAsync(yo, nombre, "factura", elegido.Departamento, elegido.Carpeta, pdf, fichero, ct);
                return true;
            }
            catch (ExcepcionNegocio)
            {
                return await GuardarAsync(yo, "factura", nombre, pdf, fichero, ct);
            }
        }
        catch (Exception e)
        {
            return Fallo(e, "la factura " + idFactura);
        }
    }

    /// <summary>
    /// Lo que se descarga queda también en Archivos. Si ya estaba y su fichero sigue ahí no se crea otra versión; si falta
    /// (o un informe ha cambiado desde entonces), se guarda.
    /// </summary>
    public async Task<bool> AlDescargarAsync(int yo, string clase, byte[] contenido, string fichero, CancellationToken ct = default)
    {
        var nombre = Path.GetFileNameWithoutExtension(fichero);
        try
        {
            if (await YaGuardado(clase, nombre, await DestinoAsync(bd, clase, ct)).Select(d => d.RutaFichero).FirstOrDefaultAsync(ct) is { } ruta
                && (clase == "factura" ? await almacen.ExisteAsync(ruta, ct)   // cada PDF lleva su hora de creación: nunca salen dos iguales
                    : await almacen.LeerAsync(ruta, ct) is { } suyo && suyo.AsSpan().SequenceEqual(contenido)))
                return true;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return Fallo(e, nombre);
        }
        return await GuardarAsync(yo, clase, nombre, contenido, fichero, ct);
    }

    /// <summary>
    /// Guarda un fichero recién generado. Si ya estaba en Archivos, aunque lo hayan movido de carpeta, es una versión nueva.
    /// Lo hace la aplicación, no la persona: no hace falta que pueda entrar en ese departamento. Nunca falla: lo que se acaba
    /// de hacer (la factura, el cobro) ya está hecho, así que solo devuelve false y lo apunta en el registro.
    /// </summary>
    public async Task<bool> GuardarAsync(int yo, string clase, string nombre, byte[] contenido, string fichero, CancellationToken ct = default)
    {
        string? ruta = null;
        try
        {
            var tipo = clase == "factura" ? "factura" : "otro";
            var destino = await DestinoAsync(bd, clase, ct);
            var d = await YaGuardado(clase, nombre, destino).FirstOrDefaultAsync(ct);
            var carpeta = d is null ? ServicioDocumentos.Ruta(destino.Departamento!.Value, destino.Carpeta) : d.RutaFichero[..d.RutaFichero.LastIndexOf('/')];
            ruta = await almacen.GuardarAsync(new MemoryStream(contenido), fichero, ct, carpeta);
            if (d is null)
                bd.Documento.Add(new Documento { Nombre = nombre, Tipo = tipo, RutaFichero = ruta, IdDepartamento = destino.Departamento!.Value, SubidoPor = yo, FechaSubida = DateTime.Now, Version = 1 });
            else
            {
                d.RutaFichero = ruta;
                d.SubidoPor = yo;
            }
            await bd.SaveChangesAsync(ct);
            return true;
        }
        catch (Exception e)
        {
            if (ruta is not null)
                try { await almacen.BorrarAsync(ruta, CancellationToken.None); } catch (Exception) { /* queda un fichero suelto; el error de verdad va abajo */ }
            return Fallo(e, nombre);
        }
    }

    /// <summary>Dónde está guardada una factura, o null si no está en Archivos.</summary>
    public async Task<SitioArchivo?> FacturaGuardadaAsync(string numero, CancellationToken ct = default)
    {
        var d = await Generados("factura", numero).AsNoTracking().Include(x => x.IdDepartamentoNavigation).FirstOrDefaultAsync(ct);
        return d is null ? null : new SitioArchivo(d.IdDocumento, d.IdDepartamento, d.IdDepartamentoNavigation.Nombre, ServicioDocumentos.CarpetaDe(d.RutaFichero, d.IdDepartamento), d.Version);
    }

    /// <summary>Una factura se busca en todos los departamentos; lo demás, en el suyo.</summary>
    private IQueryable<Documento> YaGuardado(string clase, string nombre, DestinoArchivo destino) => clase == "factura"
        ? Generados("factura", nombre) : Generados("otro", nombre).Where(x => x.IdDepartamento == destino.Departamento);

    private IQueryable<Documento> Generados(string tipo, string nombre) =>
        bd.Documento.Where(d => d.Tipo == tipo && d.Nombre == nombre && !d.Eliminado).OrderByDescending(d => d.IdDocumento);

    private bool Fallo(Exception e, string que)
    {
        log.LogWarning(e, "No se ha podido guardar en Archivos: {Que}", que);
        bd.ChangeTracker.Clear();
        return false;
    }
}
