using Mapsui;
using Mapsui.Layers;
using Mapsui.Nts;
using Mapsui.Projections;
using Mapsui.Styles;
using Mapsui.Tiling;
using NetTopologySuite.Geometries;
using Color = Mapsui.Styles.Color;

namespace AmaSonReparto.Pages;

public partial class MapaPage : ContentPage
{
    // Colores del diseño amaSón (los mismos que Resources/Styles/Colors.xaml)
    private static readonly Color Marca = Color.FromString("#0F3D2E");
    private static readonly Color TextoSuave = Color.FromString("#5F6F68");

    // ---- DATOS DE EJEMPLO (del archivo de datos de prueba de la BD) ----
    // Cuando la API tenga rutas, esto vendrá de ella.
    // Recorrido de la furgoneta 1234LMN (tabla posicion_vehiculo, ruta 1), en (latitud, longitud).
    private static readonly (double Lat, double Lon)[] Recorrido =
    [
        (40.416800, -3.703800),
        (40.415900, -3.705100),
        (40.414700, -3.706900),
        (40.413300, -3.708400),
        (40.411800, -3.709600)
    ];

    // Siguiente entrega de la ruta 1: paquete AMS-PKG-000003, Avenida de América 40 (posición aproximada).
    private static readonly (double Lat, double Lon) Destino = (40.438700, -3.675300);

    public MapaPage()
    {
        InitializeComponent();

        var mapa = Mapa.Map;

        // 1. Fondo del mapa: OpenStreetMap (gratis, sin clave), pero "apagado":
        //    se pinta medio transparente sobre el verde suave del diseño (#F3F6EF),
        //    así los colores quedan suaves como en el diseño de amaSón.
        mapa.BackColor = Color.FromString("#F3F6EF");
        var fondo = OpenStreetMap.CreateTileLayer("amaSon-Reparto");
        fondo.Opacity = 0.45f;
        mapa.Layers.Add(fondo);

        // 2. Encima, la ruta del repartidor (de momento, con los datos de ejemplo).
        mapa.Layers.Add(CrearCapaRuta());

        // 3. Encuadrar toda la ruta cuando el mapa ya sabe su tamaño en pantalla
        //    (si se hace antes, la orden se pierde) y otra vez si cambia de tamaño
        //    (en Windows la ventana termina de colocarse un poco después).
        mapa.ViewportInitialized += (_, _) => EncuadrarRuta();
        Mapa.SizeChanged += (_, _) =>
        {
            if (Mapa.Width > 0 && Mapa.Height > 0) EncuadrarRuta();
        };
    }

    private static MemoryLayer CrearCapaRuta()
    {
        var recorrido = Recorrido.Select(p => APunto(p.Lat, p.Lon)).ToArray();
        var furgoneta = recorrido[^1];          // Última posición conocida
        var destino = APunto(Destino.Lat, Destino.Lon);

        var elementos = new List<IFeature>
        {
            // Lo ya recorrido: línea verde continua
            Linea(recorrido, punteada: false),
            // Lo que falta hasta la entrega: línea verde de puntos
            Linea([furgoneta, destino], punteada: true),

            // Marcadores con su etiqueta, como en el diseño
            Marcador(recorrido[0], SvgPunto),  // Salida: solo el círculo, para no tapar el paquete
            Marcador(destino, SvgPunto, "Lucía Romero", "Avenida de América 40"),
            Marcador(furgoneta, SvgPaquete, "Tu ruta", "En reparto")
        };

        // Style = null: cada elemento lleva su propio estilo
        return new MemoryLayer("Ruta") { Features = elementos, Style = null };
    }

    private void EncuadrarRuta()
    {
        // Rectángulo que contiene todos los puntos, con un margen alrededor
        var puntos = Recorrido.Append(Destino).Select(p => APunto(p.Lat, p.Lon)).ToList();
        var caja = new MRect(puntos.Min(p => p.X), puntos.Min(p => p.Y), puntos.Max(p => p.X), puntos.Max(p => p.Y));
        // MBoxFit.Fit = que quepa entera (sin recortar por ningún lado)
        //    El margen vertical es mayor para que quepan las etiquetas de debajo.
        Mapa.Map.Navigator.ZoomToBox(caja.Grow(caja.Width * 0.3, caja.Height * 0.45), MBoxFit.Fit);
    }

