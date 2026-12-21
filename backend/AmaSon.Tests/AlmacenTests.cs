using System.Net;
using System.Net.Sockets;
using System.Text;
using AmaSon.Infraestructura.Correo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace AmaSon.Tests;

/// <summary>Un servidor FTP lleno: contesta 421 a todos, como el de verdad cuando llega a su máximo de conexiones.</summary>
public class AlmacenTests : IDisposable
{
    private readonly TcpListener servidor = new(IPAddress.Loopback, 0);
    private int abiertas, maximo, total;

    public AlmacenTests()
    {
        servidor.Start();
        _ = AtenderAsync();
    }

    private async Task AtenderAsync()
    {
        while (true)
        {
            TcpClient cliente;
            try { cliente = await servidor.AcceptTcpClientAsync(); }
            catch (Exception ex) when (ex is SocketException or ObjectDisposedException) { return; }
            _ = Task.Run(async () =>
            {
                using var _ = cliente;
                Interlocked.Increment(ref total);
                var ahora = Interlocked.Increment(ref abiertas);
                lock (servidor) maximo = Math.Max(maximo, ahora);
                await Task.Delay(50);
                Interlocked.Decrement(ref abiertas);
                await cliente.GetStream().WriteAsync(Encoding.ASCII.GetBytes("421 5 users (the maximum) are already logged in, sorry\r\n"));
            });
        }
    }

    private Dictionary<string, string?> Config => new()
    {
        ["Ftp:Servidor"] = "127.0.0.1", ["Ftp:Puerto"] = ((IPEndPoint)servidor.LocalEndpoint).Port.ToString(),
        ["Ftp:Usuario"] = "x", ["Ftp:Password"] = "x", ["Ftp:MaximoConexiones"] = "2"
    };

    [Fact]
    public async Task Con_el_ftp_lleno_se_reintenta_sin_pasar_del_limite_y_al_final_se_explica()
    {
        await using var almacen = new AlmacenAdjuntos(new ConfigurationBuilder().AddInMemoryCollection(Config).Build());
        var errores = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ =>
            Assert.ThrowsAsync<AlmacenNoDisponibleException>(() => almacen.LeerAsync("documentos/d1/a.txt"))));

        Assert.All(errores, e => Assert.DoesNotContain("421", e.Message));
        Assert.Equal(16, total);   // 4 personas, 4 intentos cada una
        Assert.InRange(maximo, 1, 2);
    }

    [Fact]
    public async Task Salud_dice_si_responden_la_base_de_datos_y_los_archivos()
    {
        using var api = new ApiEnMemoria();
        var bien = await api.CreateClient().GetAsync("/salud");
        Assert.Equal(HttpStatusCode.OK, bien.StatusCode);

        using var sinFtp = api.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(Config)));
        var mal = await sinFtp.CreateClient().GetAsync("/salud");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, mal.StatusCode);
        Assert.Contains("\"archivos\":false", await mal.Content.ReadAsStringAsync());
        Assert.Contains("\"baseDatos\":true", await mal.Content.ReadAsStringAsync());
    }

    public void Dispose()
    {
        servidor.Stop();
        GC.SuppressFinalize(this);
    }
}
