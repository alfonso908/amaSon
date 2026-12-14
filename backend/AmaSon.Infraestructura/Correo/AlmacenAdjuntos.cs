using Microsoft.Extensions.Configuration;

namespace AmaSon.Infraestructura.Correo;

/// <summary>
/// Guarda los adjuntos y los documentos en disco, fuera del repositorio. En ruta_fichero va la ruta relativa
/// ("adjuntos/xxxx.pdf", "documentos/xxxx.txt"); el nombre que eligió el usuario nunca forma parte de la ruta.
/// </summary>
public sealed class AlmacenAdjuntos(IConfiguration config)
{
    private string Base
    {
        get
        {
            var carpeta = config["Adjuntos:Carpeta"];
            return string.IsNullOrWhiteSpace(carpeta)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "amason")
                : carpeta;
        }
    }

    public async Task<string> GuardarAsync(Stream contenido, string nombre, CancellationToken ct = default, string carpeta = "adjuntos")
    {
        var extension = Path.GetExtension(nombre);
        if (extension.Length > 10 || extension.Any(c => !char.IsLetterOrDigit(c) && c != '.')) extension = "";
        var ruta = $"{carpeta}/{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var completa = RutaCompleta(ruta);
        Directory.CreateDirectory(Path.GetDirectoryName(completa)!);
        await using var fichero = File.Create(completa);
        await contenido.CopyToAsync(fichero, ct);
        return ruta;
    }

    public string RutaCompleta(string ruta) => Path.Combine(Base, ruta.Replace('/', Path.DirectorySeparatorChar));

    public bool Existe(string ruta) => File.Exists(RutaCompleta(ruta));

    public void Borrar(string ruta)
    {
        if (Existe(ruta)) File.Delete(RutaCompleta(ruta));
    }
}
