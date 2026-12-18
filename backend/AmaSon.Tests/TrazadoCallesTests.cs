using System.Text.Json.Nodes;
using AmaSon.Infraestructura.Geo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace AmaSon.Tests;

public class TrazadoCallesTests
{
    private static double[][] Paradas(int n, double lat) => [.. Enumerable.Range(0, n).Select(i => new[] { Math.Round(lat + i / 1000.0, 6), -3.7 })];

    private static TrazadoCalles Trazado(string? clave, HttpMessageHandler manejador) => new(
        new HttpClient(manejador) { BaseAddress = new Uri("https://ors.prueba/") },
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["OpenRouteService:ApiKey"] = clave }).Build(),
        NullLogger<TrazadoCalles>.Instance);

    [Fact]
    public async Task Sin_clave_o_si_falla_quedan_las_lineas_rectas()
    {
        var paradas = Paradas(3, 40.1);
        Assert.Same(paradas, await Trazado(null, new Eco()).PorCallesAsync(paradas));
        Assert.Same(paradas, await Trazado("clave", new Eco(fallar: true)).PorCallesAsync(paradas));
    }

    [Fact]
    public async Task Las_rutas_largas_van_por_tramos_y_se_unen_sin_repetir_puntos()
    {
        var eco = new Eco();
        var paradas = Paradas(TrazadoCalles.MaximoPuntos + 10, 40.2);
        var calles = await Trazado("clave", eco).PorCallesAsync(paradas);

        Assert.Equal(2, eco.Peticiones);
        Assert.Equal(paradas.Select(p => (p[0], p[1])), calles.Select(p => (p[0], p[1])));
        Assert.Same(calles, await Trazado("clave", eco).PorCallesAsync(paradas));   // la segunda vez, de memoria
        Assert.Equal(2, eco.Peticiones);
    }

    /// <summary>Devuelve como recorrido los mismos puntos que recibe ([lng, lat]).</summary>
    private sealed class Eco(bool fallar = false) : HttpMessageHandler
    {
        public int Peticiones;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage peticion, CancellationToken ct)
        {
            Peticiones++;
            if (fallar) return new HttpResponseMessage(System.Net.HttpStatusCode.TooManyRequests);
            Assert.Equal("clave", peticion.Headers.Authorization?.ToString() ?? string.Join("", peticion.Headers.GetValues("Authorization")));
            var cuerpo = JsonNode.Parse(await peticion.Content!.ReadAsStringAsync(ct))!;
            var geo = new JsonObject { ["features"] = new JsonArray(new JsonObject { ["geometry"] = new JsonObject { ["coordinates"] = cuerpo["coordinates"]!.DeepClone() } }) };
            return new HttpResponseMessage { Content = new StringContent(geo.ToJsonString(), System.Text.Encoding.UTF8, "application/json") };
        }
    }
}
