using AmaSon.Aplicacion.Tienda;
using SkiaSharp;
using Xunit;

namespace AmaSon.Tests;

public class FotosProductoTests
{
    /// <summary>Foto de prueba: fondo blanco y el producto en gris oscuro donde diga «dentro» (x, y de 0 a 1).</summary>
    public static byte[] Foto(Func<double, double, bool> dentro)
    {
        using var img = new SKBitmap(200, 200);
        for (var y = 0; y < 200; y++)
        for (var x = 0; x < 200; x++)
            img.SetPixel(x, y, dentro(x / 199.0, y / 199.0) ? new SKColor(40, 45, 50) : new SKColor(250, 250, 250));
        using var png = SKImage.FromBitmap(img).Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    [Fact]
    public void Al_quitar_el_fondo_liso_queda_un_png_transparente_alrededor_del_producto()
    {
        var foto = Foto((x, y) => Math.Pow(x - 0.5, 2) + Math.Pow(y - 0.5, 2) < 0.09);
        using var png = SKBitmap.Decode(FotosProducto.SinFondo(foto));
        Assert.Equal((0, 0, 255), (png.GetPixel(0, 0).Alpha, png.GetPixel(199, 199).Alpha, png.GetPixel(100, 100).Alpha));
        Assert.Equal(new SKColor(40, 45, 50), png.GetPixel(100, 100));
        Assert.Throws<ArgumentException>(() => FotosProducto.SinFondo(Foto((x, y) => (int)(x * 20 + y * 7) % 3 == 0)));
    }

    [Fact]
    public void Un_fondo_en_degradado_que_oscurece_hacia_el_producto_tambien_se_quita()
    {
        // Como las fotos de estudio con viñeta: blanco en las esquinas y gris alrededor del producto
        using var img = new SKBitmap(200, 200);
        for (var y = 0; y < 200; y++)
        for (var x = 0; x < 200; x++)
        {
            var r = Math.Sqrt(Math.Pow(x / 199.0 - 0.5, 2) + Math.Pow(y / 199.0 - 0.5, 2));
            var gris = (byte)(245 - 70 * Math.Max(0, 1 - r / 0.7));
            img.SetPixel(x, y, r < 0.2 ? new SKColor(40, 45, 50) : new SKColor(gris, gris, gris));
        }
        using var foto = SKImage.FromBitmap(img).Encode(SKEncodedImageFormat.Png, 100);
        using var png = SKBitmap.Decode(FotosProducto.SinFondo(foto.ToArray()));
        Assert.Equal((0, 0, 255), (png.GetPixel(0, 0).Alpha, png.GetPixel(100, 150).Alpha, png.GetPixel(100, 100).Alpha));
    }

    [Fact]
    public void El_hueco_grande_de_un_asa_se_quita_y_un_brillo_pequeno_se_queda()
    {
        static double R(double x, double y) => Math.Sqrt(Math.Pow(x - 0.5, 2) + Math.Pow(y - 0.5, 2));
        using var aro = SKBitmap.Decode(FotosProducto.SinFondo(Foto((x, y) => R(x, y) is > 0.15 and < 0.3)));
        using var brillo = SKBitmap.Decode(FotosProducto.SinFondo(Foto((x, y) => R(x, y) is > 0.02 and < 0.3)));
        Assert.Equal((0, 255), (aro.GetPixel(100, 100).Alpha, brillo.GetPixel(100, 100).Alpha));
    }
}
