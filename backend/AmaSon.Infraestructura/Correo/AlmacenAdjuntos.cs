using FluentFTP;
using Microsoft.Extensions.Configuration;

namespace AmaSon.Infraestructura.Correo;

/// <summary>
/// Guarda los adjuntos, los documentos y las firmas en el servidor FTP (Ftp:Servidor), siempre cifrado (FTPS).
/// Sin servidor FTP configurado (las pruebas), en una carpeta de este ordenador. En ruta_fichero va la ruta relativa
/// ("adjuntos/xxxx.pdf", "documentos/xxxx.txt"); el nombre que eligió el usuario nunca forma parte de la ruta.
/// </summary>
public sealed class AlmacenAdjuntos(IConfiguration config)
{
    private bool ConFtp => !string.IsNullOrWhiteSpace(config["Ftp:Servidor"]);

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
        await SubirAsync(contenido, ruta, ct);
        return ruta;
    }

    /// <summary>El contenido del fichero, o null si ya no está.</summary>
    public async Task<byte[]?> LeerAsync(string ruta, CancellationToken ct = default)
    {
        if (!ConFtp) return File.Exists(Local(ruta)) ? await File.ReadAllBytesAsync(Local(ruta), ct) : null;
        await using var ftp = await ConectarAsync(ct);
        if (!await ftp.FileExists(ruta, ct)) return null;
        using var ms = new MemoryStream();
        return await ftp.DownloadStream(ms, ruta, token: ct) ? ms.ToArray() : null;
    }

    public async Task<bool> ExisteAsync(string ruta, CancellationToken ct = default)
    {
        if (!ConFtp) return File.Exists(Local(ruta));
        await using var ftp = await ConectarAsync(ct);
        return await ftp.FileExists(ruta, ct);
    }

    public async Task BorrarAsync(string ruta, CancellationToken ct = default)
    {
        if (!ConFtp)
        {
            if (File.Exists(Local(ruta))) File.Delete(Local(ruta));
            return;
        }
        await using var ftp = await ConectarAsync(ct);
        if (await ftp.FileExists(ruta, ct)) await ftp.DeleteFile(ruta, ct);
    }

    /// <summary>Sube al FTP los ficheros que se guardaron en disco antes de usar FTP, con la misma ruta. Devuelve cuántos.</summary>
    public async Task<int> SubirLocalesAsync(CancellationToken ct = default)
    {
        if (!ConFtp) throw new InvalidOperationException("Falta el servidor FTP (FTP_SERVIDOR en el .env).");
        if (!Directory.Exists(Base)) return 0;
        await using var ftp = await ConectarAsync(ct);
        var subidos = 0;
        // Solo las carpetas de ficheros: en la misma carpeta están las claves de cifrado, que no salen de este ordenador
        foreach (var fichero in new[] { "adjuntos", "documentos", "firmas" }.Select(c => Path.Combine(Base, c)).Where(Directory.Exists)
                     .SelectMany(c => Directory.EnumerateFiles(c, "*", SearchOption.AllDirectories)))
        {
            var ruta = Path.GetRelativePath(Base, fichero).Replace(Path.DirectorySeparatorChar, '/');
            if (await ftp.UploadFile(fichero, ruta, FtpRemoteExists.Skip, createRemoteDir: true, token: ct) == FtpStatus.Success)
                subidos++;
        }
        return subidos;
    }

    private async Task SubirAsync(Stream contenido, string ruta, CancellationToken ct)
    {
        if (!ConFtp)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Local(ruta))!);
            await using var fichero = File.Create(Local(ruta));
            await contenido.CopyToAsync(fichero, ct);
            return;
        }
        await using var ftp = await ConectarAsync(ct);
        if (await ftp.UploadStream(contenido, ruta, FtpRemoteExists.Overwrite, createRemoteDir: true, token: ct) != FtpStatus.Success)
            throw new IOException("No se ha podido guardar el fichero en el servidor FTP.");
    }

    private string Local(string ruta) => Path.Combine(Base, ruta.Replace('/', Path.DirectorySeparatorChar));

    private async Task<AsyncFtpClient> ConectarAsync(CancellationToken ct)
    {
        var ftp = new AsyncFtpClient(config["Ftp:Servidor"], config["Ftp:Usuario"], config["Ftp:Password"],
            int.TryParse(config["Ftp:Puerto"], out var puerto) ? puerto : 21);
        ftp.Config.EncryptionMode = FtpEncryptionMode.Explicit;   // nunca se manda la contraseña ni un fichero sin cifrar
        ftp.Config.ConnectTimeout = 10_000;
        // shortcut: el servidor de docker usa un certificado hecho por él mismo; con uno real se deja en false
        ftp.Config.ValidateAnyCertificate = config["Ftp:CertificadoPropio"] == "true";
        await ftp.Connect(ct);
        return ftp;
    }
}
