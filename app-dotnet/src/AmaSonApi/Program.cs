using System.Text;
using AmaSonApi.Repositories;
using AmaSonApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using MySqlConnector;

var builder = WebApplication.CreateBuilder(args);

// En Render (y otros alojamientos) el puerto llega en la variable PORT.
// En el portátil no existe y se usa el de launchSettings.json (5164).
var puerto = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(puerto))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{puerto}");
}

// Clave secreta para firmar los tokens.
// - Desarrollo: viene una de prueba en appsettings.Development.json (así funciona nada más clonar).
// - Producción: hay que darle una clave propia y secreta (user-secrets o variable de entorno Jwt__Key).
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new Exception("Falta la clave 'Jwt:Key'. Configúrala con user-secrets (README, sección 4).");

// ---------- Servicios ----------

builder.Services.AddControllers();
builder.Services.AddMemoryCache();
builder.Services.AddTransient<PlanificadorRutas>();
builder.Services.AddSingleton<RepartoFake>();
builder.Services.AddSingleton<PosicionesFurgonetas>();
builder.Services.AddSingleton<VigilanciaRutas>();
builder.Services.AddHttpClient<OpenRouteServiceCliente>(cliente =>
{
    var url = builder.Configuration["OpenRouteService:Url"] ?? builder.Configuration["Rutas:Url"]
        ?? "https://api.heigit.org/";
    var direccion = new Uri(url.TrimEnd('/') + "/");
    cliente.BaseAddress = direccion.Host == "api.openrouteservice.org"
        ? new Uri("https://api.heigit.org/")
        : direccion;
}).RemoveAllLoggers(); // Las consultas de geocodificación incluyen direcciones de entrega.

var lectura = builder.Configuration.GetConnectionString("AmaSonLectura");
var conexion = lectura ?? builder.Configuration.GetConnectionString("AmaSonDb");

// Datos:Temporales = true (en tus user-secrets): usar los datos de prueba en memoria aunque
// tengas guardada la conexión a MySQL. Así no hace falta borrarla. Solo en desarrollo.
var usarTemporales = builder.Environment.IsDevelopment()
    && builder.Configuration.GetValue<bool>("Datos:Temporales");
var soloLectura = lectura is not null && !usarTemporales;
// Los tokens de demostración no deben dar acceso a datos reales al cambiar de modo.
if (soloLectura && builder.Environment.IsDevelopment())
{
    jwtKey = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
    // AuthController firma con la configuración del proceso y JwtBearer valida con jwtKey.
    builder.Configuration["Jwt:Key"] = jwtKey;
}

if (!string.IsNullOrWhiteSpace(conexion) && !usarTemporales)
{
    builder.Services.AddSingleton(_ =>
    {
        if (lectura is null) return new MySqlDataSourceBuilder(conexion).Build();
        var opciones = new MySqlConnectionStringBuilder(lectura)
        {
            SslMode = MySqlSslMode.Required, ConnectionReset = true, AllowLoadLocalInfile = false
        };
        var huella = builder.Configuration["Datos:HuellaSha256"]
            ?? throw new InvalidOperationException("Falta la huella TLS del servidor de lectura.");
        return new MySqlDataSourceBuilder(opciones.ConnectionString)
            .UseRemoteCertificateValidationCallback((_, certificado, _, _) =>
                certificado != null && certificado.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256)
                    .Equals(huella, StringComparison.OrdinalIgnoreCase))
            .UseConnectionOpenedCallback(async (contexto, token) =>
            {
                await using var comando = new MySqlCommand("SET SESSION TRANSACTION READ ONLY", contexto.Connection);
                await comando.ExecuteNonQueryAsync(token);
            }).Build();
    });
    builder.Services.AddSingleton<IRepartidorRepository, RepartidorRepositoryMySql>();
    builder.Services.AddSingleton<IRutaRepartoRepository, RutaRepartoRepositoryMySql>();
    builder.Services.AddSingleton<IPuntoRecogidaRepository, PuntoRecogidaRepositoryMySql>();
    builder.Services.AddSingleton<IPedidoRepository, PedidoRepositoryMySql>();
}
else if (builder.Environment.IsDevelopment())
{
    // Una sola lista de cuentas en memoria: la usan el login, los repartidores y el alta de puntos
    builder.Services.AddSingleton<RepartidorRepositoryFake>();
    builder.Services.AddSingleton<IRepartidorRepository>(servicios => servicios.GetRequiredService<RepartidorRepositoryFake>());
    builder.Services.AddSingleton<IRutaRepartoRepository, RutaRepartoRepositoryDemo>();
    builder.Services.AddSingleton<IPuntoRecogidaRepository, PuntoRecogidaRepositoryDemo>();
    builder.Services.AddSingleton<IPedidoRepository, PedidoRepositoryDemo>();
}
else
{
    throw new InvalidOperationException("Falta ConnectionStrings:AmaSonDb.");
}

// Para proteger endpoints con [Authorize]: la API comprobará que el token
// que envía la app está firmado con nuestra clave y no ha caducado.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opciones =>
    {
        opciones.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddOpenApi();

// ---------- Aplicación ----------

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi(); // documentación en /openapi/v1.json
}

// Sin redirección a HTTPS mientras desarrollamos: el emulador llama por http://10.0.2.2:5164

// Si no se puede conectar con MySQL, responder con un mensaje claro (503) en vez de un error 500.
// La app lo enseña tal cual en pantalla.
app.Use(async (contexto, siguiente) =>
{
    try
    {
        await siguiente(contexto);
    }
    catch (MySqlException error) when (error.ErrorCode == MySqlErrorCode.UnableToConnectToHost
        && !contexto.Response.HasStarted)
    {
        app.Logger.LogError("No se puede conectar con la base de datos MySQL: {Mensaje}", error.Message);
        contexto.Response.Clear();
        await Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "Sin base de datos",
            detail: "La API no puede conectar con la base de datos (MySQL). Comprueba que el servidor MySQL "
                + "está encendido y que ConnectionStrings:AmaSonDb es correcta. Para usar los datos de prueba, "
                + "quita esa cadena de los secretos (README, sección 4).")
            .ExecuteAsync(contexto);
    }
});

app.UseAuthentication(); // ¿quién eres? (lee el token)
app.UseAuthorization();  // ¿puedes entrar aquí?

if (soloLectura)
{
    app.Use(async (contexto, siguiente) =>
    {
        var peticion = contexto.Request;
        // Login solo consulta el usuario. Las posiciones se guardan en memoria.
        if (HttpMethods.IsGet(peticion.Method) || HttpMethods.IsHead(peticion.Method)
            || (HttpMethods.IsPost(peticion.Method) && peticion.Path == "/api/auth/login")
            || (HttpMethods.IsPut(peticion.Method) && peticion.Path == "/api/reparto/posicion"))
        {
            await siguiente(contexto);
            return;
        }
        await Results.Problem(statusCode: 403, detail: "La base de datos está en modo de solo lectura.")
            .ExecuteAsync(contexto);
    });
}

app.MapControllers();

// Para que Render compruebe que la API está viva (no toca la base de datos).
app.MapGet("/salud", () => Results.Ok("ok"));

app.Run();
