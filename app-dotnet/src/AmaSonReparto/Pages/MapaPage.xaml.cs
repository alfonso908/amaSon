using System.Net;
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

public partial class MapaPage : ContentPage, IQueryAttributable
{
    // Colores del diseño amaSón (los mismos que Resources/Styles/Colors.xaml)
    private static readonly Color Marca = Color.FromString("#0F3D2E");
    private static readonly Color TextoSuave = Color.FromString("#5F6F68");

    // Simulador: cada cuánto se mueve la furgoneta y cuántos metros avanza cada vez.
    // (Va más rápido que un coche de verdad para poder ver la ruta entera en un minuto)
    private static readonly TimeSpan PasoSimulacion = TimeSpan.FromMilliseconds(250);
    private const double MetrosPorPasoSimulacion = 15;

    // Botón "Desviar" del simulador: cuánto se aparta de la ruta y a qué ritmo, para probar el aviso del administrador
    private const double MetrosDesvioSimulado = 800;
    private const double MetrosPorPasoDesvio = 30;

    // GPS: lecturas con un error mayor que este (en metros) no se usan para guiar
    private const double PrecisionMinima = 30;

    // Tiempo mínimo entre dos recálculos de ruta (para no gastar el cupo de OpenRouteService)
    private static readonly TimeSpan EsperaEntreRecalculos = TimeSpan.FromSeconds(30);

    // Cada cuánto se manda la posición de la furgoneta a la API (para el mapa del administrador)
    private static readonly TimeSpan EsperaEntreEnvios = TimeSpan.FromSeconds(5);

    private static readonly Random _azar = new();
    private readonly SemaphoreSlim _inicioGps = new(1);
    private readonly IDispatcherTimer _temporizador;

    private RutaDto? _ruta;
    private CancellationTokenSource? _pantalla;
    private int? _paqueteSeleccionado;
    private int? _paqueteActual;
    private (double Latitud, double Longitud)? _posicionGps;
    private CoordenadaDto? _origenTrasEntrega;
    private bool _cargando;
    private Navegacion? _navegacion;
    private MemoryLayer? _capaPlan;
    private MemoryLayer? _capaRuta;        // Línea de la ruta y destino
    private MemoryLayer? _capaFurgoneta;   // Capa solo para el marcador que se mueve
    private MemoryLayer? _capaEntregas;
    private enum EstadoSimulacion { Inactiva, EnMarcha, Pausada, Finalizada }

    private EstadoSimulacion _simulacion;
    private bool Simulando => _simulacion == EstadoSimulacion.EnMarcha;
    private EstadoNavegacion? _posicionSimulada;
    private string? _correoSimulacion;
    private double _metrosSimulados;
    private bool _desviando;
    private double _metrosDesvio;
    private bool _gpsActivo;
    private bool _siguiendo;               // La cámara sigue a la furgoneta y gira con ella
    private DateTime _ultimoCalculo = DateTime.MinValue;
    private DateTime _ultimoEnvio = DateTime.MinValue;

