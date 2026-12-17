using SkiaSharp;

namespace AmaSon.Aplicacion.Tienda;

/// <summary>Dónde está el producto dentro de una foto, en fracciones de su ancho y alto (0 a 1).</summary>
public sealed record Recorte(double X0, double Y0, double X1, double Y1);

/// <summary>
/// El producto en 3D, en centímetros y centrado en el origen: x de izquierda a derecha (visto de frente), y hacia arriba
/// y z hacia delante. Posiciones (x, y, z por vértice, float32) y Caras (tres vértices por triángulo, uint32) van en
/// base64. Vistas dice dónde está el producto en cada foto, para pintarlas encima del volumen.
/// </summary>
public sealed record Modelo3d(double Ancho, double Alto, double Largo, string Posiciones, string Caras, Dictionary<string, Recorte> Vistas);

/// <summary>
/// Genera el volumen de un producto a partir de sus fotos y sus medidas (envolvente visual): de cada foto saca la silueta,
/// y un punto del espacio es del producto si cae dentro de la silueta en todas las vistas. Así un altavoz redondo sale
/// redondo porque desde arriba se ve redondo. Las fotos van con el producto sobre un fondo liso; la de arriba, con la parte
/// de delante hacia abajo de la foto, y la de abajo, con la parte de delante hacia arriba.
/// </summary>
public static class GeneradorModelo3d
{
    public const string Delante = "delante", Detras = "detras", Arriba = "arriba", Abajo = "abajo";

    /// <summary>Celdas en la medida más larga: más da más detalle, pero el modelo pesa más.</summary>
    private const int Resolucion = 48;
    private const int LadoAnalisis = 256;

    /// <param name="fotos">Los bytes de cada foto por vista. Delante es obligatoria; las demás afinan la forma.</param>
    public static Modelo3d Generar(double ancho, double alto, double largo, IReadOnlyDictionary<string, byte[]> fotos)
    {
        if (ancho <= 0 || alto <= 0 || largo <= 0) throw new ArgumentException("Faltan las medidas del producto.");
        if (!fotos.ContainsKey(Delante)) throw new ArgumentException("Falta la foto de delante.");
        var siluetas = fotos.ToDictionary(f => f.Key, f => Silueta.De(f.Value));

        // Sin foto de arriba ni de abajo no se sabe el fondo del producto: se simula con su silueta de frente
        var delante = siluetas[Delante];
        var forma = siluetas.ContainsKey(Arriba) || siluetas.ContainsKey(Abajo) || delante.Lleno > 0.9 ? Forma.Caja
            : Math.Abs(ancho - largo) <= 0.15 * Math.Max(ancho, largo) && delante.Simetria > 0.9 ? Forma.Torno
            : Forma.Inflado;

        var celda = Math.Max(ancho, Math.Max(alto, largo)) / Resolucion;
        int nx = Math.Max(2, (int)Math.Round(ancho / celda)), ny = Math.Max(2, (int)Math.Round(alto / celda)), nz = Math.Max(2, (int)Math.Round(largo / celda));

        // Campo con un borde vacío alrededor, para que la superficie se cierre
        var campo = new float[nx + 2, ny + 2, nz + 2];
        for (var i = 1; i <= nx; i++)
        for (var j = 1; j <= ny; j++)
        for (var k = 1; k <= nz; k++)
        {
            double ux = (i - 0.5) / nx, uy = (j - 0.5) / ny, uz = (k - 0.5) / nz;
            var dentro = Ve(siluetas, Delante, ux, 1 - uy) && Ve(siluetas, Detras, 1 - ux, 1 - uy)
                         && Ve(siluetas, Arriba, ux, uz) && Ve(siluetas, Abajo, ux, 1 - uz)
                         && forma switch
                         {
                             Forma.Torno => siluetas[Delante].Fila(1 - uy) is var (l, r) && Math.Pow(ux - (l + r) / 2, 2) + Math.Pow(uz - 0.5, 2) <= Math.Pow((r - l) / 2, 2),
                             Forma.Inflado => Math.Abs(uz - 0.5) * 2 <= siluetas[Delante].Grosor(ux, 1 - uy),
                             _ => true,
                         };
            campo[i, j, k] = dentro ? 1 : 0;
        }
        campo = Suavizar(campo);

        var (posiciones, caras) = SuperficieNets(campo, 0.5f);
        // De celdas a centímetros, centrado
        for (var v = 0; v < posiciones.Count; v += 3)
        {
            posiciones[v] = (float)((posiciones[v] - 0.5) / nx * ancho - ancho / 2);
            posiciones[v + 1] = (float)((posiciones[v + 1] - 0.5) / ny * alto - alto / 2);
            posiciones[v + 2] = (float)((posiciones[v + 2] - 0.5) / nz * largo - largo / 2);
        }
        return new Modelo3d(ancho, alto, largo, Base64(posiciones.ToArray()), Base64(caras.ToArray()),
            siluetas.ToDictionary(s => s.Key, s => s.Value.Recorte));
    }

