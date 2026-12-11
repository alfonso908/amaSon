using System.Text;
using AmaSonApi.Repositories;
using AmaSonApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using MySqlConnector;

var builder = WebApplication.CreateBuilder(args);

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
builder.Services.AddHttpClient<OpenRouteServiceCliente>(cliente =>
{
    var url = builder.Configuration["OpenRouteService:Url"] ?? builder.Configuration["Rutas:Url"]
        ?? "https://api.heigit.org/";
    var direccion = new Uri(url.TrimEnd('/') + "/");
    cliente.BaseAddress = direccion.Host == "api.openrouteservice.org"
        ? new Uri("https://api.heigit.org/")
        : direccion;
}).RemoveAllLoggers(); // Las consultas de geocodificación incluyen direcciones de entrega.

var conexion = builder.Configuration.GetConnectionString("AmaSonDb");
if (!string.IsNullOrWhiteSpace(conexion))
{
    builder.Services.AddSingleton(_ => new MySqlDataSourceBuilder(conexion).Build());
    builder.Services.AddSingleton<IRepartidorRepository, RepartidorRepositoryMySql>();
    builder.Services.AddSingleton<IRutaRepartoRepository, RutaRepartoRepositoryMySql>();
}
else if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSingleton<IRepartidorRepository, RepartidorRepositoryFake>();
    builder.Services.AddSingleton<IRutaRepartoRepository, RutaRepartoRepositoryDemo>();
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

app.UseAuthentication(); // ¿quién eres? (lee el token)
app.UseAuthorization();  // ¿puedes entrar aquí?

app.MapControllers();

app.Run();
