using System.Text;

namespace AmaSon.Shared;

// La firma de quien recoge el paquete, en un texto corto que cabe en paquete.firma_url (255 caracteres).
// Así se guarda en la base de datos sin depender del disco del servidor, que en Render se borra.
// Formato: "firma:" y los trazos separados por puntos. Cada punto del dibujo son 3 caracteres:
// 18 bits, 9 para la x y 9 para la y (de 0 a 511, con el recuadro de firma dividido en 512 x 512).
public static class FirmaCompacta
{
    public const int LongitudMaxima = 255;
    private const string Prefijo = "firma:";
    private const string Letras = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";

    // Los puntos van de 0 a 1 (la parte del ancho y del alto del recuadro). null si no hay ningún trazo.
    public static string? Crear(IEnumerable<IReadOnlyList<(double X, double Y)>> trazos)
    {
        var dibujo = trazos.Where(trazo => trazo.Count > 1).ToArray();
        if (dibujo.Length == 0)
            return null;

        // Se quitan los puntos que menos cambian el dibujo, cada vez más, hasta que cabe
        for (var tolerancia = 0.002; tolerancia < 1; tolerancia *= 1.3)
        {
            var texto = Prefijo + string.Join('.', dibujo.Select(trazo => Escribir(Simplificar(trazo, tolerancia))));
            if (texto.Length <= LongitudMaxima)
                return texto;
        }
        // Demasiados trazos sueltos: los más largos (cada uno ya solo tiene dos puntos, 7 caracteres)
        var maximo = (LongitudMaxima - Prefijo.Length + 1) / 7;
        return Prefijo + string.Join('.', dibujo.OrderByDescending(trazo => trazo.Count).Take(maximo)
            .Select(trazo => Escribir([trazo[0], trazo[^1]])));
    }

    public static bool EsValida(string? firma) =>
        firma is { Length: <= LongitudMaxima } && firma.StartsWith(Prefijo, StringComparison.Ordinal)
        && firma[Prefijo.Length..].Split('.').All(trazo =>
            trazo.Length >= 6 && trazo.Length % 3 == 0 && trazo.All(letra => Letras.Contains(letra)));

    private static string Escribir(IEnumerable<(double X, double Y)> puntos)
    {
        var texto = new StringBuilder();
        foreach (var (x, y) in puntos)
        {
            var valor = (int)Math.Round(Math.Clamp(x, 0, 1) * 511) << 9 | (int)Math.Round(Math.Clamp(y, 0, 1) * 511);
            texto.Append(Letras[valor >> 12]).Append(Letras[valor >> 6 & 63]).Append(Letras[valor & 63]);
        }
        return texto.ToString();
    }

    // Algoritmo de Douglas-Peucker: conserva los extremos y los puntos que se alejan de la línea que los une
    private static List<(double X, double Y)> Simplificar(IReadOnlyList<(double X, double Y)> puntos, double tolerancia)
    {
        var conservar = new bool[puntos.Count];
        conservar[0] = conservar[^1] = true;
        var tramos = new Stack<(int Desde, int Hasta)>([(0, puntos.Count - 1)]);
        while (tramos.TryPop(out var tramo))
        {
            var (lejano, maxima) = (-1, tolerancia);
            for (var i = tramo.Desde + 1; i < tramo.Hasta; i++)
            {
                var distancia = Distancia(puntos[i], puntos[tramo.Desde], puntos[tramo.Hasta]);
                if (distancia > maxima)
                    (lejano, maxima) = (i, distancia);
            }
            if (lejano < 0)
                continue;
            conservar[lejano] = true;
            tramos.Push((tramo.Desde, lejano));
            tramos.Push((lejano, tramo.Hasta));
        }
        return puntos.Where((_, i) => conservar[i]).ToList();
    }

    private static double Distancia((double X, double Y) p, (double X, double Y) a, (double X, double Y) b)
    {
        var (dx, dy) = (b.X - a.X, b.Y - a.Y);
        var largo2 = dx * dx + dy * dy;
        var t = largo2 == 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / largo2, 0, 1);
        return Math.Sqrt(Math.Pow(p.X - a.X - t * dx, 2) + Math.Pow(p.Y - a.Y - t * dy, 2));
    }
}
