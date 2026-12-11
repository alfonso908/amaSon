using System.Text;
using AmaSonApi.Repositories;
using AmaSonApi.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Clave secreta para firmar los tokens.
// - Desarrollo: viene una de prueba en appsettings.Development.json (así funciona nada más clonar).
// - Producción: hay que darle una clave propia y secreta (user-secrets o variable de entorno Jwt__Key).
var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new Exception("Falta la clave 'Jwt:Key'. Configúrala con user-secrets (README, sección 4).");

// ---------- Servicios ----------

builder.Services.AddControllers();

// De momento usamos repartidores de prueba en memoria.
// Cuando tengamos MySQL, solo habrá que cambiar esta línea.
builder.Services.AddSingleton<IRepartidorRepository, RepartidorRepositoryFake>();

// Cliente para pedir rutas en coche a OpenRouteService (clave en user-secrets).
builder.Services.AddHttpClient<OpenRouteServiceCliente>();
// Pedidos del día y entregas (en memoria hasta que haya BD)
builder.Services.AddSingleton<RepartoFake>();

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
