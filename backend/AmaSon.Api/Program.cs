using AmaSon.Api.Comandos;
using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion;
using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Infraestructura.Datos;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Los datos de la base de datos del .env, si están rellenos, mandan sobre user-secrets. Las pruebas no lo leen nunca:
// escriben datos y tienen su propia conexión (AMASON_TEST_BD).
if (!builder.Environment.IsEnvironment("Testing") && ArchivoEnv.CadenaConexion(builder.Environment.ContentRootPath) is { } conexion)
{
    builder.Configuration["ConnectionStrings:Amason"] = conexion;
    if (ArchivoEnv.Version(builder.Environment.ContentRootPath) is { } version)
        builder.Configuration["BaseDatos:Version"] = version;
}

// El servidor FTP de los ficheros, también del .env
if (!builder.Environment.IsEnvironment("Testing"))
    foreach (var (env, clave) in new[] { ("FTP_SERVIDOR", "Servidor"), ("FTP_PUERTO", "Puerto"), ("FTP_USUARIO", "Usuario"), ("FTP_PASSWORD", "Password"), ("FTP_CERTIFICADO_PROPIO", "CertificadoPropio") })
        if (ArchivoEnv.Valor(builder.Environment.ContentRootPath, env) is { } valor)
            builder.Configuration[$"Ftp:{clave}"] = valor;

// Los históricos de rutas (PostgreSQL) y de recibos (BaseX), opcionales
if (!builder.Environment.IsEnvironment("Testing"))
    foreach (var (env, clave) in new[] { ("PG_SERVIDOR", "Postgres:Servidor"), ("PG_PUERTO", "Postgres:Puerto"), ("PG_PASSWORD", "Postgres:Password"), ("BASEX_URL", "BaseX:Url"), ("BASEX_PASSWORD", "BaseX:Password") })
        if (ArchivoEnv.Valor(builder.Environment.ContentRootPath, env) is { } valor)
            builder.Configuration[clave] = valor;

// La dirección pública de la web, para los enlaces de los correos
if (!builder.Environment.IsEnvironment("Testing") && ArchivoEnv.Valor(builder.Environment.ContentRootPath, "WEB_URL") is { Length: > 0 } urlWeb)
    builder.Configuration["Correo:UrlWeb"] = urlWeb;

// La clave de las rutas por calles (OpenRouteService), la misma que usa la app móvil
if (!builder.Environment.IsEnvironment("Testing") && ArchivoEnv.Valor(builder.Environment.ContentRootPath, "ORS_CLAVE") is { } ors)
    builder.Configuration["OpenRouteService:ApiKey"] = ors;

builder.Services.AddAplicacion(builder.Configuration);
// Un campo con un formato que no es el suyo (letras en un número, una fecha a medias) o un fichero que no llega
builder.Services.AddControllers().ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = _ =>
    new ObjectResult(new ProblemDetails { Status = 400, Title = "Revisa los datos: falta algún campo o tiene un formato que no vale." }) { StatusCode = 400 });
builder.Services.AddHostedService<AmaSon.Api.Servicios.SimuladorEnSegundoPlano>();
builder.Services.AddHostedService<AmaSon.Api.Servicios.CorreoEnSegundoPlano>();
builder.Services.AddLimitesPeticiones();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<ServicioTokens>((o, tokens) =>
    {
        o.MapInboundClaims = false;
        o.TokenValidationParameters = tokens.Parametros(PropositoToken.Acceso);
    });
builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, ProveedorPoliticasPermiso>();
builder.Services.AddScoped<IAuthorizationHandler, ManejadorPermiso>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, ResultadoAutorizacion>();

var origenes = builder.Configuration.GetSection("Cors:Origenes").Get<string[]>() ?? ["http://localhost:4200"];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(origenes).AllowAnyHeader().AllowAnyMethod().WithExposedHeaders(ClavesContexto.CabeceraGuardado)));

var app = builder.Build();

if (args is ["vincular-empresa", var cif])
    return await VincularEmpresa.EjecutarAsync(app.Services, cif);
if (args is ["subir-ficheros-ftp"])
{
    Console.WriteLine($"Ficheros subidos al FTP: {await app.Services.GetRequiredService<AmaSon.Infraestructura.Correo.AlmacenAdjuntos>().SubirLocalesAsync()}");
    return 0;
}

// Falla al arrancar, y no en el primer login, si falta el secreto de JWT
app.Services.GetRequiredService<IOptions<OpcionesJwt>>().Value.ClaveFirma();
// Deja abierta una conexión con el FTP para que la primera pantalla de archivos no espere a conectarse
_ = app.Services.GetRequiredService<AmaSon.Infraestructura.Correo.AlmacenAdjuntos>().CalentarAsync();

app.UseMiddleware<CajaNegraMiddleware>();
app.UseMiddleware<ErroresMiddleware>();
app.UseRouting();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
// Para ver en el navegador que la API está encendida; todo lo demás va en /api
app.MapGet("/", () => Results.Text("API de amaSón funcionando. La web está en http://localhost:4200 y las rutas de la API empiezan por /api.", "text/plain; charset=utf-8"));
// Para vigilar si el servicio está disponible: 200 si responden la base de datos y los archivos, 503 si falla alguno
app.MapGet("/salud", async (AmasonContext bd, AmaSon.Infraestructura.Correo.AlmacenAdjuntos almacen, CancellationToken ct) =>
{
    using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
    limite.CancelAfter(TimeSpan.FromSeconds(10));
    var archivos = almacen.DisponibleAsync(limite.Token);
    bool baseDatos;
    try { baseDatos = await bd.Database.CanConnectAsync(limite.Token); }
    catch (OperationCanceledException) { baseDatos = false; }
    var correcto = baseDatos & await archivos;
    return Results.Json(new { estado = correcto ? "ok" : "fallo", baseDatos, archivos = await archivos }, statusCode: correcto ? 200 : 503);
});

await app.RunAsync();
return 0;

public partial class Program;