    /// <summary>
    /// Cómo se da fondo a un producto del que solo se ve el frente. Caja: la silueta llena su rectángulo (cajas, sobres, libros)
    /// y se estira tal cual. Torno: es redondo (ancho y fondo parecidos y simétrico, como una lámpara o una botella) y cada fila de la
    /// silueta se gira sobre su centro. Inflado: lo demás; es más grueso en el centro de la silueta y se afina hacia el borde.
    /// </summary>
    private enum Forma { Caja, Torno, Inflado }

    /// <summary>Si en esa vista el punto (u, v) del recorte cae en el producto. Una vista que no está no quita nada.</summary>
    private static bool Ve(Dictionary<string, Silueta> siluetas, string vista, double u, double v) =>
        !siluetas.TryGetValue(vista, out var s) || s.Contiene(u, v);

    private static float[,,] Suavizar(float[,,] c)
    {
        int a = c.GetLength(0), b = c.GetLength(1), d = c.GetLength(2);
        var r = new float[a, b, d];
        for (var i = 1; i < a - 1; i++)
        for (var j = 1; j < b - 1; j++)
        for (var k = 1; k < d - 1; k++)
        {
            float s = 0;
            for (var di = -1; di <= 1; di++)
            for (var dj = -1; dj <= 1; dj++)
            for (var dk = -1; dk <= 1; dk++)
                s += c[i + di, j + dj, k + dk];
            // El centro pesa más, para no perder piezas finas
            r[i, j, k] = (s + 7 * c[i, j, k]) / 34f;
        }
        return r;
    }

