using System.Net.Http.Json;
using System.Text.Json;
using Amason.Api.Data;

namespace Amason.Api.Tests;

// El aviso de destinatario depende de QUIÉN está escribiendo (el usuario autenticado).
public class WebmailTests(FabricaApi fabrica) : IClassFixture<FabricaApi>
{
    private async Task<HttpClient> ClienteDe(string email)
    {
        var cliente = fabrica.CrearCliente();
        var login = await cliente.PostAsJsonAsync("/api/auth/login",
            new { email, password = DatosPrueba.PasswordPruebas });
        login.EnsureSuccessStatusCode();
        return cliente;
    }

    [Theory]
    [InlineData("juan@amason.com", "cliente.aprobado@example.com", "ExternoAprobado", true)]
    [InlineData("ana@amason.com", "cliente.aprobado@example.com", "ExternoAprobado", false)] // sin permiso externo
    [InlineData("ana@amason.com", "juan@amason.com", "Interno", true)]
    [InlineData("pedro@amason.com", "laura@amason.com", "Interno", true)]                  // repartidor en el chat
    [InlineData("punto.norte@example.com", "juan@amason.com", "Interno", false)]           // los puntos no usan el chat
    [InlineData("juan@amason.com", "desconocido@example.com", "NoAutorizado", false)]
    public async Task Comprueba_destinatario_segun_quien_escribe(
        string remitente, string destinatario, string tipo, bool permitido)
    {
        var cliente = await ClienteDe(remitente);

        var r = await cliente.GetFromJsonAsync<JsonElement>($"/api/webmail/destinatario?email={destinatario}");
        Assert.Equal(tipo, r.GetProperty("tipo").GetString());
        Assert.Equal(permitido, r.GetProperty("permitido").GetBoolean());
    }
}
