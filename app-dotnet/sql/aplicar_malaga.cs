#:package MySqlConnector@2.6.2
#:property PublishAot=false
// Ejecuta direcciones_malaga.sql en la base de datos que usa la API (la de los user-secrets).
// Antes enseña qué hay fuera de Málaga, guarda una copia de lo que va a cambiar y pide confirmación.
// Se abre con cambiar-direcciones-malaga.bat.
using System.Globalization;
using System.Text;
using System.Text.Json;
using MySqlConnector;

Console.OutputEncoding = Encoding.UTF8;
var conexion = Environment.GetEnvironmentVariable("ConnectionStrings__AmaSonLectura") ?? LeerSecreto();
var opciones = string.IsNullOrWhiteSpace(conexion) ? PedirConexion() : new MySqlConnectionStringBuilder(conexion);
if (opciones.Server == "" || opciones.Database == "" || opciones.UserID == "")
    return Salir("Faltan datos de la conexión: no se ha cambiado nada.");

opciones.AllowUserVariables = true;
opciones.DefaultCommandTimeout = 120;
opciones.SslMode = opciones.Server is "localhost" or "127.0.0.1" ? MySqlSslMode.Preferred : MySqlSslMode.Required;

try
{
    await using var mysql = new MySqlConnection(opciones.ConnectionString);
    await mysql.OpenAsync();
    Console.WriteLine($"Base de datos: {opciones.Database} en {opciones.Server}\n");

    var fuera = await Filas("""
        SELECT 'Paquetes', COUNT(*) FROM paquete WHERE cp_destino NOT LIKE '290%'
        UNION ALL SELECT 'Puntos de recogida', COUNT(*) FROM punto_colaborador WHERE codigo_postal NOT LIKE '290%'
        UNION ALL SELECT 'Clientes', COUNT(*) FROM cliente WHERE direccion IS NOT NULL AND COALESCE(codigo_postal, '') NOT LIKE '290%'
        UNION ALL SELECT 'Direcciones de clientes', COUNT(*) FROM direccion WHERE codigo_postal NOT LIKE '290%'
        UNION ALL SELECT 'Proveedores', COUNT(*) FROM proveedor WHERE direccion IS NOT NULL AND direccion NOT LIKE '%, 290__ Málaga'
        UNION ALL SELECT 'Almacenes', COUNT(*) FROM almacen WHERE codigo_postal NOT LIKE '290%'
        UNION ALL SELECT 'Pasos de paquetes', COUNT(*) FROM evento_seguimiento WHERE latitud NOT BETWEEN 36.6 AND 36.85 OR longitud NOT BETWEEN -4.7 AND -4.2
        """);
    Console.WriteLine("Fuera de Málaga capital:");
    foreach (var fila in fuera)
        Console.WriteLine($"  {fila[0],-25} {fila[1]}");

    Console.Write("\nEsto cambia la base de datos que compartís. Escribe MALAGA para continuar: ");
    if (Console.ReadLine()?.Trim().ToUpperInvariant() is not ("MALAGA" or "MÁLAGA"))
        return Salir("Cancelado: no se ha cambiado nada.");

    var copia = await GuardarCopia();
    Console.WriteLine($"\nCopia de los datos de antes: {copia}");

    var script = Path.Combine(Environment.CurrentDirectory, "sql", "direcciones_malaga.sql");
    var resultado = (await Filas(await File.ReadAllTextAsync(script))).Last();
    Console.WriteLine("\nHecho. Quedan fuera de Málaga:");
    Console.WriteLine($"  Paquetes {resultado[0]} · Puntos {resultado[1]} · Clientes {resultado[2]} · Direcciones {resultado[3]} · Pasos {resultado[4]}");
    return 0;

    async Task<List<object?[]>> Filas(string sql)
    {
        var filas = new List<object?[]>();
        await using var comando = new MySqlCommand(sql, mysql);
        await using var lector = await comando.ExecuteReaderAsync();
        do
        {
            while (await lector.ReadAsync())
            {
                var valores = new object[lector.FieldCount];
                lector.GetValues(valores);
                filas.Add(valores.Select(valor => valor is DBNull ? null : valor).ToArray());
            }
        } while (await lector.NextResultAsync());
        return filas;
    }

    // Un .sql con los valores de antes: importándolo se vuelve atrás. Va fuera del proyecto porque tiene datos de clientes.
    async Task<string> GuardarCopia()
    {
        (string Tabla, string Id, string[] Columnas)[] tablas =
        [
            ("punto_colaborador", "id_usuario", ["direccion", "ciudad", "codigo_postal", "latitud", "longitud"]),
            ("paquete", "id_paquete", ["direccion_destino", "cp_destino"]),
            ("direccion", "id_direccion", ["direccion", "ciudad", "codigo_postal", "provincia"]),
            ("cliente", "id_cliente", ["direccion", "ciudad", "codigo_postal"]),
            ("proveedor", "id_proveedor", ["direccion"]),
            ("almacen", "id_almacen", ["direccion", "ciudad", "codigo_postal", "latitud", "longitud"]),
            ("configuracion", "id_configuracion", ["valor"]),
            ("evento_seguimiento", "id_evento", ["ciudad", "latitud", "longitud"]),
            ("incidencia_paquete", "id_incidencia_paquete", ["latitud", "longitud"]),
            ("posicion_vehiculo", "id_posicion", ["latitud", "longitud"]),
            ("ruta", "id_ruta", ["recorrido_previsto"])
        ];
        var texto = new StringBuilder("SET NAMES utf8mb4;\nSTART TRANSACTION;\n");
        foreach (var (tabla, id, columnas) in tablas)
        {
            var filtro = tabla == "configuracion" ? " WHERE clave = 'direccion_empresa'" : "";
            foreach (var fila in await Filas($"SELECT {id}, {string.Join(", ", columnas)} FROM {tabla}{filtro}"))
                texto.Append($"UPDATE {tabla} SET ")
                    .AppendJoin(", ", columnas.Select((columna, i) => $"{columna} = {Literal(fila[i + 1])}"))
                    .Append($" WHERE {id} = {Literal(fila[0])};\n");
        }
        texto.Append("COMMIT;\n");

        var ruta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            $"amason-antes-de-malaga-{DateTime.Now:yyyyMMdd-HHmmss}.sql");
        await File.WriteAllTextAsync(ruta, texto.ToString(), new UTF8Encoding(false));
        return ruta;
    }
}
catch (MySqlException error)
{
    return Salir($"MySQL ha dado un error y no se ha cambiado ninguna dirección:\n  {error.Number}: {error.Message}");
}

