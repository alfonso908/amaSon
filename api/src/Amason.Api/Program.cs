using System.Security.Claims;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Amason.Api.Auth;
using Amason.Api.Correo;
using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// ---------- Base de datos ----------
builder.Services.AddDbContext<AmasonDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Amason")));

// ---------- Identity (usuarios y contraseñas) ----------
builder.Services
    .AddIdentityCore<Usuario>(o =>
    {
        o.User.RequireUniqueEmail = true;
        // Los mismos valores que la tabla configuracion de la BD (intentos_login_maximos, minutos_bloqueo_login)
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        // El mismo nombre en la cookie y en el JWT, para que MiddlewareSesionValida compruebe los dos igual
        o.ClaimsIdentity.SecurityStampClaimType = ClaimsUsuario.SelloSeguridad;
    })
    .AddEntityFrameworkStores<AmasonDbContext>()
    .AddErrorDescriber<ErroresIdentityEs>() // mensajes de error en español
    .AddSignInManager()
    .AddDefaultTokenProviders() // para confirmar correo / recuperar contraseña más adelante
    .AddClaimsPrincipalFactory<FabricaClaimsUsuario>();

// ---------- Autenticación: cookie para la web, JWT para la app ----------
var jwt = builder.Configuration.GetSection("Jwt").Get<OpcionesJwt>() ?? new OpcionesJwt();
if (jwt.Clave.Length < 32)
    throw new InvalidOperationException(
        "Falta Jwt:Clave (mínimo 32 caracteres). En desarrollo está en appsettings.Development.json.");
builder.Services.Configure<OpcionesJwt>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddSingleton<GeneradorJwt>();

const string CookieOJwt = "CookieOJwt";

builder.Services
    .AddAuthentication(o =>
    {
        o.DefaultScheme = CookieOJwt;
        o.DefaultChallengeScheme = CookieOJwt;
    })
    // Si la petición trae "Authorization: Bearer ..." se valida el JWT; si no, la cookie.
    .AddPolicyScheme(CookieOJwt, "Cookie (web) o JWT (app)", o =>
    {
        o.ForwardDefaultSelector = ctx =>
            ctx.Request.Headers.Authorization.ToString().StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? JwtBearerDefaults.AuthenticationScheme
                : IdentityConstants.ApplicationScheme;
    })
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // mantener los nombres de claims tal cual los generamos
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Emisor,
            ValidateAudience = true,
            ValidAudience = jwt.Audiencia,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = jwt.ClaveFirma(),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };
    })
    .AddIdentityCookies();

builder.Services.ConfigureApplicationCookie(o =>
{
    // Las claves con las que se firma la cookie (Data Protection) son de cada máquina; en producción
    // hay que configurar dónde se guardan (PersistKeysToFileSystem) para no cerrar todas las sesiones al reiniciar.
    o.Cookie.Name = "amason_sesion";
    o.Cookie.HttpOnly = true;                       // el JavaScript no puede leerla
    o.Cookie.SameSite = SameSiteMode.Strict;        // solo viaja desde nuestra propia web
    o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;

    // Es una API: en vez de redirigir a una página de login, devolver 401 / 403.
    o.Events.OnRedirectToLogin = ctx =>
    {
        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    o.Events.OnRedirectToAccessDenied = ctx =>
    {
        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

builder.Services.AddAuthorization();

// ---------- Límite de peticiones en los formularios públicos ----------
// Ojo: detrás de un proxy (en producción) hay que configurar ForwardedHeaders para ver la IP real.
builder.Services.Configure<OpcionesFormularioPublico>(builder.Configuration.GetSection("FormularioPublico"));
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(LimitesPeticiones.FormularioPublico, contexto =>
    {
        var limite = contexto.RequestServices.GetRequiredService<IOptions<OpcionesFormularioPublico>>().Value.SolicitudesPorHora;
        return RateLimitPartition.GetFixedWindowLimiter(
            contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocida",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = limite, Window = TimeSpan.FromHours(1), QueueLimit = 0 });
    });
});

// ---------- Correo ----------
// Una sola cuenta de Gmail para todo el correo externo. Su contraseña de aplicación,
// solo por user-secrets: dotnet user-secrets set "CuentaEmpresa:PasswordAplicacion" "..."
builder.Services.Configure<OpcionesCuentaEmpresa>(builder.Configuration.GetSection("CuentaEmpresa"));
builder.Services.AddScoped<PoliticaCorreo>();
builder.Services.AddScoped<Retenidos>();
builder.Services.AddScoped<ListaConfianza>();
builder.Services.AddScoped<CorreoInterno>();
builder.Services.AddScoped<CorreoExterno>();
builder.Services.AddScoped<RecepcionCorreo>();
builder.Services.Configure<OpcionesSmtp>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddScoped<IEnvioCorreo, EnvioCorreoSmtp>();
// Recepción: lee la bandeja de la empresa por IMAP (solo si Imap:Activo = true)
builder.Services.Configure<OpcionesImap>(builder.Configuration.GetSection("Imap"));
builder.Services.AddScoped<ILectorCorreo, LectorImap>();
builder.Services.AddHostedService<ServicioImap>();

// ---------- API ----------
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    // Crea la BD SQLite y mete datos de prueba. NUNCA en producción.
    // Cuando el modelo esté estable, pasad a migraciones (dotnet ef migrations add Inicial).
    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<AmasonDbContext>();
        db.Database.EnsureCreated();
        // Al desarrollar, la copia de los datos de la BD MySQL; los tests usan los suyos (FabricaApi)
        if (app.Configuration["DatosPrueba:Conjunto"] == "Tests")
            DatosPrueba.Sembrar(db);
        else
            DatosBaseDatos.Sembrar(db);
    }

    app.MapOpenApi();
    app.MapScalarApiReference(); // interfaz para probar la API en /scalar
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseMiddleware<MiddlewareSesionValida>();        // sesiones de cuentas dadas de baja o con contraseña / rol cambiados: fuera
app.UseMiddleware<MiddlewarePasswordProvisional>(); // con contraseña provisional, solo yo / logout / cambiar-password
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.Run();

public partial class Program { }