    /// <summary>
    /// Superficie del campo en el nivel dado (surface nets): un vértice por celda que corta la superficie, en la media de
    /// los cortes de sus aristas, y un cuadrado (dos triángulos) por cada arista de la rejilla que la atraviesa.
    /// </summary>
    private static (List<float> Posiciones, List<uint> Caras) SuperficieNets(float[,,] f, float nivel)
    {
        int a = f.GetLength(0), b = f.GetLength(1), d = f.GetLength(2);
        var indice = new int[a, b, d];
        var pos = new List<float>();
        var caras = new List<uint>();
        int[][] esquinas = [[0, 0, 0], [1, 0, 0], [0, 1, 0], [1, 1, 0], [0, 0, 1], [1, 0, 1], [0, 1, 1], [1, 1, 1]];
        int[][] aristas = [[0, 1], [2, 3], [4, 5], [6, 7], [0, 2], [1, 3], [4, 6], [5, 7], [0, 4], [1, 5], [2, 6], [3, 7]];

        for (var i = 0; i < a - 1; i++)
        for (var j = 0; j < b - 1; j++)
        for (var k = 0; k < d - 1; k++)
        {
            indice[i, j, k] = -1;
            var valores = esquinas.Select(e => f[i + e[0], j + e[1], k + e[2]]).ToArray();
            if (valores.All(v => v > nivel) || valores.All(v => v <= nivel)) continue;
            double sx = 0, sy = 0, sz = 0;
            var n = 0;
            foreach (var ar in aristas)
            {
                float v0 = valores[ar[0]], v1 = valores[ar[1]];
                if (v0 > nivel == v1 > nivel) continue;
                var t = (nivel - v0) / (v1 - v0);
                int[] e0 = esquinas[ar[0]], e1 = esquinas[ar[1]];
                sx += e0[0] + t * (e1[0] - e0[0]);
                sy += e0[1] + t * (e1[1] - e0[1]);
                sz += e0[2] + t * (e1[2] - e0[2]);
                n++;
            }
            indice[i, j, k] = pos.Count / 3;
            pos.Add((float)(i + sx / n));
            pos.Add((float)(j + sy / n));
            pos.Add((float)(k + sz / n));
        }

        // Cada arista de la rejilla que cruza la superficie une las cuatro celdas que la rodean
        void Cuadrado(int c0, int c1, int c2, int c3, bool haciaFuera)
        {
            if (c0 < 0 || c1 < 0 || c2 < 0 || c3 < 0) return;
            uint p0 = (uint)c0, p1 = (uint)c1, p2 = (uint)c2, p3 = (uint)c3;
            if (haciaFuera) caras.AddRange([p0, p1, p2, p0, p2, p3]);
            else caras.AddRange([p0, p2, p1, p0, p3, p2]);
        }
        // La celda (i, j, k) si existe; las de fuera de la rejilla no tienen vértice
        int C(int i, int j, int k) => i < 0 || j < 0 || k < 0 || i >= a - 1 || j >= b - 1 || k >= d - 1 ? -1 : indice[i, j, k];
        for (var i = 0; i < a; i++)
        for (var j = 0; j < b; j++)
        for (var k = 0; k < d; k++)
        {
            var dentro = f[i, j, k] > nivel;
            if (i + 1 < a && dentro != f[i + 1, j, k] > nivel)
                Cuadrado(C(i, j - 1, k - 1), C(i, j, k - 1), C(i, j, k), C(i, j - 1, k), dentro);
            if (j + 1 < b && dentro != f[i, j + 1, k] > nivel)
                Cuadrado(C(i - 1, j, k - 1), C(i - 1, j, k), C(i, j, k), C(i, j, k - 1), dentro);
            if (k + 1 < d && dentro != f[i, j, k + 1] > nivel)
                Cuadrado(C(i - 1, j - 1, k), C(i, j - 1, k), C(i, j, k), C(i - 1, j, k), dentro);
        }
        return (pos, caras);
    }

    private static string Base64<T>(T[] datos) where T : unmanaged =>
        Convert.ToBase64String(System.Runtime.InteropServices.MemoryMarshal.AsBytes(datos.AsSpan()));

    /// <summary>La forma del producto en una foto: lo que no es fondo.</summary>
    private sealed class Silueta
    {
        private readonly bool[,] mascara;
        private readonly int x0, y0, x1, y1;
        private float[,]? distancias;
        private float distanciaMaxima;
        public Recorte Recorte { get; }

        /// <summary>Parte del recorte que ocupa el producto: cerca de 1 si es rectangular.</summary>
        public double Lleno { get; }

        private Silueta(bool[,] mascara, int x0, int y0, int x1, int y1, int ancho, int alto)
        {
            (this.mascara, this.x0, this.y0, this.x1, this.y1) = (mascara, x0, y0, x1, y1);
            Recorte = new Recorte((double)x0 / ancho, (double)y0 / alto, (double)(x1 + 1) / ancho, (double)(y1 + 1) / alto);
            var llenos = 0;
            for (var y = y0; y <= y1; y++) for (var x = x0; x <= x1; x++) if (mascara[x, y]) llenos++;
            Lleno = (double)llenos / ((x1 - x0 + 1) * (y1 - y0 + 1));
            var espejo = 0;
            for (var y = y0; y <= y1; y++) for (var x = x0; x <= x1; x++) if (mascara[x, y] && mascara[x0 + x1 - x, y]) espejo++;
            Simetria = llenos == 0 ? 0 : (double)espejo / llenos;
        }

        /// <summary>Parte del producto que coincide con su reflejo izquierda-derecha: cerca de 1 en una lámpara o una botella.</summary>
        public double Simetria { get; }

