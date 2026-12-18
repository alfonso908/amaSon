using SkiaSharp;

namespace AmaSon.Aplicacion.Tienda;

/// <summary>Fotos de producto: abrirlas con un tamaño máximo y separar el producto del fondo liso.</summary>
public static class FotosProducto
{
    /// <summary>Los lados del producto, en el orden en que van sus fotos (1 a 4).</summary>
    public static readonly string[] Vistas = ["delante", "detras", "arriba", "abajo"];

    /// <summary>Lado máximo de las fotos ya recortadas: de sobra para la ficha.</summary>
    public const int LadoMaximo = 1600;
    private const long PixelesMaximos = 50_000_000;   // una foto de 5 MB no tiene más; evita que un PNG enorme llene la memoria

    /// <summary>La foto en RGBA, reducida si pasa de <paramref name="lado"/> píxeles por lado.</summary>
    public static SKBitmap Abrir(byte[] bytes, int lado)
    {
        using var codec = SKCodec.Create(new MemoryStream(bytes)) ?? throw new ArgumentException("Una de las fotos no es una imagen.");
        if ((long)codec.Info.Width * codec.Info.Height > PixelesMaximos) throw new ArgumentException("La foto es demasiado grande.");
        using var original = SKBitmap.Decode(codec) ?? throw new ArgumentException("Una de las fotos no es una imagen.");
        var escala = Math.Min(1.0, (double)lado / Math.Max(original.Width, original.Height));
        int w = Math.Max(1, (int)Math.Round(original.Width * escala)), h = Math.Max(1, (int)Math.Round(original.Height * escala));
        var img = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        if (!original.ScalePixels(img, new SKSamplingOptions(SKFilterMode.Linear)))
        {
            img.Dispose();
            throw new ArgumentException("Una de las fotos no es una imagen.");
        }
        return img;
    }

    /// <summary>
    /// Qué píxeles son del producto: todo lo que no es el fondo, que se sigue desde el borde aunque vaya en degradado (los huecos
    /// grandes del color del fondo también son fondo). Null si el fondo no es liso (menos del 80 % del borde es de un color) o si casi no queda producto.
    /// </summary>
    public static bool[,]? Producto(SKBitmap img)
    {
        int w = img.Width, h = img.Height;
        var px = img.Pixels;

        // El fondo: el color más repetido del borde (mediana por canal); lo transparente también es fondo
        var borde = new List<SKColor>();
        for (var x = 0; x < w; x++) { borde.Add(px[x]); borde.Add(px[(h - 1) * w + x]); }
        for (var y = 0; y < h; y++) { borde.Add(px[y * w]); borde.Add(px[y * w + w - 1]); }
        byte Mediana(Func<SKColor, byte> canal) => borde.Select(canal).Order().ElementAt(borde.Count / 2);
        int fr = Mediana(p => p.Red), fg = Mediana(p => p.Green), fb = Mediana(p => p.Blue);
        bool EsFondo(SKColor p)
        {
            if (p.Alpha < 128) return true;
            int dr = p.Red - fr, dg = p.Green - fg, db = p.Blue - fb;
            return dr * dr + dg * dg + db * db < 40 * 40;
        }
        if (borde.Count(EsFondo) < borde.Count * 0.8) return null;

        // Se avanza de vecino en vecino mientras el color cambie poco: así un fondo en degradado o una sombra suave
        // también son fondo, sin alejarse demasiado del color del borde
        bool Sigue(SKColor p, SKColor antes)
        {
            if (EsFondo(p)) return true;
            int dr = p.Red - antes.Red, dg = p.Green - antes.Green, db = p.Blue - antes.Blue;
            int lr = p.Red - fr, lg = p.Green - fg, lb = p.Blue - fb;
            return dr * dr + dg * dg + db * db < 5 * 5 && lr * lr + lg * lg + lb * lb < 100 * 100;
        }
        var fondo = new SKColor((byte)fr, (byte)fg, (byte)fb); // se entra solo por lo que ya es fondo
        List<int> Rellenar(IEnumerable<(int X, int Y)> semillas, bool[,] visto)
        {
            var hecho = new List<int>();
            var pila = new Stack<(int X, int Y, SKColor Antes)>(semillas.Select(s => (s.X, s.Y, fondo)));
            while (pila.Count > 0)
            {
                var (x, y, antes) = pila.Pop();
                if (x < 0 || y < 0 || x >= w || y >= h || visto[x, y]) continue;
                var p = px[y * w + x];
                if (!Sigue(p, antes)) continue;
                visto[x, y] = true;
                hecho.Add(y * w + x);
                pila.Push((x + 1, y, p)); pila.Push((x - 1, y, p)); pila.Push((x, y + 1, p)); pila.Push((x, y - 1, p));
            }
            return hecho;
        }
        var fuera = new bool[w, h];
        Rellenar(Enumerable.Range(0, w).SelectMany(x => new[] { (x, 0), (x, h - 1) })
            .Concat(Enumerable.Range(0, h).SelectMany(y => new[] { (0, y), (w - 1, y) })), fuera);

        // Un hueco del color del fondo (dentro de un asa o una diadema) también es fondo si es grande; los brillos y
        // las letras claras, que son pequeños, siguen siendo producto
        var visto = (bool[,])fuera.Clone();
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
            if (!visto[x, y] && EsFondo(px[y * w + x]) && Rellenar([(x, y)], visto) is { } hueco && hueco.Count >= w * h / 200)
                foreach (var i in hueco) fuera[i % w, i / w] = true;

        var producto = new bool[w, h];
        var total = 0;
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
            if (!fuera[x, y]) { producto[x, y] = true; total++; }
        return total < w * h / 100 ? null : producto;
    }

    /// <summary>La foto en PNG con el fondo transparente, para que el producto se vea igual sobre cualquier color.</summary>
    /// <exception cref="ArgumentException">Si no es una imagen o no tiene un fondo liso que quitar.</exception>
    public static byte[] SinFondo(byte[] bytes)
    {
        using var img = Abrir(bytes, LadoMaximo);
        var producto = Producto(img) ?? throw new ArgumentException("No se distingue el producto del fondo. Haz la foto sobre un fondo liso (blanco o de un solo color).");
        var px = img.Pixels;
        for (var y = 0; y < img.Height; y++)
        for (var x = 0; x < img.Width; x++)
            if (!producto[x, y]) px[y * img.Width + x] = SKColors.Transparent;
        img.Pixels = px;
        using var datos = img.Encode(SKEncodedImageFormat.Png, 100);
        return datos.ToArray();
    }
}
