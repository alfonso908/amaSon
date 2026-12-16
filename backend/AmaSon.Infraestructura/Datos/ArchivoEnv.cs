using MySqlConnector;

namespace AmaSon.Infraestructura.Datos;

/// <summary>Lee del .env de la raíz del proyecto los datos de la base de datos (BD_SERVIDOR, BD_PUERTO, BD_NOMBRE, BD_USUARIO, BD_PASSWORD).</summary>
public static class ArchivoEnv
{
    /// <summary>Cadena de conexión con los datos del .env, o null si no hay .env o sus datos BD_ están vacíos.</summary>
    public static string? CadenaConexion(string carpeta) => Lineas(carpeta) is { } l ? CadenaConexion(l) : null;

    /// <summary>Versión del servidor (BD_VERSION, por ejemplo 11.8.8-mariadb), o null si no está.</summary>
    public static string? Version(string carpeta) =>
        Lineas(carpeta) is { } l && Leer(l).GetValueOrDefault("BD_VERSION") is { Length: > 0 } v ? v : null;

    /// <summary>Un dato cualquiera del .env, o null si no está o está vacío.</summary>
    public static string? Valor(string carpeta, string clave) =>
        Lineas(carpeta) is { } l && Leer(l).GetValueOrDefault(clave) is { Length: > 0 } v ? v : null;

    private static string[]? Lineas(string carpeta)
    {
        for (var dir = new DirectoryInfo(carpeta); dir is not null; dir = dir.Parent)
        {
            var fichero = Path.Combine(dir.FullName, ".env");
            if (File.Exists(fichero)) return File.ReadAllLines(fichero);
        }
        return null;
    }

    public static string? CadenaConexion(IEnumerable<string> lineas)
    {
        var datos = Leer(lineas);
        string[] obligatorios = ["BD_SERVIDOR", "BD_NOMBRE", "BD_USUARIO", "BD_PASSWORD"];
        var faltan = obligatorios.Where(c => string.IsNullOrEmpty(datos.GetValueOrDefault(c))).ToList();
        if (faltan.Count == obligatorios.Length) return null;
        if (faltan.Count > 0)
            throw new InvalidOperationException($"Faltan datos de la base de datos en el .env: {string.Join(", ", faltan)}.");

        var puerto = datos.GetValueOrDefault("BD_PUERTO");
        if (!uint.TryParse(string.IsNullOrEmpty(puerto) ? "3306" : puerto, out var numero) || numero is 0 or > 65535)
            throw new InvalidOperationException("BD_PUERTO del .env tiene que ser un número de puerto, por ejemplo 3306.");

        return new MySqlConnectionStringBuilder
        {
            Server = datos["BD_SERVIDOR"], Port = numero, Database = datos["BD_NOMBRE"],
            UserID = datos["BD_USUARIO"], Password = datos["BD_PASSWORD"]
        }.ConnectionString;
    }

    private static Dictionary<string, string> Leer(IEnumerable<string> lineas)
    {
        var datos = new Dictionary<string, string>();
        foreach (var linea in lineas.Select(l => l.Trim()))
        {
            var igual = linea.IndexOf('=');
            if (linea.StartsWith('#') || igual < 1) continue;
            var valor = linea[(igual + 1)..].Trim();
            if (valor.Length >= 2 && (valor[0] is '\'' or '"') && valor[^1] == valor[0]) valor = valor[1..^1];
            datos[linea[..igual].Trim()] = valor;
        }
        return datos;
    }
}
