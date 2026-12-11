using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AmaSon.Shared.Dtos;
using AmaSonReparto.Servicios;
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

    // Simulador: cada cuánto se mueve la furgoneta y cuántos metros avanza cada vez.
    // (Va más rápido que un coche de verdad para poder ver la ruta entera en un minuto)
    private static readonly TimeSpan PasoSimulacion = TimeSpan.FromMilliseconds(250);
    private const double MetrosPorPasoSimulacion = 20;

    private static readonly HttpClient _http = new() { BaseAddress = new Uri(Constantes.UrlApi) };

    private RutaDto? _ruta;
    private Navegacion? _navegacion;
    private MemoryLayer? _capaFurgoneta;   // Capa solo para el marcador que se mueve
    private bool _simulando;
    private double _metrosSimulados;
    private bool _gpsActivo;

    public MapaPage()
    {
        InitializeComponent();

        var mapa = Mapa.Map;

        // Fondo del mapa: OpenStreetMap (gratis, sin clave), pero "apagado":
        // se pinta medio transparente sobre el verde suave del diseño (#F3F6EF).
        mapa.BackColor = Color.FromString("#F3F6EF");
        var fondo = OpenStreetMap.CreateTileLayer("amaSon-Reparto");
        fondo.Opacity = 0.45f;
        mapa.Layers.Add(fondo);

        // Encuadrar la ruta cuando el mapa ya sabe su tamaño (antes, la orden se pierde)
        // y otra vez si cambia de tamaño (en Windows la ventana se coloca un poco después).
        mapa.ViewportInitialized += (_, _) => EncuadrarRuta();
        Mapa.SizeChanged += (_, _) =>
        {
            if (Mapa.Width > 0 && Mapa.Height > 0 && !_simulando) EncuadrarRuta();
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_ruta == null) await CargarRutaAsync();
        IniciarGps();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _simulando = false;   // Los temporizadores se paran solos al ver estas variables a false
        _gpsActivo = false;
        SimularButton.Text = "Simular";
    }

    // 1. Pedir la ruta a nuestra API (que a su vez la pide a OpenRouteService)
    private async Task CargarRutaAsync()
    {
        try
        {
            var peticion = new HttpRequestMessage(HttpMethod.Get, "api/rutas/mia");
            peticion.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", await SecureStorage.GetAsync("token"));
            var respuesta = await _http.SendAsync(peticion);

            if (respuesta.StatusCode == HttpStatusCode.Unauthorized)
            {
                // El token ha caducado (dura 8 horas): volver a iniciar sesión
                await Shell.Current.GoToAsync("//login");
                return;
            }
            if (!respuesta.IsSuccessStatusCode)
            {
                // La API explica el problema en "detail" (por ejemplo, que falta la clave de OpenRouteService)
                var problema = await respuesta.Content.ReadFromJsonAsync<Problema>();
                MostrarAviso(problema?.Detail ?? "No se ha podido calcular la ruta.");
                return;
            }

            _ruta = (await respuesta.Content.ReadFromJsonAsync<RutaDto>())!;
            _navegacion = new Navegacion(_ruta);
            DibujarRuta();
            EncuadrarRuta();
            SimularButton.IsEnabled = true;

            var inicio = _ruta.Puntos[0];
            ActualizarPosicion(inicio[0], inicio[1]);
        }
        catch (HttpRequestException)
        {
            MostrarAviso("No se puede conectar con el servidor. ¿Está la API arrancada?");
        }
    }

    // 2. Pintar la ruta, el destino y la furgoneta
    private void DibujarRuta()
    {
        var puntos = _ruta!.Puntos.Select(p => APunto(p[0], p[1])).ToArray();
        var destino = puntos[^1];

        Mapa.Map.Layers.Add(new MemoryLayer("Ruta")
        {
            Style = null, // Cada elemento lleva su propio estilo
            Features = new List<IFeature>
            {
                Linea(puntos),
                Marcador(destino, SvgPunto, _ruta.Destino, _ruta.DireccionDestino)
            }
        });

        // La furgoneta va en otra capa, añadida después para que se dibuje encima de la ruta
        _capaFurgoneta = new MemoryLayer("Furgoneta") { Style = null };
        Mapa.Map.Layers.Add(_capaFurgoneta);
    }

    // 3. Cada vez que cambia la posición (GPS o simulador): mover la furgoneta y actualizar los textos
    private void ActualizarPosicion(double lat, double lon)
    {
        if (_navegacion == null || _capaFurgoneta == null) return;

        // Se pone un marcador nuevo en la nueva posición. (Si solo se cambian las
        // coordenadas del antiguo, Mapsui sigue creyendo que está donde empezó y deja de dibujarlo.)
        _capaFurgoneta.Features = [Marcador(APunto(lat, lon), SvgPaquete)];
        Mapa.Map.RefreshGraphics();

        var estado = _navegacion.Actualizar(lat, lon);
        MostrarIndicacion(estado);
    }

    private void MostrarIndicacion(EstadoNavegacion estado)
    {
        PanelIndicacion.BackgroundColor = Microsoft.Maui.Graphics.Color.FromArgb("#0F3D2E");
        DestinoLabel.Text = $"{_ruta!.Destino} · {_ruta.DireccionDestino}";

        if (estado.HaLlegado)
        {
            FlechaLabel.Text = Navegacion.Flecha(TipoPaso.Llegada);
            DistanciaManiobraLabel.Text = "Has llegado";
            InstruccionLabel.Text = _ruta.DireccionDestino;
            LuegoLabel.IsVisible = false;
            RestanteLabel.Text = "Entrega";
            return;
        }

        FlechaLabel.Text = Navegacion.Flecha(estado.Maniobra?.Tipo);
        DistanciaManiobraLabel.Text = Navegacion.FormatearDistancia(estado.MetrosHastaManiobra);
        InstruccionLabel.Text = estado.Maniobra?.Instruccion ?? "Continúe hasta el destino";

        // "Luego": la indicación de después, si está cerca (como hace Google Maps)
        LuegoLabel.IsVisible = estado.Luego != null && estado.MetrosHastaManiobra < 300;
        LuegoLabel.Text = estado.Luego != null ? $"Luego {Navegacion.Flecha(estado.Luego.Tipo)} {estado.Luego.Instruccion}" : "";

        RestanteLabel.Text = $"{Navegacion.FormatearTiempo(estado.SegundosRestantes)} · {Navegacion.FormatearDistancia(estado.MetrosRestantes)}";
    }

    private void MostrarAviso(string mensaje)
    {
        PanelIndicacion.BackgroundColor = Microsoft.Maui.Graphics.Color.FromArgb("#FF9A76"); // Color "Aviso"
        FlechaLabel.Text = "!";
        DistanciaManiobraLabel.Text = "Sin ruta";
        InstruccionLabel.Text = mensaje;
        LuegoLabel.IsVisible = false;
    }

    // ---- Simulador: mueve la furgoneta por la ruta (para probar en el PC, sin GPS) ----

    private void OnSimularClicked(object? sender, EventArgs e)
    {
        if (_navegacion == null) return;

        _simulando = !_simulando;
        SimularButton.Text = _simulando ? "Parar" : "Simular";
        if (!_simulando) return;

        if (_metrosSimulados >= _navegacion.LongitudTotal) _metrosSimulados = 0; // Empezar de nuevo
        Mapa.Map.Navigator.ZoomToLevel(16); // Acercar, como un navegador

        Dispatcher.StartTimer(PasoSimulacion, () =>
        {
            if (!_simulando) return false; // false = parar el temporizador

            _metrosSimulados = Math.Min(_metrosSimulados + MetrosPorPasoSimulacion, _navegacion.LongitudTotal);
            var (lat, lon) = _navegacion.PuntoA(_metrosSimulados);
            ActualizarPosicion(lat, lon);
            Mapa.Map.Navigator.CenterOn(APunto(lat, lon)); // La cámara sigue a la furgoneta

            if (_metrosSimulados >= _navegacion.LongitudTotal)
            {
                _simulando = false;
                SimularButton.Text = "Simular";
            }
            return _simulando;
        });
    }

    // ---- GPS: en el móvil, la posición real del repartidor cada 3 segundos ----

    private async void IniciarGps()
    {
        // En Windows (solo para probar) no hay GPS: se usa el botón Simular
        if (DeviceInfo.Platform != DevicePlatform.Android || _gpsActivo || _navegacion == null) return;

        if (await Permissions.RequestAsync<Permissions.LocationWhenInUse>() != PermissionStatus.Granted)
            return;

        _gpsActivo = true;
        Dispatcher.StartTimer(TimeSpan.FromSeconds(3), () =>
        {
            if (!_gpsActivo) return false;
            if (!_simulando) _ = LeerGpsAsync();
            return true;
        });
    }

    private async Task LeerGpsAsync()
    {
        try
        {
            var posicion = await Geolocation.GetLocationAsync(
                new GeolocationRequest(GeolocationAccuracy.Best, TimeSpan.FromSeconds(5)));
            if (posicion != null) ActualizarPosicion(posicion.Latitude, posicion.Longitude);
        }
        catch (Exception)
        {
            // GPS apagado o sin señal: se vuelve a intentar en la siguiente vuelta
        }
    }

    // ---- Ayudas para dibujar ----

    private void EncuadrarRuta()
    {
        if (_ruta == null) return;

        // Rectángulo que contiene toda la ruta, con margen (más por arriba y abajo, por los paneles)
        var puntos = _ruta.Puntos.Select(p => APunto(p[0], p[1])).ToList();
        var caja = new MRect(puntos.Min(p => p.X), puntos.Min(p => p.Y), puntos.Max(p => p.X), puntos.Max(p => p.Y));
        Mapa.Map.Navigator.ZoomToBox(caja.Grow(caja.Width * 0.2, caja.Height * 0.6), MBoxFit.Fit);
    }

    // Los mapas web no usan latitud/longitud directamente, sino metros ("SphericalMercator").
    private static MPoint APunto(double lat, double lon)
    {
        var (x, y) = SphericalMercator.FromLonLat(lon, lat);
        return new MPoint(x, y);
    }

    private static GeometryFeature Linea(MPoint[] puntos)
    {
        var linea = new GeometryFeature(new LineString(puntos.Select(p => new Coordinate(p.X, p.Y)).ToArray()));
        var lapiz = new Pen(Marca, 6) { PenStrokeCap = PenStrokeCap.Round, StrokeJoin = StrokeJoin.Round };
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

    // Respuesta de error de la API (formato estándar "ProblemDetails")
    private record Problema(string? Detail);

    // Destino: círculo blanco con borde verde de marca
    private const string SvgPunto =
        "<svg xmlns='http://www.w3.org/2000/svg' width='24' height='24' viewBox='0 0 24 24'>" +
        "<circle cx='12' cy='12' r='8' fill='#FFFFFF' stroke='#0F3D2E' stroke-width='4'/></svg>";

    // Furgoneta/paquete: círculo verde de marca con borde blanco y un cubo lima dentro
    private const string SvgPaquete =
        "<svg xmlns='http://www.w3.org/2000/svg' width='52' height='52' viewBox='0 0 52 52'>" +
        "<circle cx='26' cy='26' r='25' fill='#FFFFFF'/>" +
        "<circle cx='26' cy='26' r='21' fill='#0F3D2E'/>" +
        "<polygon points='26,15 36,20.5 26,26 16,20.5' fill='#E2F99A'/>" +
        "<polygon points='16,20.5 26,26 26,37 16,31.5' fill='#C8F04B'/>" +
        "<polygon points='26,26 36,20.5 36,31.5 26,37' fill='#9BC22A'/></svg>";
}
