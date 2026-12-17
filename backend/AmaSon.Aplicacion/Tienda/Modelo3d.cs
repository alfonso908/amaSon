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
                         && Ve(siluetas, Arriba, ux, uz) && Ve(siluetas, Abajo, ux, 1 - uz);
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

    /// <summary>La forma del producto en una foto: lo que no es fondo, con los huecos de dentro rellenos.</summary>
    private sealed class Silueta
    {
        private readonly bool[,] mascara;
        private readonly int x0, y0, x1, y1;
        public Recorte Recorte { get; }

        private Silueta(bool[,] mascara, int x0, int y0, int x1, int y1, int ancho, int alto)
        {
            (this.mascara, this.x0, this.y0, this.x1, this.y1) = (mascara, x0, y0, x1, y1);
            Recorte = new Recorte((double)x0 / ancho, (double)y0 / alto, (double)(x1 + 1) / ancho, (double)(y1 + 1) / alto);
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
            using var original = SKBitmap.Decode(bytes) ?? throw new ArgumentException("Una de las fotos no es una imagen.");
            var escala = Math.Min(1.0, (double)LadoAnalisis / Math.Max(original.Width, original.Height));
            int w = Math.Max(1, (int)Math.Round(original.Width * escala)), h = Math.Max(1, (int)Math.Round(original.Height * escala));
            using var img = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            if (!original.ScalePixels(img, new SKSamplingOptions(SKFilterMode.Linear))) throw new ArgumentException("Una de las fotos no es una imagen.");
            var px = img.Pixels;

            // El fondo: el color más repetido del borde (mediana por canal)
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

            // Fuera es el fondo que se alcanza desde el borde; lo demás es el producto (con sus huecos rellenos)
            var fuera = new bool[w, h];
            var pila = new Stack<(int X, int Y)>();
            for (var x = 0; x < w; x++) { pila.Push((x, 0)); pila.Push((x, h - 1)); }
            for (var y = 0; y < h; y++) { pila.Push((0, y)); pila.Push((w - 1, y)); }
            while (pila.Count > 0)
            {
                var (x, y) = pila.Pop();
                if (x < 0 || y < 0 || x >= w || y >= h || fuera[x, y] || !EsFondo(px[y * w + x])) continue;
                fuera[x, y] = true;
                pila.Push((x + 1, y)); pila.Push((x - 1, y)); pila.Push((x, y + 1)); pila.Push((x, y - 1));
            }

            var mascara = new bool[w, h];
            int mx0 = w, my0 = h, mx1 = -1, my1 = -1, total = 0;
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                if (fuera[x, y]) continue;
                mascara[x, y] = true;
                total++;
                mx0 = Math.Min(mx0, x); my0 = Math.Min(my0, y); mx1 = Math.Max(mx1, x); my1 = Math.Max(my1, y);
            }
            // Sin fondo que quitar (o casi nada de producto), la foto entera es el producto
            if (total == 0 || total < w * h / 100)
            {
                for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) mascara[x, y] = true;
                (mx0, my0, mx1, my1) = (0, 0, w - 1, h - 1);
            }
            return new Silueta(mascara, mx0, my0, mx1, my1, w, h);
        }
    }
}
