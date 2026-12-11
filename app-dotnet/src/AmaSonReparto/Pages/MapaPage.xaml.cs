using System.Globalization;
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
    private const double MetrosPorPasoSimulacion = 15;

    // GPS: lecturas con un error mayor que este (en metros) no se usan para guiar
    private const double PrecisionMinima = 30;

    // Tiempo mínimo entre dos recálculos de ruta (para no gastar el cupo de OpenRouteService)
    private static readonly TimeSpan EsperaEntreRecalculos = TimeSpan.FromSeconds(30);

    private static readonly HttpClient _http = new() { BaseAddress = new Uri(Constantes.UrlApi) };
    private static readonly Random _azar = new();

    private RutaDto? _ruta;
    private Navegacion? _navegacion;
    private MemoryLayer? _capaRuta;        // Línea de la ruta y destino
    private MemoryLayer? _capaFurgoneta;   // Capa solo para el marcador que se mueve
    private MemoryLayer? _capaEntregas;    // Marcas de los pedidos ya entregados
    private (double Lat, double Lon)? _posicion; // Última posición de la furgoneta
    private bool _simulando;
    private double _metrosSimulados;
    private bool _gpsActivo;
    private bool _siguiendo;               // La cámara sigue a la furgoneta y gira con ella
    private DateTime _ultimoCalculo = DateTime.MinValue;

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

        // Permitir girar el mapa (para ponerlo en el sentido de la marcha, como un navegador)
        mapa.Navigator.RotationLock = false;

        // Encuadrar la ruta cuando el mapa ya sabe su tamaño (antes, la orden se pierde)
        // y otra vez si cambia de tamaño (en Windows la ventana se coloca un poco después).
        mapa.ViewportInitialized += (_, _) => EncuadrarRuta();
        Mapa.SizeChanged += (_, _) =>
        {
            if (Mapa.Width > 0 && Mapa.Height > 0 && !_siguiendo) EncuadrarRuta();
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_ruta == null) await CargarRutaAsync();
        await IniciarGpsAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        PararSimulacion();
        PararGps();
    }

    // 1. Pedir la ruta a nuestra API (que a su vez la pide a OpenRouteService).
    //    Con lat/lon: ruta nueva desde ahí (al salirse de la ruta). Sin ellos: la ruta del día.
    private async Task CargarRutaAsync(double? lat = null, double? lon = null)
    {
        _ultimoCalculo = DateTime.Now;
        try
        {
            var url = "api/rutas/mia";
            if (lat != null && lon != null)
                url += string.Create(CultureInfo.InvariantCulture, $"?lat={lat:F6}&lon={lon:F6}");

            var peticion = new HttpRequestMessage(HttpMethod.Get, url);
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
                MostrarAviso("Sin ruta", problema?.Detail ?? "No se ha podido calcular la ruta.");
                return;
            }

            _ruta = (await respuesta.Content.ReadFromJsonAsync<RutaDto>())!;
            if (_ruta.Puntos.Count == 0)
            {
                RutaTerminada();
                return;
            }
            _navegacion = new Navegacion(_ruta);
            DibujarRuta();
            SimularButton.IsEnabled = true;

            if (lat != null && lon != null)
            {
                ProcesarPosicion(lat.Value, lon.Value); // Seguir desde donde está
                if (!_siguiendo) EncuadrarRuta();
            }
            else
            {
                EncuadrarRuta();
                var inicio = _ruta.Puntos[0];
                ProcesarPosicion(inicio[0], inicio[1]);
            }
        }
        catch (HttpRequestException)
        {
            MostrarAviso("Sin ruta", "No se puede conectar con el servidor. ¿Está la API arrancada?");
        }
    }

    // 2. Pintar la ruta, el destino y la furgoneta (si se recalcula, se quita la ruta anterior)
    private void DibujarRuta()
    {
        if (_capaRuta != null) Mapa.Map.Layers.Remove(_capaRuta);
        if (_capaFurgoneta != null) Mapa.Map.Layers.Remove(_capaFurgoneta);
        DibujarEntregas();

        var puntos = _ruta!.Puntos.Select(p => APunto(p[0], p[1])).ToArray();
        // El destino de verdad (el portal); si la API no lo manda, el final de la ruta
        var destino = _ruta.PuntoDestino is { Length: 2 } d ? APunto(d[0], d[1]) : puntos[^1];

        _capaRuta = new MemoryLayer("Ruta")
        {
            Style = null, // Cada elemento lleva su propio estilo
            Features = new List<IFeature>
            {
                Linea(puntos),
                // Del final de la ruta (en la calle) hasta el portal: línea de puntos, como en Google Maps
                Linea([puntos[^1], destino], punteada: true),
                Marcador(destino, SvgPunto, _ruta.Destino, _ruta.DireccionDestino)
            }
        };
        Mapa.Map.Layers.Add(_capaRuta);

        // La furgoneta va en otra capa, añadida después para que se dibuje encima de la ruta
        _capaFurgoneta = new MemoryLayer("Furgoneta") { Style = null };
        Mapa.Map.Layers.Add(_capaFurgoneta);
    }

    // Una marca donde se ha dejado cada pedido entregado
    private void DibujarEntregas()
    {
        if (_capaEntregas != null) Mapa.Map.Layers.Remove(_capaEntregas);
        _capaEntregas = new MemoryLayer("Entregas")
        {
            Style = null,
            Features = _ruta!.Entregas
                .Select(e => (IFeature)Marcador(APunto(e.Lat, e.Lon), SvgEntregado, e.Destino, $"Entregado · {e.Hora:HH:mm}"))
                .ToList()
        };
        Mapa.Map.Layers.Add(_capaEntregas);
    }

    // No quedan pedidos: solo las marcas de lo entregado
    private void RutaTerminada()
    {
        if (_capaRuta != null) Mapa.Map.Layers.Remove(_capaRuta);
        if (_capaFurgoneta != null) Mapa.Map.Layers.Remove(_capaFurgoneta);
        _capaRuta = _capaFurgoneta = null;
        _navegacion = null;
        DibujarEntregas();
        Mapa.Map.RefreshGraphics();

        PanelIndicacion.BackgroundColor = Microsoft.Maui.Graphics.Color.FromArgb("#0F3D2E");
        FlechaLabel.Text = "✓";
        SalidaLabel.IsVisible = LuegoLabel.IsVisible = false;
        DistanciaManiobraLabel.Text = "Ruta terminada";
        InstruccionLabel.Text = $"{_ruta!.Entregas.Count} pedidos entregados hoy";
        RestanteLabel.Text = "Sin pedidos pendientes";
        DestinoLabel.Text = "";
        SimularButton.IsEnabled = false;
        EntregarButton.IsVisible = false;
        Seguir(false);
    }

    // ---- Entrega: al llegar, escanear y confirmar; después, ruta al siguiente pedido ----

    private async void OnEntregarClicked(object? sender, EventArgs e)
    {
        if (_ruta == null || _ruta.CodigoPedido == "") return;
        PararSimulacion();

        var pagina = new EntregaPage(_ruta, EnviarEntregaAsync);
        await Navigation.PushModalAsync(pagina);
        if (!await pagina.Resultado) return;

        // Entregado: nueva ruta desde aquí hasta el siguiente pedido
        _metrosSimulados = 0;
        EntregarButton.IsVisible = false;
        await CargarRutaAsync(_posicion?.Lat, _posicion?.Lon);
    }

    // POST api/entregas. Devuelve el error para el repartidor, o null si ha ido bien.
    private async Task<string?> EnviarEntregaAsync(ConfirmarEntregaRequest entrega)
    {
        // La marca va donde está la furgoneta; si no se sabe, en el destino
        var donde = _posicion ?? (_ruta!.PuntoDestino is { Length: 2 } d ? (d[0], d[1]) : (0, 0));
        entrega.Lat = donde.Item1;
        entrega.Lon = donde.Item2;
        try
        {
            var peticion = new HttpRequestMessage(HttpMethod.Post, "api/entregas") { Content = JsonContent.Create(entrega) };
            peticion.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", await SecureStorage.GetAsync("token"));
            var respuesta = await _http.SendAsync(peticion);
            if (respuesta.IsSuccessStatusCode) return null;
            if (respuesta.StatusCode == HttpStatusCode.Unauthorized) return "La sesión ha caducado: vuelve a iniciar sesión.";
            var problema = await respuesta.Content.ReadFromJsonAsync<Problema>();
            return problema?.Detail ?? "No se ha podido confirmar la entrega.";
        }
        catch (HttpRequestException)
        {
            return "No se puede conectar con el servidor.";
        }
    }

    // 3. Cada vez que llega una posición (GPS o simulador): ajustarla a la carretera,
    //    mover la furgoneta, girar el mapa y actualizar las indicaciones.
    private void ProcesarPosicion(double lat, double lon, double? rumbo = null, double? velocidad = null)
    {
        if (_navegacion == null || _capaFurgoneta == null) return;

        var estado = _navegacion.Actualizar(lat, lon, rumbo, velocidad);
        var punto = APunto(estado.Lat, estado.Lon);
        _posicion = (estado.Lat, estado.Lon);

        // Se pone un marcador nuevo en la nueva posición. (Si solo se cambian las
        // coordenadas del antiguo, Mapsui sigue creyendo que está donde empezó y deja de dibujarlo.)
        _capaFurgoneta.Features = [MarcadorFurgoneta(punto, estado.Rumbo)];

        if (_siguiendo)
        {
            // Como un navegador: la furgoneta en el centro y el mapa girado hacia donde va
            Mapa.Map.Navigator.CenterOn(punto);
            Mapa.Map.Navigator.RotateTo(-estado.Rumbo);
        }
        Mapa.Map.RefreshGraphics();

        MostrarIndicacion(estado);

        // Se ha salido de la ruta (o va en sentido contrario): pedir una ruta nueva desde donde está
        if (estado.HayQueRecalcular && !_simulando && DateTime.Now - _ultimoCalculo > EsperaEntreRecalculos)
            _ = CargarRutaAsync(lat, lon);
    }

    private void MostrarIndicacion(EstadoNavegacion estado)
    {
        DestinoLabel.Text = $"{_ruta!.Destino} · {_ruta.DireccionDestino}" + (_ruta.DestinoExacto ? "" : " (aprox.)")
            + (_ruta.PedidosRestantes > 1 ? $" · quedan {_ruta.PedidosRestantes}" : "");
        // Se puede entregar en cualquier momento (el GPS puede fallar cerca del portal); al llegar, se avisa
        EntregarButton.IsVisible = _ruta.CodigoPedido != "";

        if (estado.FueraDeRuta)
        {
            MostrarAviso("Fuera de la ruta", estado.HayQueRecalcular ? "Recalculando la ruta..." : "Vuelva a la ruta");
            return;
        }

        PanelIndicacion.BackgroundColor = Microsoft.Maui.Graphics.Color.FromArgb("#0F3D2E");

        if (estado.HaLlegado)
        {
            FlechaLabel.Text = Navegacion.Flecha(TipoPaso.Llegada);
            SalidaLabel.IsVisible = false;
            DistanciaManiobraLabel.Text = "Has llegado";
            InstruccionLabel.Text = _ruta.DireccionDestino;
            LuegoLabel.IsVisible = false;
            RestanteLabel.Text = _ruta.TipoEntrega == TipoEntrega.Cliente
                ? "Entrega: QR del paquete + DNI"
                : "Punto de recogida: QR del paquete + QR del punto";
            return;
        }

        FlechaLabel.Text = Navegacion.Flecha(estado.Maniobra?.Tipo);
        DistanciaManiobraLabel.Text = Navegacion.FormatearDistancia(estado.MetrosHastaManiobra);
        InstruccionLabel.Text = estado.Maniobra?.Instruccion ?? "Continúe hasta el destino";

        // Rotondas: qué salida tomar, debajo de la flecha
        SalidaLabel.Text = Navegacion.TextoSalida(estado.Maniobra);
        SalidaLabel.IsVisible = SalidaLabel.Text != "";

        // "Luego": la indicación de después, si está cerca (como hace Google Maps)
        LuegoLabel.IsVisible = estado.Luego != null && estado.MetrosHastaManiobra < 300;
        LuegoLabel.Text = estado.Luego != null ? $"Luego {Navegacion.Flecha(estado.Luego.Tipo)} {estado.Luego.Instruccion}" : "";

        RestanteLabel.Text = $"{Navegacion.FormatearTiempo(estado.SegundosRestantes)} · {Navegacion.FormatearDistancia(estado.MetrosRestantes)}";
    }

    private void MostrarAviso(string titulo, string mensaje)
    {
        PanelIndicacion.BackgroundColor = Microsoft.Maui.Graphics.Color.FromArgb("#FF9A76"); // Color "Aviso"
        FlechaLabel.Text = "!";
        SalidaLabel.IsVisible = false;
        DistanciaManiobraLabel.Text = titulo;
        InstruccionLabel.Text = mensaje;
        LuegoLabel.IsVisible = false;
    }

    // Seguir a la furgoneta (navegando) o ver la ruta entera con el norte arriba
    private void Seguir(bool seguir)
    {
        _siguiendo = seguir;
        if (seguir)
        {
            Mapa.Map.Navigator.ZoomToLevel(17); // Acercar, como un navegador
        }
        else
        {
            Mapa.Map.Navigator.RotateTo(0);
            EncuadrarRuta();
        }
    }

    // ---- Simulador: mueve la furgoneta por la ruta (para probar en el PC, sin GPS) ----
    // Imita al GPS: la posición "baila" unos metros, como en la realidad, para ver que se ajusta a la carretera.

    private void OnSimularClicked(object? sender, EventArgs e)
    {
        if (_navegacion == null) return;
        if (_simulando)
        {
            PararSimulacion();
            return;
        }

        _simulando = true;
        SimularButton.Text = "Parar";
        if (_metrosSimulados >= _navegacion.LongitudTotal) _metrosSimulados = 0; // Empezar de nuevo
        Seguir(true);

        Dispatcher.StartTimer(PasoSimulacion, () =>
        {
            if (!_simulando || _navegacion == null) return false; // false = parar el temporizador

            _metrosSimulados = Math.Min(_metrosSimulados + MetrosPorPasoSimulacion, _navegacion.LongitudTotal);
            var (lat, lon, rumbo) = _navegacion.PuntoA(_metrosSimulados);

            // Error de GPS de hasta ±6 m (1 metro ≈ 0,000009 grados)
            lat += (_azar.NextDouble() - 0.5) * 12 * 0.000009;
            lon += (_azar.NextDouble() - 0.5) * 12 * 0.000012;
            var velocidad = MetrosPorPasoSimulacion / PasoSimulacion.TotalSeconds;
            ProcesarPosicion(lat, lon, rumbo + (_azar.NextDouble() - 0.5) * 10, velocidad);

            if (_metrosSimulados >= _navegacion.LongitudTotal) PararSimulacion();
            return _simulando;
        });
    }

    private void PararSimulacion()
    {
        if (!_simulando) return;
        _simulando = false;
        SimularButton.Text = "Simular";
        if (!_gpsActivo) Seguir(false);
    }

    // ---- GPS: en el móvil, la posición real del repartidor cada segundo ----

    private async Task IniciarGpsAsync()
    {
        // En Windows (solo para probar) no hay GPS: se usa el botón Simular
        if (DeviceInfo.Platform != DevicePlatform.Android || _gpsActivo || _navegacion == null) return;

        if (await Permissions.RequestAsync<Permissions.LocationWhenInUse>() != PermissionStatus.Granted)
        {
            GpsLabel.Text = "Sin permiso de ubicación: actívalo en los ajustes de la app";
            GpsLabel.IsVisible = true;
            return;
        }

        try
        {
            // Escuchar el GPS sin parar con la máxima precisión (en vez de preguntar de vez en cuando)
            Geolocation.LocationChanged += OnUbicacionCambiada;
            _gpsActivo = await Geolocation.StartListeningForegroundAsync(
                new GeolocationListeningRequest(GeolocationAccuracy.Best, TimeSpan.FromSeconds(1)));
            if (_gpsActivo) Seguir(true);
        }
        catch (FeatureNotEnabledException)
        {
            GpsLabel.Text = "El GPS está apagado: actívalo para seguir la ruta";
            GpsLabel.IsVisible = true;
        }
    }

    private void PararGps()
    {
        if (!_gpsActivo) return;
        Geolocation.LocationChanged -= OnUbicacionCambiada;
        Geolocation.StopListeningForeground();
        _gpsActivo = false;
    }

    private void OnUbicacionCambiada(object? sender, GeolocationLocationChangedEventArgs e)
    {
        var ubicacion = e.Location;
        MainThread.BeginInvokeOnMainThread(() => UsarUbicacion(ubicacion));
    }

    private void UsarUbicacion(Microsoft.Maui.Devices.Sensors.Location ubicacion)
    {
        if (_simulando) return;

        // Precisión: cuántos metros puede estar equivocado el GPS.
        // Si es mala (por ejemplo, con la "ubicación aproximada" de Android) no se usa para guiar.
        var precision = ubicacion.Accuracy ?? double.MaxValue;
        GpsLabel.IsVisible = precision > PrecisionMinima;
        GpsLabel.Text = precision > 500
            ? "Ubicación aproximada: activa la «ubicación precisa» para esta app"
            : $"Señal GPS débil (± {precision:0} m)";
        if (precision > PrecisionMinima) return;

        ProcesarPosicion(ubicacion.Latitude, ubicacion.Longitude, ubicacion.Course, ubicacion.Speed);
    }

    // ---- Ayudas para dibujar ----

    private void EncuadrarRuta()
    {
        if (_ruta == null) return;

        // Rectángulo que contiene toda la ruta y las entregas, con margen (más por arriba y abajo, por los paneles)
        var puntos = _ruta.Puntos.Select(p => APunto(p[0], p[1]))
            .Concat(_ruta.Entregas.Select(e => APunto(e.Lat, e.Lon))).ToList();
        if (puntos.Count == 0) return;
        var caja = new MRect(puntos.Min(p => p.X), puntos.Min(p => p.Y), puntos.Max(p => p.X), puntos.Max(p => p.Y));
        Mapa.Map.Navigator.ZoomToBox(caja.Grow(caja.Width * 0.2, caja.Height * 0.6), MBoxFit.Fit);
    }

    // Los mapas web no usan latitud/longitud directamente, sino metros ("SphericalMercator").
    private static MPoint APunto(double lat, double lon)
    {
        var (x, y) = SphericalMercator.FromLonLat(lon, lat);
        return new MPoint(x, y);
    }

    private static GeometryFeature Linea(MPoint[] puntos, bool punteada = false)
    {
        var linea = new GeometryFeature(new LineString(puntos.Select(p => new Coordinate(p.X, p.Y)).ToArray()));
        var lapiz = new Pen(Marca, 6) { PenStrokeCap = PenStrokeCap.Round, StrokeJoin = StrokeJoin.Round };
        if (punteada)
        {
            // Puntos redondos: trazo casi nulo + hueco (los números se multiplican por el grosor)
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

    // La furgoneta: flecha que apunta hacia donde va (rumbo en grados, 0 = norte)
    private static PointFeature MarcadorFurgoneta(MPoint punto, double rumbo)
    {
        var marcador = new PointFeature(punto);
        marcador.Styles.Add(new ImageStyle
        {
            Image = "svg-content://" + SvgFlecha,
            SymbolRotation = rumbo,
            RotateWithMap = true // Que siga apuntando a la calle aunque el mapa gire
        });
        return marcador;
    }

    // Respuesta de error de la API (formato estándar "ProblemDetails")
    private record Problema(string? Detail);

    // Destino: círculo blanco con borde verde de marca
    private const string SvgPunto =
        "<svg xmlns='http://www.w3.org/2000/svg' width='24' height='24' viewBox='0 0 24 24'>" +
        "<circle cx='12' cy='12' r='8' fill='#FFFFFF' stroke='#0F3D2E' stroke-width='4'/></svg>";

    // Pedido entregado: círculo lima con un check verde de marca
    private const string SvgEntregado =
        "<svg xmlns='http://www.w3.org/2000/svg' width='30' height='30' viewBox='0 0 30 30'>" +
        "<circle cx='15' cy='15' r='14' fill='#FFFFFF'/>" +
        "<circle cx='15' cy='15' r='11' fill='#C8F04B'/>" +
        "<polyline points='9.5,15.5 13.5,19.5 20.5,11' fill='none' stroke='#0F3D2E' stroke-width='3' stroke-linecap='round' stroke-linejoin='round'/></svg>";

    // Furgoneta navegando: círculo verde de marca con borde blanco y una flecha lima hacia arriba
    private const string SvgFlecha =
        "<svg xmlns='http://www.w3.org/2000/svg' width='52' height='52' viewBox='0 0 52 52'>" +
        "<circle cx='26' cy='26' r='25' fill='#FFFFFF'/>" +
        "<circle cx='26' cy='26' r='21' fill='#0F3D2E'/>" +
        "<polygon points='26,12 37,37 26,31 15,37' fill='#C8F04B'/></svg>";
}
