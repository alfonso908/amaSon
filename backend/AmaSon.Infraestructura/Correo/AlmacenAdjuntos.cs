using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Security.Authentication;
using FluentFTP;
using FluentFTP.Exceptions;
using Microsoft.Extensions.Configuration;

namespace AmaSon.Infraestructura.Correo;

/// <summary>El servidor de archivos no responde o no ha aceptado la operación. El detalle va dentro, para el registro.</summary>
public sealed class AlmacenNoDisponibleException(Exception? causa = null)
    : IOException("No se ha podido completar en el servidor de archivos. Inténtalo de nuevo en unos minutos; si sigue igual, avisa a administración.", causa);

/// <summary>
/// Guarda los adjuntos, los documentos y las firmas en el servidor FTP (Ftp:Servidor), siempre cifrado (FTPS).
/// Sin servidor FTP configurado (las pruebas), en una carpeta de este ordenador. En ruta_fichero va la ruta relativa
/// ("adjuntos/xxxx.pdf", "documentos/xxxx.txt"); el nombre que eligió el usuario nunca forma parte de la ruta.
/// </summary>
public sealed class AlmacenAdjuntos(IConfiguration config) : IAsyncDisposable
{
    /// <summary>Conexiones abiertas que se reutilizan: abrir una FTPS nueva (TLS y login) tarda segundos con el servidor remoto.</summary>
    private readonly ConcurrentBag<AsyncFtpClient> libres = new();
    private const int MaximoLibres = 4;
    private const int IntentosConexion = 4;

    /// <summary>
    /// Cuántas operaciones van a la vez; las demás esperan su turno. Sin esto, veinte personas subiendo a la vez pasan el límite de
    /// conexiones del servidor y a casi todas les falla. Debe ser menor que ese límite: cada copia de la API y cada FileZilla gasta las suyas.
    /// </summary>
    private readonly SemaphoreSlim turnos = new(Math.Max(1, int.TryParse(config["Ftp:MaximoConexiones"], out var maximo) ? maximo : 4));