        /// <summary>Dónde empieza y acaba el producto en la fila v (en fracciones del recorte); null si en esa fila no hay.</summary>
        public (double L, double R)? Fila(double v)
        {
            var y = y0 + (int)Math.Clamp(Math.Floor(v * (y1 - y0 + 1)), 0, y1 - y0);
            int l = -1, r = -1;
            for (var x = x0; x <= x1; x++)
                if (mascara[x, y]) { if (l < 0) l = x; r = x; }
            return l < 0 ? null : ((double)(l - x0) / (x1 - x0 + 1), (double)(r - x0 + 1) / (x1 - x0 + 1));
        }

        /// <summary>
        /// Grosor del producto en (u, v), de 0 a 1 del fondo total: con perfil redondo según lo lejos que esté del borde de la
        /// silueta, 1 en el punto más alejado y 0 fuera.
        /// </summary>
        public double Grosor(double u, double v)
        {
            if (distancias is null) Distancias();
            var x = x0 + (int)Math.Clamp(Math.Floor(u * (x1 - x0 + 1)), 0, x1 - x0);
            var y = y0 + (int)Math.Clamp(Math.Floor(v * (y1 - y0 + 1)), 0, y1 - y0);
            var d = distancias![x, y] / distanciaMaxima;
            return d <= 0 ? 0 : Math.Sqrt(1 - (1 - d) * (1 - d));
        }

        /// <summary>Distancia de cada píxel del producto al fondo (chaflán 3-4, en dos pasadas).</summary>
        private void Distancias()
        {
            int w = mascara.GetLength(0), h = mascara.GetLength(1);
            var d = new float[w, h];
            float En(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? 0 : d[x, y];
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                d[x, y] = !mascara[x, y] ? 0 : Math.Min(Math.Min(En(x - 1, y) + 3, En(x, y - 1) + 3), Math.Min(En(x - 1, y - 1) + 4, En(x + 1, y - 1) + 4));
            for (var y = h - 1; y >= 0; y--)
            for (var x = w - 1; x >= 0; x--)
                if (mascara[x, y])
                    d[x, y] = Math.Min(d[x, y], Math.Min(Math.Min(En(x + 1, y) + 3, En(x, y + 1) + 3), Math.Min(En(x + 1, y + 1) + 4, En(x - 1, y + 1) + 4)));
            var maxima = 1f;
            foreach (var v in d) maxima = Math.Max(maxima, v);
            (distancias, distanciaMaxima) = (d, maxima);
        }

        /// <summary>(u, v) en fracciones del recorte, con v hacia abajo como en la foto.</summary>
        public bool Contiene(double u, double v)
        {
            var x = x0 + (int)Math.Clamp(Math.Floor(u * (x1 - x0 + 1)), 0, x1 - x0);
            var y = y0 + (int)Math.Clamp(Math.Floor(v * (y1 - y0 + 1)), 0, y1 - y0);
            return mascara[x, y];
        }

        public static Silueta De(byte[] bytes)
        {
            using var img = FotosProducto.Abrir(bytes, LadoAnalisis);
            int w = img.Width, h = img.Height;
            // Sin un fondo liso que quitar, la foto entera es el producto (así sale el 3D de una foto con escena)
            var mascara = FotosProducto.Producto(img) ?? Todo(w, h);
            int mx0 = w, my0 = h, mx1 = -1, my1 = -1;
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                if (mascara[x, y]) { mx0 = Math.Min(mx0, x); my0 = Math.Min(my0, y); mx1 = Math.Max(mx1, x); my1 = Math.Max(my1, y); }
            return new Silueta(mascara, mx0, my0, mx1, my1, w, h);
        }

        private static bool[,] Todo(int w, int h)
        {
            var m = new bool[w, h];
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) m[x, y] = true;
            return m;
        }
    }
}

/// <summary>Fotos de producto: abrirlas con un tamaño máximo y separar el producto del fondo liso.</summary>
public static class FotosProducto
{
    /// <summary>Lado máximo de las fotos ya recortadas: de sobra para la ficha y el 3D.</summary>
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