    public MapaPage()
    {
        InitializeComponent();
        _temporizador = Dispatcher.CreateTimer();
        _temporizador.Interval = PasoSimulacion;
        _temporizador.Tick += OnPasoSimulacion;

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

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("paquete", out var paquete) && paquete is int id)
            _paqueteSeleccionado = id;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _pantalla = new CancellationTokenSource();
        _posicionGps = null;
        var origen = _origenTrasEntrega;
        _origenTrasEntrega = null;
        if (_posicionSimulada is null || origen is not null || _correoSimulacion != Preferences.Get("email", "")
            || (_paqueteSeleccionado is int elegido && elegido != _paqueteActual))
        {
            _paqueteActual = _paqueteSeleccionado;
            LimpiarRuta();
        }
        _paqueteSeleccionado = null;
        await CargarRutaAsync(origen?.Latitud, origen?.Longitud);
    }

    protected override void OnDisappearing()
    {
        _pantalla?.Cancel();
        _pantalla?.Dispose();
        _pantalla = null;
        _cargando = false;
        PausarSimulacion();
        PararGps();
        Seguir(false);
        base.OnDisappearing();
    }

    private async void OnReintentarClicked(object? sender, EventArgs e) =>
        await CargarRutaAsync(_posicionGps?.Latitud, _posicionGps?.Longitud);

    // Los recálculos cambian el origen GPS y conservan el paquete en navegación.
    private async Task CargarRutaAsync(double? lat = null, double? lon = null)
    {
        var pantalla = _pantalla;
        if (pantalla is null || _cargando)
            return;

        var token = pantalla.Token;
        _cargando = true;
        _ultimoCalculo = DateTime.UtcNow;
        MostrarReintento(false);
        if (lat is null)
            MostrarAviso("Cargando ruta…", "");

        try
        {
            var ruta = await RutaRepartoClient.ObtenerTrayectoAsync(_paqueteActual, lat, lon, token);
            token.ThrowIfCancellationRequested();
            if (ruta is null)
            {
                LimpiarRuta();
                MostrarAviso("Sin ruta", "No tienes una ruta asignada.");
                return;
            }

            if (lat.HasValue && ruta.Aviso is not null && _navegacion is not null)
            {
                MostrarAviso("No se pudo recalcular", ruta.Aviso);
                MostrarReintento(true);
                return;
            }

            var conservarSimulacion = _posicionSimulada is not null && _ruta is { } anterior
                && anterior.IdPaquete == ruta.IdPaquete && anterior.Matricula == ruta.Matricula
                && anterior.Puntos.Count == ruta.Puntos.Count
                && anterior.Puntos.Zip(ruta.Puntos).All(p => p.First.SequenceEqual(p.Second));
            _ruta = ruta;
            _paqueteActual = ruta.IdPaquete ?? _paqueteActual;
            FurgonetaLabel.Text = $"Furgoneta {ruta.Matricula}";
            DestinoLabel.Text = ruta.IdPaquete is null ? "" : $"Parada {ruta.NumeroParada}/{ruta.TotalParadas} · {ruta.DireccionDestino}";
            RestanteLabel.Text = "";
            DibujarRuta();
            EntregarButton.IsVisible = ruta.PermiteConfirmar && ruta.IdPaquete.HasValue
                && (ruta.PuntoDestino is not null || _posicionGps.HasValue);

            if (ruta.Puntos.Count < 2)
            {
                _navegacion = null;
                RestablecerSimulacion();
                if (ruta.TotalParadas == 0 && ruta.EntregasHechas.Count > 0)
                    MostrarRutaTerminada(ruta.EntregasHechas.Count);
                else
                    MostrarAviso("Sin trayecto", ruta.Aviso ?? "No se ha podido calcular la ruta.");
                MostrarReintento(ruta.TotalParadas > 0);
                EncuadrarRuta();
                return;
            }

            if (conservarSimulacion && _posicionSimulada is { } guardada)
            {
                EncuadrarRuta();
                DibujarPosicion(guardada);
                return;
            }

            _navegacion = new Navegacion(ruta);
            RestablecerSimulacion();

            if (lat != null && lon != null)
            {
                ProcesarPosicion(lat.Value, lon.Value); // Seguir desde donde está
                if (!_siguiendo)
                    EncuadrarRuta();
            }
            else
            {
                EncuadrarRuta();
                var inicio = ruta.Puntos[0];
                ProcesarPosicion(inicio[0], inicio[1]);
                // Permite que la primera posición fiable recalcule el trayecto desde la calle.
                _ultimoCalculo = DateTime.MinValue;
            }
        }
        catch (HttpRequestException error) when (!token.IsCancellationRequested && error.StatusCode == HttpStatusCode.Unauthorized)
        {
            LimpiarRuta();
            await Shell.Current.GoToAsync("//login");
        }
        catch (Exception error)
        {
            if (!token.IsCancellationRequested)
            {
                if (error is HttpRequestException { StatusCode: HttpStatusCode.NotFound })
                {
                    PararGps();
                    LimpiarRuta();
                    Seguir(false);
                    _paqueteActual = null;
                }
                MostrarAviso("Sin ruta", RutaRepartoClient.MensajeError(error));
                MostrarReintento(true);
            }
        }
        finally
        {
            if (_pantalla == pantalla)
                _cargando = false;
        }

        if (!token.IsCancellationRequested)
            await IniciarGpsAsync(token);
    }

    private void LimpiarRuta()
    {
        _ruta = null;
        _navegacion = null;
        RestablecerSimulacion();
        EntregarButton.IsVisible = false;
        EntregarButton.IsEnabled = true;
        FurgonetaLabel.Text = "";
        DestinoLabel.Text = "";
        RestanteLabel.Text = "";
        GpsLabel.IsVisible = false;
        QuitarCapas();
    }

    private void QuitarCapas()
    {
        if (_capaPlan != null) Mapa.Map.Layers.Remove(_capaPlan);
        if (_capaRuta != null) Mapa.Map.Layers.Remove(_capaRuta);
        if (_capaFurgoneta != null) Mapa.Map.Layers.Remove(_capaFurgoneta);
        if (_capaEntregas != null) Mapa.Map.Layers.Remove(_capaEntregas);
        _capaPlan = _capaRuta = _capaFurgoneta = _capaEntregas = null;
        Mapa.Map.RefreshGraphics();
    }

    // El recorrido completo queda debajo del tramo activo en la vista general.
    private void DibujarRuta()
    {
        QuitarCapas();
        if (_ruta?.Plan is { Trazado.Count: >= 2 } plan)
        {
            _capaPlan = new MemoryLayer("Recorrido planificado")
            {
                Style = null,
                Enabled = !_siguiendo,
                Features = [Linea(plan.Trazado.Select(p => APunto(p.Latitud, p.Longitud)).ToArray(), tenue: true)]
            };
            Mapa.Map.Layers.Add(_capaPlan);
        }

        if (_ruta is not { } ruta)
            return;

        if (ruta.EntregasHechas.Count > 0)
        {
            _capaEntregas = new MemoryLayer("Entregas confirmadas")
            {
                Style = null,
                Features = ruta.EntregasHechas.Select(entrega => (IFeature)Marcador(
                    APunto(entrega.Lat, entrega.Lon), SvgEntregado, entrega.CodigoPedido,
                    $"Entregado · {entrega.Hora.ToLocalTime():HH:mm}")).ToArray()
            };
            Mapa.Map.Layers.Add(_capaEntregas);
        }

        if (ruta.Puntos.Count < 2)
            return;

        var puntos = ruta.Puntos.Select(p => APunto(p[0], p[1])).ToArray();
        var destino = ruta.PuntoDestino is { } portal ? APunto(portal.Latitud, portal.Longitud) : puntos[^1];
        var elementos = new List<IFeature>
        {
            Linea(puntos),
            Marcador(destino, SvgPunto, ruta.Destino, ruta.DireccionDestino)
        };
        if (!destino.Equals(puntos[^1]))
            elementos.Insert(1, Linea([puntos[^1], destino], punteada: true));

        _capaRuta = new MemoryLayer("Ruta")
        {
            Style = null, // Cada elemento lleva su propio estilo
            Features = elementos
        };
        Mapa.Map.Layers.Add(_capaRuta);

        // La furgoneta va en otra capa, añadida después para que se dibuje encima de la ruta
        _capaFurgoneta = new MemoryLayer("Furgoneta") { Style = null };
        Mapa.Map.Layers.Add(_capaFurgoneta);
    }

    private void MostrarRutaTerminada(int entregas)
    {
        PanelIndicacion.BackgroundColor = Microsoft.Maui.Graphics.Color.FromArgb("#0F3D2E");
        FlechaLabel.Text = "✓";
        SalidaLabel.IsVisible = LuegoLabel.IsVisible = false;
        DistanciaManiobraLabel.Text = "Ruta terminada";
        InstruccionLabel.Text = entregas == 1 ? "1 paquete entregado" : $"{entregas} paquetes entregados";
        RestanteLabel.Text = "Sin entregas pendientes";
    }

    private async void OnEntregarClicked(object? sender, EventArgs e)
    {
        if (_ruta is not { PermiteConfirmar: true, IdPaquete: int id } ruta)
            return;

        var posicion = _posicionGps is { } gps ? new CoordenadaDto(gps.Latitud, gps.Longitud) : ruta.PuntoDestino;
        if (posicion is null)
            return;

        EntregarButton.IsEnabled = false;
        PausarSimulacion();
        _paqueteSeleccionado = id;
        _origenTrasEntrega = posicion;
        var pagina = new EntregaPage(ruta, async entrega =>
        {
            entrega.Lat = posicion.Latitud;
            entrega.Lon = posicion.Longitud;
            var error = await RutaRepartoClient.ConfirmarEntregaAsync(entrega);
            if (error is null)
                _paqueteSeleccionado = null;

            return error;
        });
        await Navigation.PushModalAsync(pagina);
    }

    // 3. Cada vez que llega una posición (GPS o simulador): ajustarla a la carretera,
    //    mover la furgoneta, girar el mapa y actualizar las indicaciones.
    private void ProcesarPosicion(double lat, double lon, double? rumbo = null, double? velocidad = null)
    {
        if (_navegacion == null || _capaFurgoneta == null) return;

        var estado = _navegacion.Actualizar(lat, lon, rumbo, velocidad);
        if (Simulando)
            _posicionSimulada = estado;
        DibujarPosicion(estado);
        EnviarPosicion(estado);

        // Se ha salido de la ruta (o va en sentido contrario): pedir una ruta nueva desde donde está
        if (estado.HayQueRecalcular && _simulacion == EstadoSimulacion.Inactiva
            && DateTime.UtcNow - _ultimoCalculo > EsperaEntreRecalculos)
            _ = CargarRutaAsync(lat, lon);
    }

    private void DibujarPosicion(EstadoNavegacion estado)
    {
        if (_capaFurgoneta is null) return;

        var punto = APunto(estado.Lat, estado.Lon);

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
    }

    // El administrador ve la furgoneta moverse en su mapa. No se manda la primera posición
    // (el inicio de la ruta, antes de tener GPS) para no enseñar una furgoneta donde no está.
    private void EnviarPosicion(EstadoNavegacion estado)
    {
        if ((!Simulando && (!_gpsActivo || _simulacion != EstadoSimulacion.Inactiva))
            || DateTime.UtcNow - _ultimoEnvio < EsperaEntreEnvios)
            return;

        _ultimoEnvio = DateTime.UtcNow;
        _ = RutaRepartoClient.EnviarPosicionAsync(estado.Lat, estado.Lon, Simulando);
    }

    private void MostrarIndicacion(EstadoNavegacion estado)
    {
        DestinoLabel.Text = $"Parada {_ruta!.NumeroParada}/{_ruta.TotalParadas} · {_ruta.DireccionDestino}"
            + (_ruta.DestinoExacto ? "" : " (aprox.)");

        if (estado.FueraDeRuta)
        {
            MostrarAviso("Fuera de la ruta", estado.HayQueRecalcular && _simulacion == EstadoSimulacion.Inactiva
                ? "Recalculando la ruta..." : "Vuelva a la ruta");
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
            RestanteLabel.Text = _ruta.PermiteConfirmar
                ? _ruta.TipoEntrega == TipoEntrega.Cliente ? "QR del paquete, DNI y firma" : "QR del paquete y del punto"
                : "Entrega";
            return;
        }

        FlechaLabel.Text = Navegacion.Flecha(estado.Maniobra?.Tipo);
        DistanciaManiobraLabel.Text = Navegacion.FormatearDistancia(estado.MetrosHastaManiobra);
        InstruccionLabel.Text = estado.Maniobra?.Tipo == TipoPaso.Llegada
            ? "Llegada al destino"
            : estado.Maniobra?.Instruccion ?? "Continúe hasta el destino";

        // Rotondas: qué salida tomar, debajo de la flecha
        SalidaLabel.Text = Navegacion.TextoSalida(estado.Maniobra);
        SalidaLabel.IsVisible = SalidaLabel.Text != "";

        // "Luego": la indicación de después, si está cerca (como hace Google Maps)
        LuegoLabel.IsVisible = estado.Luego != null && estado.MetrosHastaManiobra < 300;
        LuegoLabel.Text = estado.Luego switch
        {
            { Tipo: TipoPaso.Llegada } => "Luego ⚑ Llegada al destino",
            { } paso => $"Luego {Navegacion.Flecha(paso.Tipo)} {paso.Instruccion}",
            _ => ""
        };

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

    private void MostrarReintento(bool mostrar)
    {
        ReintentarButton.IsVisible = ReintentarButton.IsEnabled = mostrar;
        ActualizarControlesSimulacion();
    }

    // Seguir a la furgoneta (navegando) o ver la ruta entera con el norte arriba
    private void Seguir(bool seguir)
    {
        _siguiendo = seguir;
        if (_capaPlan is not null)
            _capaPlan.Enabled = !seguir;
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
        if (_navegacion is null || _cargando || _simulacion == EstadoSimulacion.Finalizada)
            return;

        if (Simulando)
        {
            PausarSimulacion();
            return;
        }

        if (_simulacion == EstadoSimulacion.Inactiva)
            ReiniciarSimulacion();
        else
            IniciarSimulacion();
    }

    private void OnReiniciarClicked(object? sender, EventArgs e) => ReiniciarSimulacion();

    private void ReiniciarSimulacion()
    {
        if (_ruta is null || _navegacion is null || _cargando)
            return;

        RestablecerSimulacion();
        _navegacion = new Navegacion(_ruta);
        _correoSimulacion = Preferences.Get("email", "");
        IniciarSimulacion();
        var (lat, lon, rumbo) = _navegacion.PuntoA(0);
        ProcesarPosicion(lat, lon, rumbo);
    }

    private void IniciarSimulacion()
    {
        _simulacion = EstadoSimulacion.EnMarcha;
        GpsLabel.IsVisible = false;
        ActualizarControlesSimulacion();
        Seguir(true);
        if (_posicionSimulada is { } guardada)
            DibujarPosicion(guardada);
        _temporizador.Start();
    }

    // Aparta la furgoneta de la ruta y la deja allí; al tocarlo otra vez, vuelve y sigue
    private void OnDesviarClicked(object? sender, EventArgs e)
    {
        _desviando = !_desviando;
        DesviarButton.Text = _desviando ? "Volver a la ruta" : "Desviar";
    }

    private void OnPasoSimulacion(object? sender, EventArgs e)
    {
        if (_navegacion is null || !Simulando)
            return;

        _metrosDesvio = Math.Clamp(
            _metrosDesvio + (_desviando ? MetrosPorPasoDesvio : -MetrosPorPasoDesvio), 0, MetrosDesvioSimulado);
        var desviada = _metrosDesvio > 0;
        if (!desviada)   // Fuera de la ruta no avanza por ella
            _metrosSimulados = Math.Min(_metrosSimulados + MetrosPorPasoSimulacion, _navegacion.LongitudTotal);
        var (lat, lon, rumbo) = _navegacion.PuntoA(_metrosSimulados);

        if (desviada)
        {
            // Hacia la derecha del sentido de la marcha
            var angulo = (rumbo + 90) * Math.PI / 180;
            lat += _metrosDesvio * Math.Cos(angulo) / 110540;
            lon += _metrosDesvio * Math.Sin(angulo) / (111320 * Math.Cos(lat * Math.PI / 180));
        }

        // Error de GPS de hasta ±6 m (1 metro ≈ 0,000009 grados)
        lat += (_azar.NextDouble() - 0.5) * 12 * 0.000009;
        lon += (_azar.NextDouble() - 0.5) * 12 * 0.000012;
        var velocidad = MetrosPorPasoSimulacion / PasoSimulacion.TotalSeconds;
        if (desviada)
        {
            ProcesarPosicion(lat, lon);
            return;
        }
        ProcesarPosicion(lat, lon, rumbo + (_azar.NextDouble() - 0.5) * 10, velocidad);

        if (_metrosSimulados >= _navegacion.LongitudTotal)
            DetenerTemporizador(EstadoSimulacion.Finalizada);
    }

    private void PausarSimulacion()
    {
        if (Simulando)
            DetenerTemporizador(EstadoSimulacion.Pausada);
    }

    private void RestablecerSimulacion()
    {
        _metrosSimulados = 0;
        _posicionSimulada = null;
        _correoSimulacion = null;
        _desviando = false;
        _metrosDesvio = 0;
        DesviarButton.Text = "Desviar";
        DetenerTemporizador(EstadoSimulacion.Inactiva);
    }

    private void DetenerTemporizador(EstadoSimulacion estado)
    {
        _temporizador.Stop();
        _simulacion = estado;
        ActualizarControlesSimulacion();
    }

    private void ActualizarControlesSimulacion()
    {
        var disponible = _navegacion is not null && !ReintentarButton.IsVisible;
        SimularButton.IsVisible = disponible && _simulacion != EstadoSimulacion.Finalizada;
        SimularButton.IsEnabled = disponible;
        SimularButton.Text = _simulacion switch
        {
            EstadoSimulacion.EnMarcha => "Pausar",
            EstadoSimulacion.Pausada => "Reanudar",
            _ => "Simular"
        };
        ReiniciarButton.IsVisible = disponible && _simulacion != EstadoSimulacion.Inactiva;
        DesviarButton.IsVisible = disponible && Simulando;
    }

    // ---- GPS: en el móvil, la posición real del repartidor cada segundo ----

    private async Task IniciarGpsAsync(CancellationToken token)
    {
        // En Windows (solo para probar) no hay GPS: se usa el botón Simular
        if (DeviceInfo.Platform != DevicePlatform.Android || _gpsActivo || _navegacion == null
            || _simulacion != EstadoSimulacion.Inactiva) return;

        try
        {
            await _inicioGps.WaitAsync(token);
            try
            {
                if (_gpsActivo)
                    return;

                var permiso = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
                token.ThrowIfCancellationRequested();
                if (permiso != PermissionStatus.Granted)
                {
                    GpsLabel.Text = "Sin permiso de ubicación: actívalo en los ajustes de la app";
                    GpsLabel.IsVisible = true;
                    return;
                }

                Geolocation.LocationChanged += OnUbicacionCambiada;
                _gpsActivo = await Geolocation.StartListeningForegroundAsync(
                    new GeolocationListeningRequest(GeolocationAccuracy.Best, TimeSpan.FromSeconds(1)));
                if (token.IsCancellationRequested)
                    PararGps();
                else if (_gpsActivo && _simulacion == EstadoSimulacion.Inactiva)
                    Seguir(true);
            }
            finally
            {
                if (!_gpsActivo)
                    Geolocation.LocationChanged -= OnUbicacionCambiada;
                _inicioGps.Release();
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception error) when (error is FeatureNotEnabledException or FeatureNotSupportedException or PermissionException)
        {
            if (!token.IsCancellationRequested)
            {
                GpsLabel.Text = error is FeatureNotEnabledException
                    ? "El GPS está apagado: actívalo para seguir la ruta"
                    : "No se puede utilizar el GPS en este dispositivo";
                GpsLabel.IsVisible = true;
            }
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
        if (_simulacion != EstadoSimulacion.Inactiva || !_gpsActivo || _pantalla is null) return;

        // Precisión: cuántos metros puede estar equivocado el GPS.
        // Si es mala (por ejemplo, con la "ubicación aproximada" de Android) no se usa para guiar.
        var precision = ubicacion.Accuracy ?? double.MaxValue;
        GpsLabel.IsVisible = precision > PrecisionMinima;
        GpsLabel.Text = precision > 500
            ? "Ubicación aproximada: activa la «ubicación precisa» para esta app"
            : $"Señal GPS débil (± {precision:0} m)";
        if (precision > PrecisionMinima) return;

        _posicionGps = (ubicacion.Latitude, ubicacion.Longitude);
        ProcesarPosicion(ubicacion.Latitude, ubicacion.Longitude, ubicacion.Course, ubicacion.Speed);
    }

    // ---- Ayudas para dibujar ----

    private void EncuadrarRuta()
    {
        if (_ruta == null || Mapa.Width <= 0 || Mapa.Height <= 0) return;

        // Rectángulo que contiene toda la ruta, con margen (más por arriba y abajo, por los paneles)
        var puntos = _ruta.Puntos.Select(p => APunto(p[0], p[1])).ToList();
        puntos.AddRange(_ruta.EntregasHechas.Select(entrega => APunto(entrega.Lat, entrega.Lon)));
        if (_ruta.PuntoDestino is { } destino)
            puntos.Add(APunto(destino.Latitud, destino.Longitud));
        if (!_siguiendo && _ruta.Plan is { } plan)
            puntos.AddRange(plan.Trazado.Select(p => APunto(p.Latitud, p.Longitud)));

        if (puntos.Count == 0) return;

        var caja = new MRect(puntos.Min(p => p.X), puntos.Min(p => p.Y), puntos.Max(p => p.X), puntos.Max(p => p.Y));
        Mapa.Map.Navigator.ZoomToBox(caja.Grow(Math.Max(caja.Width * 0.2, 100), Math.Max(caja.Height * 0.6, 100)), MBoxFit.Fit);
    }

    // Los mapas web no usan latitud/longitud directamente, sino metros ("SphericalMercator").
    private static MPoint APunto(double lat, double lon)
    {
        var (x, y) = SphericalMercator.FromLonLat(lon, lat);
        return new MPoint(x, y);
    }

    internal static GeometryFeature Linea(MPoint[] puntos, bool tenue = false, bool punteada = false)
    {
        var linea = new GeometryFeature(new LineString(puntos.Select(p => new Coordinate(p.X, p.Y)).ToArray()));
        var lapiz = new Pen(tenue ? Color.FromString("#9BAC9F") : Marca, tenue ? 4 : 6)
            { PenStrokeCap = PenStrokeCap.Round, StrokeJoin = StrokeJoin.Round };
        if (punteada)
        {
            lapiz.PenStyle = PenStyle.UserDefined;
            lapiz.DashArray = [0.1f, 2.2f];
        }
        // Outline = null: sin el borde gris que Mapsui pone a las líneas por defecto
        linea.Styles.Add(new VectorStyle { Line = lapiz, Outline = null });
        return linea;
    }

    internal static PointFeature Marcador(MPoint punto, string svg, string? titulo = null, string? subtitulo = null)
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

    // Destino: círculo blanco con borde verde de marca
    internal const string SvgPunto =
        "<svg xmlns='http://www.w3.org/2000/svg' width='24' height='24' viewBox='0 0 24 24'>" +
        "<circle cx='12' cy='12' r='8' fill='#FFFFFF' stroke='#0F3D2E' stroke-width='4'/></svg>";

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
