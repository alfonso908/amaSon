using System.Text;
using AmaSon.Infraestructura.Correo;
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
// - Desarrollo: si no hay ninguna, se crea una al azar en cada arranque. Por eso hay que volver a iniciar sesión al
//   reiniciar la API (iniciar-dev.bat le da una para toda la sesión).
// - Producción: hay que darle una clave propia y secreta (variable de entorno Jwt__Key).
if (builder.Environment.IsDevelopment() && string.IsNullOrEmpty(builder.Configuration["Jwt:Key"]))
{
    builder.Configuration["Jwt:Key"] = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
}
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Falta la clave 'Jwt:Key' (README, sección 6).");

// Todos los datos salen de MySQL: sin conexión, la API no arranca.
var conexion = builder.Configuration.GetConnectionString("AmaSonLectura");
if (string.IsNullOrWhiteSpace(conexion))
{
    throw new InvalidOperationException("Falta la conexión a MySQL 'ConnectionStrings:AmaSonLectura' (README, sección 4).");
}

// ---------- Servicios ----------

builder.Services.AddControllers();
builder.Services.Configure<OpcionesCorreo>(builder.Configuration.GetSection("Correo"));
builder.Services.AddSingleton<AlmacenAdjuntos>();
builder.Services.AddSingleton<EnviadorSmtp>();
builder.Services.AddSingleton<Justificante>();
builder.Services.AddMemoryCache();
builder.Services.AddTransient<PlanificadorRutas>();
builder.Services.AddSingleton<VigilanciaRutas>();
builder.Services.AddTransient<UbicadorPuntos>();
builder.Services.AddSingleton<CorreoPunto>();
builder.Services.AddHttpClient<OpenRouteServiceCliente>(cliente =>
{
    var url = builder.Configuration["OpenRouteService:Url"] ?? builder.Configuration["Rutas:Url"]
        ?? "https://api.heigit.org/";
    var direccion = new Uri(url.TrimEnd('/') + "/");
    cliente.BaseAddress = direccion.Host == "api.openrouteservice.org"
        ? new Uri("https://api.heigit.org/")
        : direccion;
}).RemoveAllLoggers(); // Las consultas de geocodificación incluyen direcciones de entrega.

builder.Services.AddSingleton(_ =>
{
    var opciones = new MySqlConnectionStringBuilder(conexion) { ConnectionReset = true, AllowLoadLocalInfile = false };
    // Cifrado obligatorio, salvo con un MySQL de este mismo equipo (el de XAMPP no trae certificado)
    opciones.SslMode = opciones.Server is "localhost" or "127.0.0.1" ? MySqlSslMode.Preferred : MySqlSslMode.Required;
    return new MySqlDataSourceBuilder(opciones.ConnectionString).Build();
});
builder.Services.AddSingleton<IRepartidorRepository, RepartidorRepositoryMySql>();
builder.Services.AddSingleton<IRutaRepartoRepository, RutaRepartoRepositoryMySql>();
builder.Services.AddSingleton<IRepartoRepository, RepartoRepositoryMySql>();
builder.Services.AddSingleton<IPuntoRecogidaRepository, PuntoRecogidaRepositoryMySql>();
builder.Services.AddSingleton<IPedidoRepository, PedidoRepositoryMySql>();
builder.Services.AddSingleton<IPaqueteAdminRepository, PaqueteAdminRepositoryMySql>();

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
    catch (MySqlException error) when (!contexto.Response.HasStarted)
    {
        var conflicto = error.SqlState == "45000";
        app.Logger.Log(conflicto ? LogLevel.Warning : LogLevel.Error, "Error MySQL ({Codigo})", error.Number);
        contexto.Response.Clear();
        await Results.Problem(statusCode: conflicto ? 409 : 503,
            title: conflicto ? "Cambio no permitido" : "Servicio no disponible",
            detail: "No se pudo completar la operación. Comprueba el estado antes de intentarlo de nuevo.")
            .ExecuteAsync(contexto);
    }
    catch (ArgumentException error) when (!contexto.Response.HasStarted
        && (error.StackTrace?.Contains("ConnectionString") == true || error.StackTrace?.Contains("DbConnectionOptions") == true))
    {
        app.Logger.LogError("Configuración de MySQL no válida");
        contexto.Response.Clear();
        await Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "Conexión mal configurada",
            detail: "El servicio no está disponible. Contacta con soporte.")
            .ExecuteAsync(contexto);
    }
});

app.UseAuthentication(); // ¿quién eres? (lee el token)
app.UseAuthorization();  // ¿puedes entrar aquí?

app.MapControllers();

// Para que Render compruebe que la API está viva (no toca la base de datos).
app.MapGet("/salud", () => Results.Ok("ok"));

app.Run();
