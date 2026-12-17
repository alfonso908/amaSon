using System.IO.Compression;
using System.Text;

namespace AmaSon.Aplicacion.Comun;

/// <summary>
/// Comprueba los ficheros que se suben: que no estén vacíos, que no pesen demasiado y que por dentro sean lo que dice su
/// extensión. Un programa renombrado a factura.pdf no entra.
/// </summary>
public static class Ficheros
{
    private const int BytesDeMuestra = 8192;

    /// <summary>Los que un correo no puede llevar: se ejecutan al abrirlos (Gmail tampoco los deja salir).</summary>
    private static readonly HashSet<string> Ejecutables =
        [".exe", ".msi", ".bat", ".cmd", ".com", ".scr", ".pif", ".ps1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta", ".jar", ".dll", ".lnk", ".reg", ".cpl", ".apk"];

    /// <summary>Documento de la oficina: tamaño, extensión de la lista y contenido.</summary>
    public static void ComprobarDocumento(string nombre, long tamano, Stream contenido)
    {
        if (tamano <= 0) throw new ExcepcionNegocio(400, "Elige un fichero. Si lo has elegido, está vacío.");
        if (tamano > Oficina.ServicioDocumentos.TamanoMaximo) throw new ExcepcionNegocio(400, "El fichero puede tener como mucho 10 MB.");
        if (!Oficina.ServicioDocumentos.Extensiones.Contains(Path.GetExtension(nombre).ToLowerInvariant()))
            throw new ExcepcionNegocio(400, "Ese tipo de fichero no se puede subir. Valen PDF, documentos de Office u OpenOffice, texto, CSV, imágenes y ZIP.");
        ComprobarContenido(nombre, contenido);
    }

    /// <summary>Adjunto de un correo: vale cualquier tipo menos los programas. El tamaño lo mira el correo.</summary>
    public static void ComprobarAdjunto(string nombre, Stream contenido)
    {
        if (Ejecutables.Contains(Path.GetExtension(nombre).ToLowerInvariant()) || Muestra(contenido).AsSpan().StartsWith("MZ"u8))
            throw new ExcepcionNegocio(400, $"«{nombre}» es un programa y no se puede mandar por correo.");
        ComprobarContenido(nombre, contenido);
    }

    private static void ComprobarContenido(string nombre, Stream contenido)
    {
        if (EsLoQueDice(Path.GetExtension(nombre).ToLowerInvariant(), contenido)) return;
        throw new ExcepcionNegocio(400, $"«{Path.GetFileName(nombre)}» está dañado o no es un fichero {Path.GetExtension(nombre)} de verdad. Ábrelo, guárdalo otra vez y súbelo de nuevo.");
    }

    /// <summary>Si el contenido corresponde a la extensión. De una extensión que no conoce no puede decir que no.</summary>
    public static bool EsLoQueDice(string extension, Stream contenido)
    {
        var b = Muestra(contenido);
        return extension switch
        {
            ".pdf" => b.AsSpan(0, Math.Min(b.Length, 1024)).IndexOf("%PDF-"u8) >= 0,
            ".png" => Empieza(b, [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
            ".jpg" or ".jpeg" => Empieza(b, [0xFF, 0xD8, 0xFF]),
            ".gif" => Empieza(b, "GIF87a"u8) || Empieza(b, "GIF89a"u8),
            ".webp" => Empieza(b, "RIFF"u8) && b.Length >= 12 && b.AsSpan(8, 4).SequenceEqual("WEBP"u8),
            ".doc" => EsOle(b) || Empieza(b, "{\\rtf"u8),
            ".xls" or ".ppt" => EsOle(b),
            // Con contraseña, Office guarda los nuevos dentro del formato antiguo
            ".docx" => EsOle(b) || TieneEntrada(contenido, "word/"),
            ".xlsx" => EsOle(b) || TieneEntrada(contenido, "xl/"),
            ".pptx" => EsOle(b) || TieneEntrada(contenido, "ppt/"),
            ".odt" or ".ods" or ".odp" => TieneEntrada(contenido, "content.xml"),
            ".zip" => TieneEntrada(contenido, ""),
            ".txt" or ".csv" => EsTexto(b),
            _ => true,
        };
    }

    private static bool Empieza(byte[] b, ReadOnlySpan<byte> firma) => b.AsSpan().StartsWith(firma);

    private static bool EsOle(byte[] b) => Empieza(b, [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1]);

    /// <summary>El texto no tiene bytes a cero, salvo en UTF-16 (que empieza con su marca).</summary>
    private static bool EsTexto(byte[] b) => Empieza(b, [0xFF, 0xFE]) || Empieza(b, [0xFE, 0xFF]) || !b.Contains((byte)0);

    /// <summary>Si es un ZIP que se puede abrir y tiene algo dentro que empiece así. Solo lee el índice, no descomprime nada.</summary>
    private static bool TieneEntrada(Stream contenido, string prefijo)
    {
        var posicion = contenido.Position;
        try
        {
            using var zip = new ZipArchive(contenido, ZipArchiveMode.Read, leaveOpen: true, Encoding.UTF8);
            return zip.Entries.Any(e => e.FullName.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase));
        }
        catch (InvalidDataException)
        {
            return false;
        }
        finally
        {
            contenido.Position = posicion;
        }
    }

    /// <summary>El principio del fichero, dejándolo como estaba para guardarlo después.</summary>
    private static byte[] Muestra(Stream contenido)
    {
        var posicion = contenido.Position;
        var b = new byte[BytesDeMuestra];
        var leidos = contenido.ReadAtLeast(b, b.Length, throwOnEndOfStream: false);
        contenido.Position = posicion;
        return b[..leidos];
    }
}
