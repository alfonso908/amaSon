using System.Net.Http.Json;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Dominio.Entidades;

namespace AmaSon.Tests;

/// <summary>Lo que el escaparate añade al catálogo, con la base de datos en memoria.</summary>
public sealed class EscaparateTests : IDisposable
{
    private readonly ApiEnMemoria api = new ApiEnMemoria().Sembrar();

    public EscaparateTests()
    {
        using var bd = api.Bd();
        bd.Resena.AddRange(
            new Resena { IdCliente = 1, IdProducto = 1, Puntuacion = 5, Fecha = DateTime.Now },
            new Resena { IdCliente = 1, IdProducto = 5, Puntuacion = 3, Fecha = DateTime.Now });
        bd.SaveChanges();
    }

    public void Dispose() => api.Dispose();

    [Theory]
    [InlineData("", new[] { 1, 5, 6 })]
    [InlineData("?valoracionMin=3", new[] { 1, 5 })]
    [InlineData("?valoracionMin=4", new[] { 1 })]   // sin reseñas no cuenta como valorado
    public async Task Se_filtra_por_valoracion_minima(string filtro, int[] esperados)
    {
        var pagina = await api.CreateClient().GetFromJsonAsync<PaginaProductos>("/api/tienda/productos" + filtro);

        Assert.Equal(esperados, pagina!.Productos.Select(p => p.Id).Order());
        Assert.Equal(esperados.Length, pagina.Total);
    }

    [Fact]
    public async Task La_ficha_dice_lo_que_cuesta_el_envio_con_iva()
    {
        var ficha = await api.CreateClient().GetFromJsonAsync<FichaProducto>("/api/tienda/productos/1");

        Assert.Equal(new EnvioVista(5.99m, 3.57m, 3), ficha!.Envio);
    }
}