    /// <summary>Carpetas de cada ruta ya listadas, para no recorrer el FTP en cada carga. Se actualiza al crear o borrar desde aquí.</summary>
    private readonly ConcurrentDictionary<string, (DateTime Hasta, List<string> Carpetas)> carpetas = new();
    // shortcut: lo que se cambie en el FTP desde fuera (FileZilla) tarda hasta 1 minuto en verse; si hiciera falta al momento, bajar el tiempo
    private static readonly TimeSpan DuracionCarpetas = TimeSpan.FromMinutes(1);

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
        var ruta = Segura($"{carpeta}/{Guid.NewGuid():N}{extension.ToLowerInvariant()}");
        await SubirAsync(contenido, ruta, ct);
        return ruta;
    }

    /// <summary>Vuelve a poner en su sitio un fichero que falta, con la misma ruta.</summary>
    public Task ReponerAsync(string ruta, byte[] contenido, CancellationToken ct = default) => SubirAsync(new MemoryStream(contenido), Segura(ruta), ct);

    /// <summary>El contenido del fichero, o null si ya no está.</summary>
    public async Task<byte[]?> LeerAsync(string ruta, CancellationToken ct = default)
    {
        Segura(ruta);
        if (!ConFtp) return File.Exists(Local(ruta)) ? await File.ReadAllBytesAsync(Local(ruta), ct) : null;
        return await ConFtpAsync(async ftp =>
        {
            if (!await ftp.FileExists(ruta, ct)) return null;
            using var ms = new MemoryStream();
            return await ftp.DownloadStream(ms, ruta, token: ct) ? ms.ToArray() : null;
        }, ct);
    }

    public async Task<bool> ExisteAsync(string ruta, CancellationToken ct = default)
    {
        Segura(ruta);
        if (!ConFtp) return File.Exists(Local(ruta));
        return await ConFtpAsync(ftp => ftp.FileExists(ruta, ct), ct);
    }

    public async Task BorrarAsync(string ruta, CancellationToken ct = default)
    {
        Segura(ruta);
        if (!ConFtp)
        {
            if (File.Exists(Local(ruta))) File.Delete(Local(ruta));
            return;
        }
        await ConFtpAsync(async ftp =>
        {
            if (await ftp.FileExists(ruta, ct)) await ftp.DeleteFile(ruta, ct);
            return true;
        }, ct);
    }

    /// <summary>Todas las carpetas que hay debajo de una (rutas relativas a ella, con /). Vacío si no existe.</summary>
    public async Task<List<string>> CarpetasAsync(string ruta, CancellationToken ct = default)
    {
        Segura(ruta);
        if (!ConFtp)
            return Directory.Exists(Local(ruta))
                ? Directory.EnumerateDirectories(Local(ruta), "*", SearchOption.AllDirectories)
                    .Select(d => Path.GetRelativePath(Local(ruta), d).Replace(Path.DirectorySeparatorChar, '/')).ToList()
                : [];
        var clave = ruta.Trim('/');
        if (carpetas.TryGetValue(clave, out var guardadas) && guardadas.Hasta > DateTime.UtcNow)
            lock (guardadas.Carpetas) return guardadas.Carpetas.ToList();
        var lista = await ConFtpAsync(async ftp =>
        {
            if (!await ftp.DirectoryExists(ruta, ct)) return new List<string>();
            var raiz = (await ftp.GetListing(ruta, FtpListOption.Recursive, ct))
                .Where(i => i.Type == FtpObjectType.Directory).Select(i => i.FullName).ToList();
            var prefijo = "/" + clave + "/";
            return raiz.Select(r => "/" + r.TrimStart('/')).Where(r => r.Contains(prefijo))
                .Select(r => r[(r.IndexOf(prefijo, StringComparison.Ordinal) + prefijo.Length)..]).ToList();
        }, ct);
        carpetas[clave] = (DateTime.UtcNow + DuracionCarpetas, lista);
        return lista.ToList();
    }

    public async Task CrearCarpetaAsync(string ruta, CancellationToken ct = default)
    {
        Segura(ruta);
        if (!ConFtp)
        {
            Directory.CreateDirectory(Local(ruta));
            return;
        }
        await ConFtpAsync(async ftp =>
        {
            // CreateDirectory devuelve false también cuando ya existe
            if (!await ftp.CreateDirectory(ruta, true, ct) && !await ftp.DirectoryExists(ruta, ct)) throw new AlmacenNoDisponibleException();
            return true;
        }, ct);
        AnotarCarpeta(ruta, true);
    }

    /// <summary>Mueve o renombra un fichero o una carpeta (con lo que tenga dentro).</summary>
    public async Task MoverAsync(string de, string a, bool esCarpeta, CancellationToken ct = default)
    {
        Segura(de);
        Segura(a);
        if (!ConFtp)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Local(a))!);
            if (esCarpeta) Directory.Move(Local(de), Local(a));
            else File.Move(Local(de), Local(a));
            return;
        }
        var hecho = await ConFtpAsync(async ftp =>
        {
            var padre = a[..Math.Max(0, a.LastIndexOf('/'))];
            if (padre.Length > 0) await ftp.CreateDirectory(padre, true, ct);
            return esCarpeta ? await ftp.MoveDirectory(de, a, FtpRemoteExists.NoCheck, ct) : await ftp.MoveFile(de, a, FtpRemoteExists.NoCheck, ct);
        }, ct);
        if (esCarpeta) carpetas.Clear();   // renombrar es raro: se vuelven a listar
        if (!hecho) throw new AlmacenNoDisponibleException();
    }

    /// <summary>Borra una carpeta con sus subcarpetas. Quien llama comprueba antes que no queda ningún fichero que se use.</summary>
    public async Task BorrarCarpetaAsync(string ruta, CancellationToken ct = default)
    {
        Segura(ruta);
        if (!ConFtp)
        {
            if (Directory.Exists(Local(ruta))) Directory.Delete(Local(ruta), true);
            return;
        }
        await ConFtpAsync(async ftp =>
        {
            if (await ftp.DirectoryExists(ruta, ct)) await ftp.DeleteDirectory(ruta, ct);
            return true;
        }, ct);
        AnotarCarpeta(ruta, false);
    }

    /// <summary>Sube al FTP los ficheros que se guardaron en disco antes de usar FTP, con la misma ruta. Devuelve cuántos.</summary>
    public async Task<int> SubirLocalesAsync(CancellationToken ct = default)
    {
        if (!ConFtp) throw new InvalidOperationException("Falta el servidor FTP (FTP_SERVIDOR en el .env).");
        if (!Directory.Exists(Base)) return 0;
        await using var ftp = await ConectarAsync(ct);
        var subidos = 0;
        // Solo las carpetas de ficheros: en la misma carpeta están las claves de cifrado, que no salen de este ordenador
        foreach (var fichero in new[] { "adjuntos", "documentos", "firmas", "productos" }.Select(c => Path.Combine(Base, c)).Where(Directory.Exists)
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
        var estado = await ConFtpAsync(ftp => ftp.UploadStream(contenido, ruta, FtpRemoteExists.Overwrite, createRemoteDir: true, token: ct), ct);
        if (estado != FtpStatus.Success) throw new AlmacenNoDisponibleException();
    }

    /// <summary>
    /// Hace la operación con una conexión libre, comprobada con un NOOP, o con una nueva. Al terminar bien la deja para la
    /// siguiente; si algo falla se cierra, para no reutilizar una conexión a medias.
    /// </summary>
    private async Task<T> ConFtpAsync<T>(Func<AsyncFtpClient, Task<T>> hacer, CancellationToken ct)
    {
        await turnos.WaitAsync(ct);
        try
        {
            return await ConConexionAsync(hacer, ct);
        }
        catch (Exception ex) when (ex is FtpException or SocketException or TimeoutException or AuthenticationException
            || ex is IOException and not AlmacenNoDisponibleException)
        {
            throw new AlmacenNoDisponibleException(ex);
        }
        finally
        {
            turnos.Release();
        }
    }

    private async Task<T> ConConexionAsync<T>(Func<AsyncFtpClient, Task<T>> hacer, CancellationToken ct)
    {
        AsyncFtpClient? ftp = null;
        while (ftp is null && libres.TryTake(out var libre))
        {
            if (await libre.IsStillConnected(2000, ct)) ftp = libre;
            else await libre.DisposeAsync();
        }
        ftp ??= await ConectarAsync(ct);
        T resultado;
        try
        {
            resultado = await hacer(ftp);
        }
        catch
        {
            await ftp.DisposeAsync();
            throw;
        }
        if (libres.Count < MaximoLibres) libres.Add(ftp);
        else await ftp.DisposeAsync();
        return resultado;
    }

    /// <summary>Apunta en las listas guardadas una carpeta creada (con sus padres) o borrada (con lo de dentro).</summary>
    private void AnotarCarpeta(string ruta, bool creada)
    {
        var limpia = ruta.Trim('/');
        foreach (var (clave, valor) in carpetas)
        {
            if (!limpia.StartsWith(clave + "/", StringComparison.Ordinal)) continue;
            var relativa = limpia[(clave.Length + 1)..];
            lock (valor.Carpetas)
            {
                if (creada)
                {
                    for (var i = relativa.IndexOf('/'); i > 0; i = relativa.IndexOf('/', i + 1))
                        if (!valor.Carpetas.Contains(relativa[..i])) valor.Carpetas.Add(relativa[..i]);
                    if (!valor.Carpetas.Contains(relativa)) valor.Carpetas.Add(relativa);
                }
                else valor.Carpetas.RemoveAll(c => c == relativa || c.StartsWith(relativa + "/", StringComparison.Ordinal));
            }
        }
    }

    /// <summary>Si ahora mismo se pueden leer y guardar archivos.</summary>
    public async Task<bool> DisponibleAsync(CancellationToken ct = default)
    {
        if (!ConFtp) return true;
        try { return await ConFtpAsync(_ => Task.FromResult(true), ct); }
        catch (Exception ex) when (ex is AlmacenNoDisponibleException or OperationCanceledException) { return false; }
    }

    /// <summary>Abre una conexión y la deja libre. Si el FTP no responde, no pasa nada: se intentará al usarlo.</summary>
    public async Task CalentarAsync()
    {
        if (!ConFtp) return;
        try { await ConFtpAsync(_ => Task.FromResult(true), CancellationToken.None); }
        catch (Exception) { /* sin FTP al arrancar: el error saldrá, con su mensaje, en la primera operación */ }
    }

    public async ValueTask DisposeAsync()
    {
        while (libres.TryTake(out var ftp)) await ftp.DisposeAsync();
    }

    /// <summary>
    /// Una ruta nunca puede salir de la carpeta de los ficheros. Quien llama ya limpia los nombres: esto es por si algún
    /// día se le escapa uno a alguien.
    /// </summary>
    public static string Segura(string ruta) =>
        string.IsNullOrWhiteSpace(ruta) || ruta.Contains('\\') || ruta.Contains('\0') || ruta.Split('/').Any(x => x.Trim() is "." or "..")
            ? throw new InvalidOperationException("La ruta del fichero no es válida.")
            : ruta;

    private string Local(string ruta) => Path.Combine(Base, ruta.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Conecta. Si el servidor está lleno (421: hay otro programa usándolo), espera un poco y lo vuelve a intentar.</summary>
    private async Task<AsyncFtpClient> ConectarAsync(CancellationToken ct)
    {
        for (var intento = 1; ; intento++)
        {
            try { return await AbrirAsync(ct); }
            catch (FtpCommandException ex) when (ex.CompletionCode == "421" && intento < IntentosConexion)
            {
                await Task.Delay(250 * intento, ct);
            }
        }
    }

    private async Task<AsyncFtpClient> AbrirAsync(CancellationToken ct)
    {
        var ftp = new AsyncFtpClient(config["Ftp:Servidor"], config["Ftp:Usuario"], config["Ftp:Password"],
            int.TryParse(config["Ftp:Puerto"], out var puerto) ? puerto : 21);
        ftp.Config.EncryptionMode = FtpEncryptionMode.Explicit;   // nunca se manda la contraseña ni un fichero sin cifrar
        ftp.Config.ConnectTimeout = 10_000;
        // shortcut: el servidor de docker usa un certificado hecho por él mismo; con uno real se deja en false
        ftp.Config.ValidateAnyCertificate = config["Ftp:CertificadoPropio"] == "true";
        try
        {
            await ftp.Connect(ct);
            return ftp;
        }
        catch
        {
            await ftp.DisposeAsync();
            throw;
        }
    }
}
