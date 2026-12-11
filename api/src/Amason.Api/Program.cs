using System.Text.Json.Serialization;
using Amason.Api.Correo;
using Amason.Api.Data;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AmasonDbContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("Amason")));

builder.Services.AddScoped<PoliticaCorreo>();

builder.Services.AddDataProtection();
builder.Services.AddSingleton<ProtectorCredenciales>();
builder.Services.Configure<OpcionesSmtp>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddScoped<IEnvioCorreo, EnvioCorreoSmtp>();

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

var app = builder.Build();

// Solo para desarrollo: crea la BD SQLite y mete datos de prueba.
// Cuando el modelo esté estable, pasad a migraciones (dotnet ef migrations add Inicial).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AmasonDbContext>();
    db.Database.EnsureCreated();
    DatosPrueba.Sembrar(db);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // interfaz para probar la API en /scalar
}

app.UseHttpsRedirection();
app.MapControllers();
app.Run();

public partial class Program { }
