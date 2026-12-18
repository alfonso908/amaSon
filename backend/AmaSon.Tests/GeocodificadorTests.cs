using AmaSon.Infraestructura.Geo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace AmaSon.Tests;

public class GeocodificadorTests
{
    private const string EnNominatim = """[{ "lat": "40.5", "lon": "-3.5" }]""";

    private static string Lugar(string? cp, string capa = "address", string coincide = "exact") => $$"""
        { "features": [{ "geometry": { "coordinates": [-3.695078, 40.415687] },
          "properties": { "postalcode": "{{cp}}", "confidence": 1, "layer": "{{capa}}", "match_type": "{{coincide}}" } }] }
        """;

    private static async Task<Coordenadas?> BuscarAsync(string? clave, string? ors) =>
        await new GeocodificadorNominatim(new HttpClient(new Servidores(ors)) { BaseAddress = new Uri("https://nominatim.prueba/") },
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["OpenRouteService:ApiKey"] = clave }).Build(),
            NullLogger<GeocodificadorNominatim>.Instance).BuscarAsync("Paseo del Prado, 8, 3º A", "28014", "");

    [Fact]
    public async Task Busca_en_OpenRouteService_y_si_no_la_encuentra_en_Nominatim()
    {
        Assert.Equal(new(40.415687m, -3.695078m), await BuscarAsync("clave", Lugar("28014")));
        var reserva = new Coordenadas(40.5m, -3.5m);
        Assert.Equal(reserva, await BuscarAsync(null, Lugar("28014")));
        Assert.Equal(reserva, await BuscarAsync("clave", null));                                   // sin cupo
        Assert.Equal(reserva, await BuscarAsync("clave", Lugar("06008")));                         // la misma calle en otra ciudad
        Assert.Equal(reserva, await BuscarAsync("clave", Lugar("28014", coincide: "fallback")));   // otro portal u otra calle
    }

    [Theory]
    [InlineData("Prado, 12, 3º A", "Prado 12")]
    [InlineData("Prado 12, Madrid", "Prado 12")]
    [InlineData("Prado, Madrid", "Prado")]
    public void Solo_se_envian_la_calle_y_el_portal(string direccion, string esperado) =>
        Assert.Equal(esperado, GeocodificadorNominatim.CalleYPortal(direccion));

    private sealed class Servidores(string? ors) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage peticion, CancellationToken ct)
        {
            var esOrs = peticion.RequestUri!.AbsolutePath == "/pelias/v1/search";
            if (esOrs) Assert.Contains("text=Paseo%20del%20Prado%208%2C%2028014&", peticion.RequestUri.AbsoluteUri);
            return Task.FromResult(esOrs && ors is null ? new HttpResponseMessage(System.Net.HttpStatusCode.TooManyRequests)
                : new HttpResponseMessage { Content = new StringContent(esOrs ? ors! : EnNominatim, System.Text.Encoding.UTF8, "application/json") });
        }
    }
}
