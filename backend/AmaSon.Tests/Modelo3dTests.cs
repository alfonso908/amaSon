using AmaSon.Aplicacion.Tienda;
using SkiaSharp;
using Xunit;

namespace AmaSon.Tests;

public class Modelo3dTests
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

    private static (float[] Pos, uint[] Caras) Malla(Modelo3d m) =>
        (System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(Convert.FromBase64String(m.Posiciones)).ToArray(),
         System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(Convert.FromBase64String(m.Caras)).ToArray());

    private static double Volumen(float[] p, uint[] c)
    {
        double v = 0;
        for (var t = 0; t < c.Length; t += 3)
        {
            int a = (int)c[t] * 3, b = (int)c[t + 1] * 3, d = (int)c[t + 2] * 3;
            v += (p[a] * (p[b + 1] * p[d + 2] - p[b + 2] * p[d + 1]) - p[a + 1] * (p[b] * p[d + 2] - p[b + 2] * p[d])
                  + p[a + 2] * (p[b] * p[d + 1] - p[b + 1] * p[d])) / 6;
        }
        return v;
    }

    [Fact]
    public void Con_solo_la_foto_de_delante_y_con_escena_sale_una_caja_de_sus_medidas()
    {
        var escena = Foto((x, y) => (int)(x * 20 + y * 7) % 3 == 0);
        var (pos, caras) = Malla(GeneradorModelo3d.Generar(10, 20, 4, new Dictionary<string, byte[]> { [GeneradorModelo3d.Delante] = escena }));
        Assert.InRange(Volumen(pos, caras), 800 * 0.85, 800 * 1.05);
    }

    [Fact]
    public void Con_solo_la_foto_de_delante_lo_redondo_se_gira_y_lo_demas_se_infla()
    {
        // Un círculo de frente: si es tan ancho como hondo, una esfera (4/3·π·5³ ≈ 524); si es plano, un elipsoide (4/3·π·5·5·2 ≈ 209)
        var circulo = new Dictionary<string, byte[]> { [GeneradorModelo3d.Delante] = Foto((x, y) => Math.Pow(x - 0.5, 2) + Math.Pow(y - 0.5, 2) < 0.16) };
        var (pos, caras) = Malla(GeneradorModelo3d.Generar(10, 10, 10, circulo));
        Assert.InRange(Volumen(pos, caras), 524 * 0.85, 524 * 1.1);
        (pos, caras) = Malla(GeneradorModelo3d.Generar(10, 10, 4, circulo));
        Assert.InRange(Volumen(pos, caras), 209 * 0.8, 209 * 1.15);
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

    [Fact]
    public void Un_altavoz_redondo_visto_de_frente_y_desde_arriba_sale_como_un_cilindro_cerrado_y_de_su_tamano()
    {
        // 10 cm de ancho y de fondo, 20 de alto: de frente es un rectángulo y desde arriba un círculo
        var frente = Foto((x, y) => x is > 0.25 and < 0.75 && y is > 0.1 and < 0.9);
        var circulo = Foto((x, y) => Math.Pow(x - 0.5, 2) + Math.Pow(y - 0.5, 2) < 0.16);
        var m = GeneradorModelo3d.Generar(10, 20, 10, new Dictionary<string, byte[]>
        {
            [GeneradorModelo3d.Delante] = frente, [GeneradorModelo3d.Detras] = frente,
            [GeneradorModelo3d.Arriba] = circulo, [GeneradorModelo3d.Abajo] = circulo,
        });
        var (pos, caras) = Malla(m);

        // Hacia fuera (volumen positivo) y parecido al de un cilindro (π·5²·20 ≈ 1571), no al de la caja (2000)
        var volumen = Volumen(pos, caras);
        Assert.InRange(volumen, 1571 * 0.85, 1571 * 1.1);

        // Cerrado: cada arista la comparten exactamente dos triángulos
        var aristas = new Dictionary<(uint, uint), int>();
        for (var t = 0; t < caras.Length; t += 3)
        for (var e = 0; e < 3; e++)
        {
            uint a = caras[t + e], b = caras[t + (e + 1) % 3];
            var clave = a < b ? (a, b) : (b, a);
            aristas[clave] = aristas.GetValueOrDefault(clave) + 1;
        }
        Assert.All(aristas.Values, n => Assert.Equal(2, n));

        // Dentro de sus medidas, y el producto ocupa la mitad central de la foto de delante
        Assert.All(Enumerable.Range(0, pos.Length / 3), v => Assert.InRange(Math.Abs(pos[v * 3 + 1]), 0, 10.01));
        var r = m.Vistas[GeneradorModelo3d.Delante];
        Assert.InRange(r.X0, 0.23, 0.27);
        Assert.InRange(r.X1, 0.73, 0.77);
    }

    [Fact]
    public void Sin_fondo_que_quitar_la_foto_entera_es_el_producto_y_sin_foto_de_delante_no_hay_modelo()
    {
        var lleno = Foto((_, _) => true);
        var m = GeneradorModelo3d.Generar(10, 10, 10, new Dictionary<string, byte[]> { [GeneradorModelo3d.Delante] = lleno });
        Assert.Equal(new Recorte(0, 0, 1, 1), m.Vistas[GeneradorModelo3d.Delante]);
        Assert.InRange(Volumen(Malla(m).Pos, Malla(m).Caras), 800, 1050);   // una caja de 10 cm, algo redondeada

        Assert.Throws<ArgumentException>(() => GeneradorModelo3d.Generar(10, 10, 10, new Dictionary<string, byte[]>()));
        Assert.Throws<ArgumentException>(() => GeneradorModelo3d.Generar(0, 10, 10, new Dictionary<string, byte[]> { [GeneradorModelo3d.Delante] = lleno }));
    }
}
