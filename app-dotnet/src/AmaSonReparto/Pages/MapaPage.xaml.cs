using AmaSon.Shared.Dtos;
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

    private readonly MemoryLayer _capaRuta = new("Ruta") { Style = null };
    private CancellationTokenSource? _carga;

    public MapaPage()
    {
        InitializeComponent();

        var mapa = Mapa.Map;
        mapa.BackColor = Color.FromString("#F3F6EF");
        var fondo = OpenStreetMap.CreateTileLayer("amaSon-Reparto");
        fondo.Opacity = 0.45f;
        mapa.Layers.Add(fondo);
        mapa.Layers.Add(_capaRuta);

        mapa.ViewportInitialized += (_, _) => EncuadrarRuta();
        Mapa.SizeChanged += (_, _) => EncuadrarRuta();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await CargarAsync();
    }

    protected override void OnDisappearing()
    {
        _carga?.Cancel();
        base.OnDisappearing();
    }

    private async void OnReintentarClicked(object? sender, EventArgs e) => await CargarAsync();

    private async Task CargarAsync()
    {
        _carga?.Cancel();
        using var carga = new CancellationTokenSource();
        _carga = carga;
        EstadoMapa.Text = "Cargando tu ruta…";
        Reintentar.IsVisible = false;
        _capaRuta.Features = [];
        _capaRuta.DataHasChanged();

        try
        {
            var ruta = await RutaRepartoClient.ObtenerRutaActualAsync(carga.Token);
            carga.Token.ThrowIfCancellationRequested();
            if (ruta is null)
            {
                EstadoMapa.Text = "No tienes una ruta asignada.";
                return;
            }

            if (ruta.Plan is null)
            {
                EstadoMapa.Text = $"Furgoneta {ruta.Matricula} · {ruta.AvisoPlan ?? "Sin entregas pendientes"}";
                Reintentar.IsVisible = ruta.AvisoPlan is not null;
                return;
            }

            EstadoMapa.Text = $"Furgoneta {ruta.Matricula} · {ruta.Entregas.Count} entregas";
            MostrarPlan(ruta.Plan, ruta.Entregas);
        }
        catch (Exception error)
        {
            if (!carga.IsCancellationRequested)
            {
                EstadoMapa.Text = RutaRepartoClient.MensajeError(error);
                Reintentar.IsVisible = true;
            }
        }
        finally
        {
            if (_carga == carga)
                _carga = null;
        }
    }

    private void MostrarPlan(PlanRutaDto plan, IReadOnlyList<EntregaDto> entregas)
    {
        var elementos = new List<IFeature>
        {
            Linea(plan.Trazado.Select(APunto)),
            Marcador(APunto(plan.Salida), SvgPunto, "Salida", "Almacén")
        };
        var porPaquete = entregas.ToDictionary(entrega => entrega.IdPaquete);
        for (var i = 0; i < plan.Paradas.Count; i++)
        {
            var parada = plan.Paradas[i];
            var entrega = porPaquete[parada.IdPaquete];
            elementos.Add(Marcador(APunto(parada.Ubicacion), i == 0 ? SvgPaquete : SvgPunto,
                i == 0 ? "1. Próxima entrega" : $"{i + 1}. Entrega", entrega.Direccion));
        }

        _capaRuta.Features = elementos;
        _capaRuta.DataHasChanged();
        EncuadrarRuta();
    }

    private void EncuadrarRuta()
    {
        if (_capaRuta.Extent is { } caja && Mapa.Width > 0 && Mapa.Height > 0)
            Mapa.Map.Navigator.ZoomToBox(
                caja.Grow(Math.Max(caja.Width * 0.3, 100), Math.Max(caja.Height * 0.45, 100)), MBoxFit.Fit);
    }

    // Mapsui dibuja en metros de la proyección Web Mercator.
    private static MPoint APunto(CoordenadaDto punto)
    {
        var (x, y) = SphericalMercator.FromLonLat(punto.Longitud, punto.Latitud);
        return new MPoint(x, y);
    }

    private static GeometryFeature Linea(IEnumerable<MPoint> puntos)
    {
        var linea = new GeometryFeature(new LineString(puntos.Select(p => new Coordinate(p.X, p.Y)).ToArray()));
        var lapiz = new Pen(Marca, 5) { PenStrokeCap = PenStrokeCap.Round, StrokeJoin = StrokeJoin.Round };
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