    // Los mapas web no usan latitud/longitud directamente, sino metros ("SphericalMercator").
    private static MPoint APunto(double lat, double lon)
    {
        var (x, y) = SphericalMercator.FromLonLat(lon, lat);
        return new MPoint(x, y);
    }

    private static GeometryFeature Linea(MPoint[] puntos, bool punteada)
    {
        var linea = new GeometryFeature(new LineString(puntos.Select(p => new Coordinate(p.X, p.Y)).ToArray()));
        var lapiz = new Pen(Marca, 5) { PenStrokeCap = PenStrokeCap.Round, StrokeJoin = StrokeJoin.Round };
        if (punteada)
        {
            // Trazos de longitud casi 0 con punta redonda = puntos.
            // Los valores se multiplican por el grosor: 2.2 × 5 = 11 píxeles entre puntos.
            lapiz.PenStyle = PenStyle.UserDefined;
            lapiz.DashArray = [0.1f, 2.2f];
        }
        // Outline = null: sin el borde gris que Mapsui pone a las líneas por defecto
        linea.Styles.Add(new VectorStyle { Line = lapiz, Outline = null });
        return linea;
    }

    private static PointFeature Marcador(MPoint punto, string svg, string? titulo = null, string? subtitulo = null)
    {
        var marcador = new PointFeature(punto);

        // El icono (círculo o paquete) dibujado con SVG
        marcador.Styles.Add(new ImageStyle { Image = "svg-content://" + svg });
        if (titulo == null) return marcador; // Sin etiqueta

        // La etiqueta blanca con título y subtítulo, debajo del icono
        marcador.Styles.Add(new CalloutStyle
        {
            Type = CalloutType.Detail,
            Title = titulo,
            TitleFontColor = Marca,
            TitleFont = new Mapsui.Styles.Font { Size = 13, Bold = true },
            Subtitle = subtitulo,
            SubtitleFontColor = TextoSuave,
            SubtitleFont = new Mapsui.Styles.Font { Size = 12 },
            MaxWidth = 220, // Ancho máximo del texto (sin esto, sale una letra por línea)
            // La "caja" de la etiqueta: fondo blanco, borde suave, esquinas redondeadas y sin pico
            BalloonDefinition = new CalloutBalloonDefinition
            {
                BackgroundColor = Color.White,
                Color = Color.FromString("#E3E8DE"),
                StrokeWidth = 1,
                RectRadius = 10,
                Padding = new MRect(12, 8, 12, 8),
                TailHeight = 0,
                ShadowWidth = 0
            },
            Offset = new Offset(0, -66) // Debajo del icono (en Mapsui, Y positivo = hacia arriba)
        });
        return marcador;
    }

    // Punto de inicio / destino: círculo blanco con borde verde de marca
    private const string SvgPunto =
        "<svg xmlns='http://www.w3.org/2000/svg' width='24' height='24' viewBox='0 0 24 24'>" +
        "<circle cx='12' cy='12' r='8' fill='#FFFFFF' stroke='#0F3D2E' stroke-width='4'/></svg>";

    // Paquete en reparto: círculo verde de marca con borde blanco y un cubo lima dentro
    private const string SvgPaquete =
        "<svg xmlns='http://www.w3.org/2000/svg' width='52' height='52' viewBox='0 0 52 52'>" +
        "<circle cx='26' cy='26' r='25' fill='#FFFFFF'/>" +
        "<circle cx='26' cy='26' r='21' fill='#0F3D2E'/>" +
        "<polygon points='26,15 36,20.5 26,26 16,20.5' fill='#E2F99A'/>" +
        "<polygon points='16,20.5 26,26 26,37 16,31.5' fill='#C8F04B'/>" +
        "<polygon points='26,26 36,20.5 36,31.5 26,37' fill='#9BC22A'/></svg>";
}