static string Literal(object? valor) => valor switch
{
    null => "NULL",
    string texto => $"'{texto.Replace("\\", "\\\\").Replace("'", "''").Replace("\n", "\\n").Replace("\r", "\\r")}'",
    IFormattable numero => numero.ToString(null, CultureInfo.InvariantCulture),
    _ => throw new InvalidOperationException($"Tipo no previsto: {valor.GetType().Name}")
};

static string? LeerSecreto()
{
    var ruta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Microsoft", "UserSecrets", "dc3596cf-e7f7-4e26-bbe5-b2622875b171", "secrets.json");
    if (!File.Exists(ruta))
        return null;

    using var json = JsonDocument.Parse(File.ReadAllText(ruta),
        new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
    if (json.RootElement.TryGetProperty("ConnectionStrings:AmaSonLectura", out var valor))
        return valor.GetString();
    // También se puede haber escrito a mano como { "ConnectionStrings": { "AmaSonLectura": "..." } }
    return json.RootElement.TryGetProperty("ConnectionStrings", out var grupo) && grupo.ValueKind == JsonValueKind.Object
        && grupo.TryGetProperty("AmaSonLectura", out valor) ? valor.GetString() : null;
}

// Sin conexión guardada se piden los datos. Solo se usan ahora: no se guardan en ningún sitio.
static MySqlConnectionStringBuilder PedirConexion()
{
    Console.WriteLine("Este PC no tiene guardada la conexión de la API. Escribe los datos de la base de datos");
    Console.WriteLine("(son los de ConnectionStrings__AmaSonLectura en Render; no se guardan).\n");
    var datos = new MySqlConnectionStringBuilder { Server = Preguntar("Servidor"), Port = 3306 };
    if (uint.TryParse(Preguntar("Puerto (Intro = 3306)"), out var puerto))
        datos.Port = puerto;
    datos.Database = Preguntar("Base de datos");
    datos.UserID = Preguntar("Usuario");
    Console.Write("Contraseña (no se ve al escribir): ");
    datos.Password = LeerOculto();
    Console.WriteLine("\n");
    return datos;
}

static string Preguntar(string dato)
{
    Console.Write($"{dato}: ");
    return Console.ReadLine()?.Trim() ?? "";
}

static string LeerOculto()
{
    if (Console.IsInputRedirected)
        return Console.ReadLine() ?? "";

    var texto = new StringBuilder();
    while (Console.ReadKey(intercept: true) is var tecla && tecla.Key != ConsoleKey.Enter)
    {
        if (tecla.Key == ConsoleKey.Backspace)
            texto.Length = Math.Max(0, texto.Length - 1);
        else if (!char.IsControl(tecla.KeyChar))
            texto.Append(tecla.KeyChar);
    }
    return texto.ToString();
}

static int Salir(string mensaje)
{
    Console.WriteLine($"\n{mensaje}");
    return 1;
}
