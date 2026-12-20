using System.Runtime.CompilerServices;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Historicos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace AmaSon.Tests;

/// <summary>Necesita los servidores de docker compose --profile historicos (ver README).</summary>
public sealed class FactHistoricosAttribute : FactAttribute
{
    public static string? Postgres => Environment.GetEnvironmentVariable("AMASON_TEST_PG");
    public static string? BaseX => Environment.GetEnvironmentVariable("AMASON_TEST_BASEX");

    public FactHistoricosAttribute()
    {
        if (string.IsNullOrEmpty(Postgres) || string.IsNullOrEmpty(BaseX) || string.IsNullOrEmpty(ApiAmason.Conexion))
            Skip = "Define AMASON_TEST_BD, AMASON_TEST_PG y AMASON_TEST_BASEX (ver README).";
    }
}

/// <summary>Cada prueba usa una base de datos y una colección propias, que borra al acabar.</summary>
public class HistoricosTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    private readonly string nombre = "pruebas_" + Guid.NewGuid().ToString("N")[..8];

    private static IConfiguration Config(params (string Clave, string? Valor)[] datos) =>
        new ConfigurationBuilder().AddInMemoryCollection(datos.ToDictionary(d => d.Clave, d => d.Valor)).Build();

    private static async Task SqlAsync(string sql, string baseDatos)
    {
        await using var c = new NpgsqlConnection($"Host=localhost;Port=5433;Username=amason;Password={FactHistoricosAttribute.Postgres};Database={baseDatos};Pooling=false");
        await c.OpenAsync();
        await new NpgsqlCommand(sql, c).ExecuteNonQueryAsync();
    }

    private static string Esquema([CallerFilePath] string yo = "") =>
        File.ReadAllText(Path.Combine(Path.GetDirectoryName(yo)!, "..", "..", "database", "rutas_postgres.sql"));

    [FactHistoricos]
    public async Task Al_terminar_una_ruta_se_guarda_entera_con_lo_que_quedo_sin_entregar()
    {
        await SqlAsync($"CREATE DATABASE {nombre}", "amason");
        try
        {
            await SqlAsync(Esquema(), nombre);
            using var con = api.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Postgres:Servidor"] = "localhost", ["Postgres:Puerto"] = "5433", ["Postgres:BaseDatos"] = nombre, ["Postgres:Password"] = FactHistoricosAttribute.Postgres
            })));
            using var ambito = con.Services.CreateScope();
            var s = ambito.ServiceProvider;
            var bd = s.GetRequiredService<AmasonContext>();
            await using var transaccion = await bd.Database.BeginTransactionAsync();
            // Ruta 2 de Luis, con el paquete 4: sale, pero no lo entrega
            await bd.Ruta.Where(r => r.IdRuta == 2).ExecuteUpdateAsync(r => r.SetProperty(x => x.Fecha, DateOnly.FromDateTime(DateTime.Now)).SetProperty(x => x.RevisadaPor, 6));
            var reparto = s.GetRequiredService<ServicioReparto>();
            await reparto.EmpezarAsync(2, 8);
            await reparto.TerminarAsync(2, 8);

            var historico = s.GetRequiredService<HistoricoRutas>();
            var numero = await bd.Paquete.Where(p => p.IdPaquete == 4).Select(p => p.NumeroSeguimiento).SingleAsync();
            var ruta = Assert.Single(await historico.BuscarAsync(numero));
            Assert.Equal(2, ruta.Id);
            Assert.NotNull(ruta.HoraFin);
            Assert.Equal("en_reparto", ruta.Paradas.Single(p => p.Numero == numero).Estado);
            Assert.Equal(ruta.Paradas.Count(p => p.Estado is not ("entregado" or "en_punto_recogida" or "recogida")), ruta.SinHacer);
            Assert.Empty(await historico.BuscarAsync("AMS999999999"));

            // Guardarla otra vez no la repite, y los objetos de dentro vuelven igual
            PuntoRuta sitio = new(36.72, -4.42);
            Assert.True(await historico.GuardarAsync(ruta with { Paradas = [new(1, "paquete", numero, "entregado", "29001", sitio), new(2, "recogida", "X", "pendiente", null, null)], Recorrido = [sitio] }));
            var otra = Assert.Single(await historico.BuscarAsync(""));
            Assert.Equal(sitio, otra.Paradas[0].Sitio);
            Assert.Null(otra.Paradas[1].Sitio);
            Assert.Equal([sitio], otra.Recorrido);
            Assert.Equal(1, otra.SinHacer);
        }
        finally
        {
            await SqlAsync($"DROP DATABASE IF EXISTS {nombre} WITH (FORCE)", "amason");
        }
    }

    [FactHistoricos]
    public async Task Los_recibos_se_guardan_como_xml_y_se_busca_dentro()
    {
        var historico = new HistoricoRemesas(new HttpClient(), Config(("BaseX:Url", "http://localhost:8984"), ("BaseX:Password", FactHistoricosAttribute.BaseX), ("BaseX:Coleccion", nombre)),
            NullLogger<HistoricoRemesas>.Instance);
        try
        {
            Assert.Empty(await historico.BuscarAsync(""));   // todavía no existe la colección
            var primera = Fichero("AMASON-20261220100000", new Recibo(1, "Moda Íñigo", "ES9121000418450200051332", new(2026, 1, 5), 12.5m, "pedidos 1 2"),
                new Recibo(2, "Café & Té", "ES7921000813610123456789", new(2026, 1, 5), 7.25m, "pedidos 3"));
            Assert.True(await historico.GuardarAsync(primera));
            Assert.True(await historico.GuardarAsync(Fichero("AMASON-20261221100000", new Recibo(1, "Moda Íñigo", "ES9121000418450200051332", new(2026, 1, 5), 30m, "pedidos 9"))));

            var todas = await historico.BuscarAsync(null);
            Assert.Equal(["AMASON-20261221100000", "AMASON-20261220100000"], todas.Select(r => r.Id));
            Assert.Equal(19.75m, todas[1].Total);
            var iñigo = await historico.BuscarAsync("íñigo");
            Assert.Equal([1, 1], iñigo.Select(r => r.Recibos.Count));
            Assert.Equal(12.5m, iñigo[1].Recibos[0].Importe);
            Assert.Single(await historico.BuscarAsync("0813610123"));   // por la cuenta
            Assert.Empty(await historico.BuscarAsync("') or true() or contains('"));   // no se cuela en la consulta

            Assert.Equal(primera.ReplaceLineEndings(), (await historico.LeerAsync("AMASON-20261220100000"))!.ReplaceLineEndings());
            Assert.Null(await historico.LeerAsync("AMASON-20200101000000"));
            Assert.Null(await historico.LeerAsync("../otra"));
        }
        finally
        {
            using var http = new HttpClient();
            http.DefaultRequestHeaders.Authorization = new("Basic", Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("admin:" + FactHistoricosAttribute.BaseX)));
            await http.DeleteAsync($"http://localhost:8984/rest/{nombre}");
        }
    }

    [Fact]
    public async Task Sin_configurar_no_hacen_nada_y_si_no_responden_lo_dicen()
    {
        await using var sinRutas = new HistoricoRutas(Config(), NullLogger<HistoricoRutas>.Instance);
        Assert.False(sinRutas.Configurado);
        Assert.Empty(await sinRutas.BuscarAsync(null));
        Assert.Empty(await new HistoricoRemesas(new HttpClient(), Config(), NullLogger<HistoricoRemesas>.Instance).BuscarAsync(null));

        // En el puerto 1 no escucha nadie
        await using var rutas = new HistoricoRutas(Config(("Postgres:Servidor", "127.0.0.1"), ("Postgres:Puerto", "1")), NullLogger<HistoricoRutas>.Instance);
        await Assert.ThrowsAsync<HistoricoNoDisponibleException>(() => rutas.BuscarAsync(null));
        Assert.False(await rutas.GuardarAsync(new RutaTerminada(1, new(2026, 1, 1), "x", "x", null, null, null, [], [])));
        var remesas = new HistoricoRemesas(new HttpClient(), Config(("BaseX:Url", "http://127.0.0.1:1")), NullLogger<HistoricoRemesas>.Instance);
        await Assert.ThrowsAsync<HistoricoNoDisponibleException>(() => remesas.BuscarAsync(null));
        Assert.False(await remesas.GuardarAsync(Fichero("AMASON-20261220100000")));
    }

    private static string Fichero(string id, params Recibo[] recibos) =>
        ServicioRecibos.Xml(id, DateTime.ParseExact(id[7..], "yyyyMMddHHmmss", null), new(2026, 12, 30), "amaSón", "ES9121000418450200051332", "ES00000B12345678", recibos);
}
