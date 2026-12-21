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

    private static readonly TimeSpan PasoSimulacion = TimeSpan.FromMilliseconds(50);
    private readonly System.Diagnostics.Stopwatch _paso = new();
    private readonly System.Diagnostics.Stopwatch _envioDemo = new();
    private Simulacion _demo = new();
    private readonly EnvioPosiciones _envios = new(RutaRepartoClient.EnviarPosicionAsync);

    // GPS: lecturas con un error mayor que este (en metros) no se usan para guiar
    private DateTimeOffset _ultimaLectura;
    private EstadoNavegacion? _ultimaVista;
    private readonly IDispatcherTimer _vigilarGps;
    private readonly IDispatcherTimer _relojTema;
    private readonly Mapsui.Tiling.Layers.TileLayer _callejero;
    private bool? _noche;
    private bool _abriendoEntrega;

    // PRUEBAS: se puede entregar sin GPS. Si no hay una posición precisa, la entrega se marca en el destino
    // del paquete. Ponlo a false para volver a exigir la ubicación del repartidor.
    private const bool EntregaSinUbicacion = true;
    private bool GpsReciente => _posicionGps.HasValue && CalidadGps.Reciente(_ultimaLectura, DateTimeOffset.UtcNow);
    private bool _finalizandoRuta;
    private CoordenadaDto? GpsParaCierre => _simulacion == EstadoSimulacion.Inactiva && GpsReciente && _posicionGps is { } gps
        ? new(gps.Latitud, gps.Longitud) : null;

    // Tiempo mínimo entre dos recálculos de ruta (para no gastar el cupo de OpenRouteService)
    private static readonly TimeSpan EsperaEntreRecalculos = Navegacion.EsperaEntreRecalculos;

    // Cada cuánto se manda la posición de la furgoneta a la API (para el mapa del administrador)
    private static readonly TimeSpan EnReposo = TimeSpan.FromSeconds(5);

    private readonly SemaphoreSlim _inicioGps = new(1);
    private readonly IDispatcherTimer _temporizador;

    private RutaDto? _ruta;
    private CancellationTokenSource? _pantalla;
    private int? _paqueteSeleccionado;
    private int? _paqueteActual;
    private (double Latitud, double Longitud)? _posicionGps;
    private CoordenadaDto? _origenTrasEntrega;
    private EntregaPage? _entregaSimulada;  // Entrega abierta desde el simulador: usa la posición simulada
    private bool _seguirSimulando;          // Al cargar la siguiente parada, seguir con el simulador desde la anterior
    private bool _cargando;
    private Navegacion? _navegacion;
    private MPoint[] _trazado = [];
    private IFeature[] _destino = [];
    private MemoryLayer? _capaPlan;
    private MemoryLayer? _capaRuta;        // Línea de la ruta y destino
    private MemoryLayer? _capaFurgoneta;   // Capa solo para el marcador que se mueve
    private MemoryLayer? _capaEntregas;
    private enum EstadoSimulacion { Inactiva, EnMarcha, Pausada, Finalizada }

    private EstadoSimulacion _simulacion;
    private bool Simulando => _simulacion == EstadoSimulacion.EnMarcha;
    private EstadoNavegacion? _posicionSimulada;
    private string? _correoSimulacion;
    private bool _gpsActivo;
    private bool _manteniendoPantalla;

    private void ActualizarPantalla()
    {
        var activa = _pantalla != null && (_gpsActivo || Simulando) && _ultimaVista?.HaLlegado != true;
        if (activa && !DeviceDisplay.Current.KeepScreenOn)
        {
            DeviceDisplay.Current.KeepScreenOn = true;
            _manteniendoPantalla = true;
        }
        else if (!activa && _manteniendoPantalla)
        {
            DeviceDisplay.Current.KeepScreenOn = false;
            _manteniendoPantalla = false;
        }
    }
    private bool _avisado;                 // Ya se han enseñado los paneles por el desvío o la llegada actual
    private bool _siguiendo;               // La cámara sigue a la furgoneta y gira con ella
    private DateTime _ultimoCalculo = DateTime.MinValue;
    private (double Lat, double Lon)? _ultimoGpsEnviado;
    private readonly System.Diagnostics.Stopwatch _envioGps = new();

    public MapaPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => AccionesScroll.MaximumHeightRequest = Math.Max(120, Height * .4);
        _vigilarGps = Dispatcher.CreateTimer();
        _vigilarGps.Interval = TimeSpan.FromSeconds(5);
        _vigilarGps.Tick += (_, _) =>
        {
            if (_gpsActivo && !GpsReciente) PausarGuiaGps();
        };
        _temporizador = Dispatcher.CreateTimer();
        _temporizador.Interval = PasoSimulacion;
        _temporizador.Tick += OnPasoSimulacion;

        var mapa = Mapa.Map;

        // Mantener los nombres de las calles legibles bajo el trazado.
        mapa.BackColor = Color.FromString("#F3F6EF");
        _callejero = OpenStreetMap.CreateTileLayer("amaSon-Reparto");
        mapa.Layers.Add(_callejero);
        _relojTema = Dispatcher.CreateTimer();
        _relojTema.Interval = TimeSpan.FromMinutes(1);
        _relojTema.Tick += (_, _) => AplicarTema();

        // Permitir girar el mapa (para ponerlo en el sentido de la marcha, como un navegador)
        mapa.Navigator.RotationLock = false;

        // Encuadrar la ruta cuando el mapa ya sabe su tamaño (antes, la orden se pierde)
        // y otra vez si cambia de tamaño (en Windows la ventana se coloca un poco después).
        mapa.ViewportInitialized += (_, _) => EncuadrarRuta();
        Mapa.SizeChanged += (_, _) =>
        {
            if (Mapa.Width <= 0 || Mapa.Height <= 0) return;
            if (!_siguiendo) EncuadrarRuta();
            else if (_ultimaVista is { } vista) Enfocar(vista);
        };
    }

    // Esconde los paneles para ver solo el mapa, o los vuelve a enseñar
    private void OnSoloMapaClicked(object? sender, EventArgs e) => MostrarPaneles(!Ficha.IsVisible);

    private void MostrarPaneles(bool mostrar)
    {
        PanelIndicacion.IsVisible = Ficha.IsVisible = mostrar;
        SoloMapaButton.Text = mostrar ? "Solo mapa" : "Mostrar paneles";
    }

    // Día, noche o automático se elige en Mi cuenta
    private void AplicarTema()
    {
        var noche = Navegacion.EsNoche(Preferences.Get("mapa.tema", 0), DateTime.Now.Hour);
        if (_noche == noche) return;
        _noche = noche;
        var recursos = Application.Current!.Resources;
        Microsoft.Maui.Graphics.Color Tinta(string clave) => (Microsoft.Maui.Graphics.Color)recursos[clave];
        Ficha.BackgroundColor = noche ? Microsoft.Maui.Graphics.Color.FromArgb("#0B261F") : Tinta("Base");
        DestinoLabel.TextColor = noche ? Tinta("FondoSuave") : Tinta("Texto");
        RestanteLabel.TextColor = noche ? Tinta("Boton") : Tinta("Marca");
        FurgonetaLabel.TextColor = noche ? Tinta("FondoSuave") : Tinta("TextoSuave");
        RedLabel.TextColor = GpsLabel.TextColor = noche ? Tinta("Aviso") : Tinta("Error");
        foreach (var boton in new[] { NavegarButton, Camara, SoloMapaButton })
        {
            boton.BackgroundColor = noche ? Tinta("Marca") : Tinta("Base");
            boton.TextColor = noche ? Tinta("FondoSuave") : Tinta("Marca");
            boton.BorderColor = noche ? Tinta("TextoSuave") : Tinta("Marca");
        }
        Mapa.Map.BackColor = Color.FromString(noche ? "#061C17" : "#F3F6EF");
        _callejero.Opacity = noche ? .36f : .78f;
        if (_ruta != null)
        {
            DibujarRuta();
            if (_ultimaVista is { } vista && _capaFurgoneta != null) PintarVehiculo(vista);
        }
        Mapa.Map.RefreshGraphics();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("paquete", out var paquete) && paquete is int id)
            _paqueteSeleccionado = id;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        AplicarTema();
        _relojTema.Start();
        _pantalla = new CancellationTokenSource();
        Connectivity.Current.ConnectivityChanged += CambioConexion;
        ActualizarRed();
        _posicionGps = null;
        _abriendoEntrega = false;
        EntregarButton.IsEnabled = true;
        // Si se ha entregado simulando, se sigue desde ahí. Si solo se ha vuelto atrás, la simulación continúa donde estaba.
        _seguirSimulando = _entregaSimulada is { Hecha: true };
        var origen = _seguirSimulando
            || (_entregaSimulada is null && CalidadGps.Reciente(_ultimaLectura, DateTimeOffset.UtcNow)) ? _origenTrasEntrega : null;
        _entregaSimulada = null;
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
        Connectivity.Current.ConnectivityChanged -= CambioConexion;
        PanelDemo.IsVisible = false;
        _relojTema.Stop();
        _pantalla?.Cancel();
        _pantalla?.Dispose();
        _pantalla = null;
        _cargando = false;
        PausarSimulacion();
        PararGps();
        Seguir(false);
        base.OnDisappearing();
    }

    // El trayecto y sus pasos viven solo en esta pantalla. No guardar datos del cliente en disco.
    private bool _sinRed;
    private void ActualizarRed()
    {
        _sinRed = Connectivity.Current.NetworkAccess is NetworkAccess.None or NetworkAccess.ConstrainedInternet;
        RedLabel.IsVisible = _sinRed;
        RedLabel.Text = _navegacion == null ? "Sin conexión · Esperando red" :
            "Sin conexión · Guía local sin recálculo";
        ActualizarFinalizarRuta();
    }

    private void CambioConexion(object? sender, ConnectivityChangedEventArgs e) =>
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (_pantalla == null) return;
            var perdida = _sinRed;
            ActualizarRed();
            if (_simulacion != EstadoSimulacion.Inactiva) return;
            if (perdida && !_sinRed)
            {
                _ultimoCalculo = DateTime.MinValue;
                if (_navegacion == null && ReintentarButton.IsVisible)
                    _ = CargarRutaAsync();
                else if (GpsReciente && _posicionGps is { } gps && _ultimaVista is { HayQueRecalcular: true })
                    _ = CargarRutaAsync(gps.Latitud, gps.Longitud);
            }
            if (GpsReciente && _ultimaVista is { } vista && _ruta != null) MostrarIndicacion(vista);
        });

    private async void OnReintentarClicked(object? sender, EventArgs e)
    {
        // La vuelta al almacén sale de donde está ahora: sin GPS en marcha, se pide la ubicación una vez
        if (!GpsReciente && _ruta is { Vuelta: true } && DeviceInfo.Platform == DevicePlatform.Android
            && await UbicacionGpsAsync() is ({ } aqui, _))
        {
            await CargarRutaAsync(aqui.Latitud, aqui.Longitud);
            return;
        }

        await CargarRutaAsync(GpsReciente ? _posicionGps?.Latitud : null, GpsReciente ? _posicionGps?.Longitud : null);
    }

    // Los recálculos cambian el origen GPS y conservan el paquete en navegación.
    private async Task CargarRutaAsync(double? lat = null, double? lon = null)
    {
        var pantalla = _pantalla;
        if (pantalla is null || _cargando)
            return;

        ActualizarRed();
        if (_sinRed)
        {
            if (_navegacion == null)
            {
                MostrarAviso("Sin conexión", "Se necesita red para cargar el trayecto.");
                MostrarReintento(true);
            }
            return;
        }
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
                // La guía anterior sigue siendo válida si el vehículo vuelve al trazado.
                if (_ultimaVista?.FueraDeRuta == true)
                    MostrarAviso("Sin recálculo", "Se conserva el recorrido anterior.");
                return;
            }

            // Ya no queda nada en la ruta: el trayecto es la vuelta al almacén
            if (ruta.Vuelta)
                _paqueteActual = null;
            else if (ruta.IdPaquete != _paqueteActual && _paqueteActual.HasValue)
            {
                LimpiarRuta();
                _paqueteActual = null;
                MostrarAviso("Parada modificada", "Actualiza la ruta para consultar el siguiente destino.");
                MostrarReintento(true);
                return;
            }
            var conservarSimulacion = _posicionSimulada is not null && _ruta is { } anterior
                && anterior.IdPaquete == ruta.IdPaquete && anterior.Matricula == ruta.Matricula
                && anterior.Puntos.Count == ruta.Puntos.Count
                && anterior.Puntos.Zip(ruta.Puntos).All(p => p.First.SequenceEqual(p.Second));
            if (ruta.Puntos.Any(p => p is not { Length: >= 2 } || !CalidadGps.Coordenadas(p[0], p[1])))
                throw new InvalidDataException();
            Proximidad.IsVisible = false;
            if (!conservarSimulacion) _ultimaVista = null;
            _ruta = ruta;
            _paqueteActual = ruta.IdPaquete ?? _paqueteActual;
            FurgonetaLabel.Text = ruta.Vuelta ? $"{(ruta.VueltaABase ? "Vuelta a la base" : "Vuelta al almacén")} · {ruta.Matricula}"
                : ruta.EsCarga ? $"Cargar paquete · {ruta.Numero ?? ruta.CodigoPedido} · {ruta.Matricula}"
                : ruta.IdPaquete is null ? ruta.Matricula :
                $"{(ruta.IdPaquete < 0 ? "Recogida" : "Entrega")} {ruta.NumeroParada}/{ruta.TotalParadas} · {ruta.Numero ?? ruta.CodigoPedido}";
            // Con servidores antiguos se conserva la tarea individual, sin inventar totales.
            if (!ruta.EsCarga && ruta.IdPaquete != null && ruta.PaquetesParada is int paquetes && ruta.RecogidasParada is int recogidas)
            {
                var tareas = new List<string>();
                if (paquetes > 0) tareas.Add(paquetes == 1 ? "1 paquete" : $"{paquetes} paquetes");
                if (recogidas > 0) tareas.Add(recogidas == 1 ? "1 recogida" : $"{recogidas} recogidas");
                FurgonetaLabel.Text = $"Parada {ruta.NumeroParada}/{ruta.TotalParadas} · {string.Join(" · ", tareas)}";
            }
            NavegarButton.IsVisible = !string.IsNullOrWhiteSpace(ruta.DireccionDestino);
            DestinoLabel.Text = ruta.Vuelta ? ruta.DireccionDestino
                : ruta.IdPaquete is null ? "" : $"Parada {ruta.NumeroParada}/{ruta.TotalParadas} · {ruta.DireccionDestino}";
            RestanteLabel.Text = "";
            DibujarRuta();
            EntregarButton.IsVisible = ruta.PermiteConfirmar && ruta.IdPaquete > 0;
            CargarPaqueteButton.IsVisible = ruta.PermiteCargar;
            ActualizarFinalizarRuta();

            if (ruta.Puntos.Count < 2)
            {
                Camara.IsVisible = GpsLabel.IsVisible = false;
                PararGps();
                _navegacion = null;
                RestablecerSimulacion();
                if (ruta.Vuelta)
                {
                    MostrarRutaTerminada(ruta.EntregasHechas.Count);
                    MostrarAviso(ruta.VueltaABase ? "Vuelta a la base" : "Vuelta al almacén", ruta.Aviso ?? "No se ha podido calcular la vuelta.");
                }
                else if (ruta.TotalParadas == 0 && ruta.IdPaquete == null && (ruta.EntregasHechas.Count > 0 || ruta.Aviso == "Sin paradas pendientes."))
                    MostrarRutaTerminada(ruta.EntregasHechas.Count);
                else
                    MostrarAviso("Sin trayecto", ruta.Aviso ?? "No se ha podido calcular la ruta.");
                MostrarReintento(ruta.TotalParadas > 0 || ruta.Vuelta);
                EncuadrarRuta();
                if (ruta.Vuelta && ruta.PuntoDestino is not null)
                    await IniciarGpsAsync(token);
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
                if (GpsReciente && _posicionGps is { } actual)
                    ProcesarPosicion(actual.Latitud, actual.Longitud);
                else
                    MostrarIndicacion(_navegacion.Actualizar(lat.Value, lon.Value) with { HaLlegado = false });
                if (!_siguiendo)
                    EncuadrarRuta();
            }
            else
            {
                EncuadrarRuta();
                var inicio = ruta.Puntos[0];
                // Vista previa del recorrido. Solo las lecturas reales o el simulador mueven la flecha.
                var previa = _navegacion.Actualizar(inicio[0], inicio[1]);
                MostrarIndicacion(previa with { HaLlegado = false });
                Camara.IsVisible = false;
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
                if (_navegacion != null && lat.HasValue &&
                    error is HttpRequestException { StatusCode: null or >= HttpStatusCode.InternalServerError } or OperationCanceledException)
                {
                    ActualizarRed();
                    if (_ultimaVista?.FueraDeRuta == true)
                        MostrarAviso("Sin recálculo", "Se conserva el recorrido anterior.");
                    return;
                }
                if (error is HttpRequestException { StatusCode: HttpStatusCode.NotFound })
                {
                    PararGps();
                    LimpiarRuta();
                    Seguir(false);
                    _paqueteActual = null;
                }
                MostrarAviso(_ruta == null ? "Sin ruta" : "Sin actualizar", RutaRepartoClient.MensajeError(error));
                MostrarReintento(true);
            }
        }
        finally
        {
            if (_pantalla == pantalla)
                _cargando = false;
        }

        if (token.IsCancellationRequested || _navegacion == null) return;
        if (_seguirSimulando)
        {
            _seguirSimulando = false;
            ReiniciarSimulacion();
        }
        else
            await IniciarGpsAsync(token);
    }

    private void LimpiarRuta()
    {
        PararGps();
        Seguir(false);
        NavegarButton.IsVisible = Camara.IsVisible = false;
        Proximidad.IsVisible = false;
        _ultimaVista = null;
        _ruta = null;
        _navegacion = null;
        ActualizarRed();
        RestablecerSimulacion();
        EntregarButton.IsVisible = false;
        CargarPaqueteButton.IsVisible = false;
        EntregarButton.IsEnabled = true;
        FurgonetaLabel.Text = "";
        DestinoLabel.Text = "";
        RestanteLabel.Text = "";
        GpsLabel.IsVisible = false;
        QuitarCapas();
    }

    private void QuitarCapas()
    {
        _trazado = [];
        _destino = [];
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
                // Solo la marca, sin texto, para no tapar el mapa
                Features = ruta.EntregasHechas.Select(entrega =>
                    (IFeature)Marcador(APunto(entrega.Lat, entrega.Lon), SvgEntregado)).ToArray()
            };
            Mapa.Map.Layers.Add(_capaEntregas);
        }

        if (ruta.Puntos.Count < 2)
        {
            if (ruta.PuntoDestino is { } punto)
            {
                _capaRuta = new MemoryLayer("Destino")
                {
                    Style = null,
                    Features = [Marcador(APunto(punto.Latitud, punto.Longitud), SvgPunto, SinCodigoPostal(ruta.DireccionDestino))]
                };
                Mapa.Map.Layers.Add(_capaRuta);
            }
            return;
        }

        var puntos = ruta.Puntos.Select(p => APunto(p[0], p[1])).ToArray();
        var destino = ruta.PuntoDestino is { } portal ? APunto(portal.Latitud, portal.Longitud) : puntos[^1];
        var elementos = new List<IFeature>
        {
            Linea(puntos, noche: _noche == true),
            Marcador(destino, SvgPunto, SinCodigoPostal(ruta.DireccionDestino))
        };
        if (!destino.Equals(puntos[^1]))
            elementos.Insert(1, Linea([puntos[^1], destino], punteada: true, noche: _noche == true));

        _trazado = puntos;
        _destino = elementos.Skip(1).ToArray();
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
        InstruccionLabel.Text = entregas == 0 ? "Sin paradas pendientes" : entregas == 1 ? "1 paquete entregado" : $"{entregas} paquetes entregados";
        RestanteLabel.Text = "Sin entregas pendientes";
    }

    private void CambiarCamara(object? sender, EventArgs e)
    {
        Seguir(!_siguiendo);
        if (_siguiendo && _ultimaVista is { } vista) DibujarPosicion(vista);
    }

    // Al tocar el aviso del GPS
    private async void ReintentarGps(object? sender, EventArgs e)
    {
        if (!_cargando && !_gpsActivo && _pantalla != null)
            await IniciarGpsAsync(_pantalla.Token);
    }

    private string Direccion => (_ruta?.DireccionDestino ?? "").Replace("Recogida · ", "").Trim();

    private async void Copiar(object? sender, EventArgs e)
    {
        const string copiada = "Dirección copiada";
        // Sin acciones a la vista, la furgoneta está en marcha
        if (Direccion == "" || !AccionesParada.IsVisible || DestinoLabel.Text == copiada) return;
        try
        {
            await Clipboard.Default.SetTextAsync(Direccion);
            SemanticScreenReader.Default.Announce(copiada);
            var direccion = DestinoLabel.Text;
            DestinoLabel.Text = copiada;
            await Task.Delay(1500);
            // Si mientras tanto ha cambiado la parada, ya está puesta la nueva
            if (DestinoLabel.Text == copiada) DestinoLabel.Text = direccion;
        }
        catch (Exception) { await DisplayAlertAsync("No se pudo copiar", Direccion, "Cerrar"); }
    }

    private async void Navegar(object? sender, EventArgs e)
    {
        try
        {
            var opciones = new MapLaunchOptions { NavigationMode = NavigationMode.Driving, Name = Direccion };
            var abierto = _ruta is { DestinoExacto: true, PuntoDestino: { } p }
                ? await Microsoft.Maui.ApplicationModel.Map.Default.TryOpenAsync(new Microsoft.Maui.Devices.Sensors.Location(p.Latitud, p.Longitud), opciones)
                : await Microsoft.Maui.ApplicationModel.Map.Default.TryOpenAsync(new Placemark { Thoroughfare = Direccion }, opciones);
            if (abierto) return;
        }
        catch (Exception) { /* Puede no haber un navegador instalado. */ }
        await DisplayAlertAsync("Sin navegador disponible", "Copia la dirección y ábrela en tu aplicación de mapas.", "Cerrar");
    }

    private async void OnEntregarClicked(object? sender, EventArgs e)
    {
        if (_abriendoEntrega || _cargando ||
            _ruta is not { PermiteConfirmar: true, IdPaquete: int id } ruta || id <= 0)
            return;

        _abriendoEntrega = true;
        EntregarButton.IsEnabled = false;
        _paqueteSeleccionado = id;
        // Al cancelar se conserva la parada, nunca se toma el portal como posición GPS.
        var simulada = _simulacion != EstadoSimulacion.Inactiva ? _posicionSimulada : null;
        _origenTrasEntrega = simulada != null ? new(simulada.Lat, simulada.Lon)
            : GpsReciente && _posicionGps is { } gps ? new(gps.Latitud, gps.Longitud) : null;
        var pagina = new EntregaPage(ruta, async entrega =>
        {
            var (posicion, problema) = await UbicarEntregaAsync(ruta);
            if (posicion is null) return problema;
            entrega.Lat = posicion.Latitud;
            entrega.Lon = posicion.Longitud;
            var error = await RutaRepartoClient.ConfirmarEntregaAsync(entrega);
            if (error is null) _paqueteSeleccionado = null;
            return error;
        }, () => UbicarEntregaAsync(ruta), simulada != null); // Si el cliente no está, se sigue con el mismo paquete hacia el punto de recogida
        _entregaSimulada = simulada != null ? pagina : null;
        await Navigation.PushModalAsync(pagina);
    }

    private void ActualizarFinalizarRuta()
    {
        FinalizarButton.IsVisible = _ruta is { Vuelta: true, IdRuta: not null } ruta
            && LlegadaRuta.EnDestino(GpsParaCierre, ruta.PuntoDestino);
        FinalizarButton.IsEnabled = !_finalizandoRuta && !_sinRed;
    }

    private async void OnCargarPaqueteClicked(object? sender, EventArgs e)
    {
        if (_cargando || _ruta is not { PermiteCargar: true } ruta) return;
        var gps = GpsReciente ? _posicionGps : null;
        await Navigation.PushModalAsync(new EscanerPage($"Escanea la etiqueta de {ruta.Numero ?? ruta.CodigoPedido} al cargar el paquete.", async codigo =>
        {
            if (!CodigoPaquete.Es(codigo, ruta.CodigoPedido, ruta.Numero))
                return new("Ese código no pertenece al paquete indicado en esta parada.", Bien: false);
            var (resultado, error) = await RutaRepartoClient.EscanearAsync(codigo);
            if (resultado is null)
                return new(error ?? "No se pudo registrar la carga.", Bien: false);
            _paqueteActual = _paqueteSeleccionado = null;
            _origenTrasEntrega = gps is { } origen ? new(origen.Latitud, origen.Longitud) : null;
            return new("Paquete cargado.", AlCerrar: () => Task.CompletedTask);
        }));
    }

    private async void OnFinalizarRutaClicked(object? sender, EventArgs e)
    {
        if (_finalizandoRuta || _sinRed || !FinalizarButton.IsVisible || _ruta is not { IdRuta: int id } ruta)
            return;

        _finalizandoRuta = true;
        ActualizarFinalizarRuta();
        try
        {
            if (!await DisplayAlertAsync("Finalizar ruta", "¿Confirmas que has llegado y quieres cerrar la ruta?", "Finalizar", "Cancelar"))
                return;
            var gps = GpsParaCierre;
            if (gps is null || !LlegadaRuta.EnDestino(gps, ruta.PuntoDestino))
            {
                await DisplayAlertAsync("Ubicación no disponible", "Acércate al destino y espera a que el GPS confirme tu posición.", "Cerrar");
                return;
            }
            if (await RutaRepartoClient.FinalizarRutaAsync(id, gps) is { } problema)
            {
                await DisplayAlertAsync("No se pudo finalizar", problema, "Cerrar");
                return;
            }
            LimpiarRuta();
            await Shell.Current.GoToAsync("//inicio");
            await DisplayAlertAsync("Ruta finalizada", "La ruta se ha cerrado.", "Cerrar");
        }
        finally
        {
            _finalizandoRuta = false;
            ActualizarFinalizarRuta();
        }
    }

    // Dónde está el repartidor al entregar: la última posición si es reciente o, si no, una nueva.
    // Sin GPS y con EntregaSinUbicacion, el destino del paquete.
    private async Task<(CoordenadaDto? Posicion, string? Error)> UbicarEntregaAsync(RutaDto ruta)
    {
        var (posicion, error) = await UbicacionGpsAsync();
        if (posicion is null && EntregaSinUbicacion && DestinoDe(ruta) is { } destino)
            return (destino, null);
        return (posicion, error);
    }

    // Dónde está el paquete: el portal si se conoce o, si no, el final de la ruta
    private static CoordenadaDto? DestinoDe(RutaDto ruta) =>
        ruta.PuntoDestino ?? (ruta.Puntos is [.., var ultimo] && ultimo.Length >= 2 ? new(ultimo[0], ultimo[1]) : null);

    private async Task<(CoordenadaDto? Posicion, string? Error)> UbicacionGpsAsync()
    {
        if (_origenTrasEntrega is { } reciente
            && (_entregaSimulada != null || CalidadGps.Reciente(_ultimaLectura, DateTimeOffset.UtcNow)))
            return (reciente, null);

        try
        {
            var lectura = await Geolocation.Default.GetLocationAsync(
                new GeolocationRequest(GeolocationAccuracy.High, TimeSpan.FromSeconds(10)));
            if (lectura == null || !CalidadGps.Fiable(lectura.Latitude, lectura.Longitude,
                    lectura.Accuracy, lectura.Timestamp, DateTimeOffset.UtcNow))
                return (null, "Falta una posición GPS precisa. Comprueba la señal y vuelve a confirmar.");
            _ultimaLectura = lectura.Timestamp;
            return (_origenTrasEntrega = new(lectura.Latitude, lectura.Longitude), null);
        }
        catch (Exception)
        {
            return (null, "No se pudo obtener tu ubicación. Revisa el GPS y el permiso antes de reintentar.");
        }
    }

    // 3. Cada vez que llega una posición (GPS o simulador): ajustarla a la carretera,
    //    mover la furgoneta, girar el mapa y actualizar las indicaciones.
    private void ProcesarPosicion(double lat, double lon, double? rumbo = null, double? velocidad = null)
    {
        if (_navegacion == null || _capaFurgoneta == null) return;

        var estado = _navegacion.Actualizar(lat, lon, rumbo, velocidad);
        DibujarPosicion(estado);
        if (!_sinRed && GpsReciente) EnviarPosicion(estado);

        // Se ha salido de la ruta (o va en sentido contrario): pedir una ruta nueva desde donde está
        if (Navegacion.PuedeRecalcular(estado, _sinRed, _simulacion != EstadoSimulacion.Inactiva,
                DateTime.UtcNow - _ultimoCalculo))
            _ = CargarRutaAsync(lat, lon);
    }

    private void DibujarPosicion(EstadoNavegacion estado)
    {
        if (_capaFurgoneta is null) return;

        _capaFurgoneta.Enabled = true;
        _ultimaVista = estado;
        ActualizarPantalla();
        Camara.IsVisible = true;
        PintarVehiculo(estado);
        ActualizarProximidad(estado);
    }

    private void PintarVehiculo(EstadoNavegacion estado)
    {
        if (_capaFurgoneta == null) return;
        var punto = APunto(estado.Lat, estado.Lon);

        // Cortar en la proyección sobre la calle, sin unir desvíos al trazado.
        if (!estado.FueraDeRuta && _capaRuta != null && _trazado.Length >= 2)
        {
            var corte = estado.Tramo + 1;
            _capaRuta.Features = [
                Linea([.. _trazado.AsSpan(0, corte), punto], tenue: true),
                Linea([punto, .. _trazado.AsSpan(corte)], noche: _noche == true),
                .. _destino
            ];
        }

        // Se pone un marcador nuevo en la nueva posición. (Si solo se cambian las
        // coordenadas del antiguo, Mapsui sigue creyendo que está donde empezó y deja de dibujarlo.)
        _capaFurgoneta.Features = [MarcadorFurgoneta(punto, estado.Rumbo)];

        if (_siguiendo) Enfocar(estado);
        Mapa.Map.RefreshGraphics();
    }

    private void ActualizarProximidad(EstadoNavegacion estado)
    {
        Proximidad.IsVisible = !ReintentarButton.IsVisible && (GpsReciente || _posicionSimulada != null)
            && (Navegacion.Aproximacion(estado) || estado.HaLlegado);
        if (Proximidad.IsVisible)
        {
            var portal = estado.MetrosRestantes <= 50 ? Navegacion.Portal(SinCodigoPostal(Direccion)) : null;
            ProximidadLabel.FontSize = portal != null ? 20 : 15;
            var distancia = estado.HaLlegado ? "En destino" : $"A {Navegacion.FormatearDistancia(estado.MetrosRestantes)}";
            ProximidadLabel.Text = portal != null ? $"Portal {portal} · {distancia}" :
                estado.HaLlegado ? "En destino" : $"Destino a {Navegacion.FormatearDistancia(estado.MetrosRestantes)}";
        }
        MostrarIndicacion(estado);
    }

    // El administrador ve la furgoneta moverse en su mapa. No se manda la primera posición
    // (el inicio de la ruta, antes de tener GPS) para no enseñar una furgoneta donde no está.
    private void EnviarPosicion(EstadoNavegacion estado)
    {
        if (!_gpsActivo || _simulacion != EstadoSimulacion.Inactiva || _pantalla == null) return;
        var punto = (Math.Round(estado.Lat, 6), Math.Round(estado.Lon, 6));
        // El sensor ya limita la frecuencia. No perder lecturas por pequeñas variaciones del reloj.
        if (_ultimoGpsEnviado == punto && _envioGps.Elapsed < EnReposo) return;
        _ultimoGpsEnviado = punto;
        _envioGps.Restart();
        _ = _envios.PublicarAsync(estado.Lat, estado.Lon, false, _pantalla.Token);
    }

    private void EnviarDemo(EstadoNavegacion estado)
    {
        if (_pantalla != null && !_sinRed)
            _ = _envios.PublicarAsync(estado.Lat, estado.Lon, true, _pantalla.Token);
    }

    private void MostrarIndicacion(EstadoNavegacion estado)
    {
        DestinoLabel.Text = _ruta!.DireccionDestino
            + (_ruta.DestinoExacto ? "" : " (aprox.)");

        if (ReintentarButton.IsVisible) return;
        // Al desviarse o al llegar vuelven los paneles, una sola vez: si los esconde otra vez, se quedan escondidos
        var avisar = estado.FueraDeRuta || estado.HaLlegado;
        if (avisar && !_avisado) MostrarPaneles(true);
        _avisado = avisar;
        if (estado.FueraDeRuta)
        {
            RestanteLabel.Text = "Tiempo por calcular";
            MostrarAviso("Fuera de la ruta", _sinRed ? "Recálculo pendiente de conexión" :
                estado.HayQueRecalcular && _simulacion == EstadoSimulacion.Inactiva
                && (_cargando || DateTime.UtcNow - _ultimoCalculo > EsperaEntreRecalculos)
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
            RestanteLabel.Text = _ruta.Vuelta ? "Finaliza la ruta al estacionar"
                : _ruta.EsCarga ? "Escanea la etiqueta para cargar el paquete"
                : _ruta.PermiteConfirmar
                ? _ruta.TipoEntrega == TipoEntrega.Cliente ? "QR del paquete, DNI y firma" : "QR del paquete y del punto"
                : _ruta.IdPaquete < 0 ? "Recoger devolución" : "Solo consulta";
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

        var llegada = estado.SegundosRestantes > 0
            ? $"{DateTime.Now.AddSeconds(estado.SegundosRestantes):HH:mm} · " : "";
        RestanteLabel.Text = $"{llegada}{Navegacion.FormatearTiempo(estado.SegundosRestantes)} · {Navegacion.FormatearDistancia(estado.MetrosRestantes)}";
    }

    private void MostrarAviso(string titulo, string mensaje)
    {
        Proximidad.IsVisible = false;
        PanelIndicacion.BackgroundColor = (Microsoft.Maui.Graphics.Color)Application.Current!.Resources["Error"];
        FlechaLabel.Text = "!";
        SalidaLabel.IsVisible = false;
        DistanciaManiobraLabel.Text = titulo;
        InstruccionLabel.Text = mensaje;
        LuegoLabel.IsVisible = false;
    }

    private void MostrarReintento(bool mostrar)
    {
        ReintentarButton.IsVisible = ReintentarButton.IsEnabled = mostrar;
        if (mostrar) MostrarPaneles(true);
        ActualizarControlesSimulacion();
    }

    // Seguir a la furgoneta (navegando) o ver la ruta entera con el norte arriba
    private int _nivelZoom;

    private void Enfocar(EstadoNavegacion estado)
    {
        var nav = Mapa.Map.Navigator;
        var nivel = estado.FueraDeRuta ? 16 : Navegacion.NivelZoom(
            Math.Min(estado.MetrosRestantes, estado.MetrosHastaManiobra), _nivelZoom);
        if (nivel != _nivelZoom)
        {
            nav.ZoomToLevel(nivel);
            _nivelZoom = nivel;
        }
        var punto = APunto(estado.Lat, estado.Lon);
        var angulo = estado.Rumbo * Math.PI / 180;
        // Reservar margen para la flecha en horizontal y centrar al llegar.
        var avance = estado.HaLlegado || estado.FueraDeRuta ? 0 :
            Math.Clamp(nav.Viewport.Height * .19, 0, Math.Max(0, nav.Viewport.Height / 2 - 42))
            * nav.Viewport.Resolution;
        nav.RotateTo(-estado.Rumbo);
        nav.CenterOn(new MPoint(punto.X + avance * Math.Sin(angulo), punto.Y + avance * Math.Cos(angulo)));
    }

    private void Seguir(bool seguir)
    {
        _siguiendo = seguir;
        Camara.Text = seguir ? "Ver ruta" : "Centrar";
        if (_capaPlan is not null)
            _capaPlan.Enabled = !seguir;
        _nivelZoom = 0;
        if (!seguir)
        {
            Mapa.Map.Navigator.RotateTo(0);
            EncuadrarRuta();
        }
    }

    // ---- Simulador: mueve la furgoneta por la ruta (para probar en el PC, sin GPS) ----

    private void AlternarDemo(object? sender, EventArgs e)
    {
        if (_cargando || !DevButton.IsVisible) return;
        PanelDemo.IsVisible = !PanelDemo.IsVisible;
        ActualizarControlesSimulacion();
    }

    private async void SalirDemo(object? sender, EventArgs e)
    {
        if (_cargando) return;
        PanelDemo.IsVisible = false;
        LimpiarRuta();
        await CargarRutaAsync();
    }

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
        PintarDemo(_demo.Paso(_navegacion, 0), true);
    }

    private void IniciarSimulacion()
    {
        PararGps();
        _posicionGps = null;
        _simulacion = EstadoSimulacion.EnMarcha;
        GpsLabel.IsVisible = true;
        GpsLabel.Text = "Simulación · Las entregas se guardan de verdad";
        ActualizarControlesSimulacion();
        Seguir(true);
        if (_posicionSimulada is { } guardada)
            DibujarPosicion(guardada);
        _paso.Restart();
        _temporizador.Start();
    }

    private void OnVelocidadClicked(object? sender, EventArgs e)
    {
        _demo.Factor = _demo.Factor == 4 ? 1 : _demo.Factor * 2;
        VelocidadButton.Text = $"Velocidad ×{_demo.Factor}";
    }

    private void OnDesviarClicked(object? sender, EventArgs e)
    {
        _demo.Desviar = !_demo.Desviar;
        DesviarButton.Text = _demo.Desviar ? "Volver a la ruta" : "Desviar";
    }

    private void OnPasoSimulacion(object? sender, EventArgs e)
    {
        if (_navegacion is null || !Simulando) return;
        var segundos = _paso.Elapsed.TotalSeconds;
        _paso.Restart();
        var anterior = _demo.Lateral;
        var estado = _demo.Paso(_navegacion, segundos);
        var fin = _demo.Avance >= _navegacion.LongitudTotal && _demo.Lateral == 0;
        PintarDemo(estado, fin || anterior > 0 && _demo.Lateral == 0 || anterior < Simulacion.MaximoLateral && _demo.EnElLimite);
        if (fin) DetenerTemporizador(EstadoSimulacion.Finalizada);
    }

    private void PintarDemo(EstadoNavegacion estado, bool forzar)
    {
        if (_posicionSimulada != estado)
        {
            _posicionSimulada = estado;
            DibujarPosicion(estado);
        }
        if (_sinRed || !forzar && _envioDemo.Elapsed < (_demo.EnElLimite ? EnReposo : EnvioPosiciones.Intervalo)) return;
        _envioDemo.Restart();
        EnviarDemo(estado);
    }

    private void PausarSimulacion()
    {
        if (!Simulando) return;
        if (_pantalla != null && !_sinRed && _posicionSimulada is { } estado)
            EnviarDemo(estado);
        DetenerTemporizador(EstadoSimulacion.Pausada);
    }

    private void RestablecerSimulacion()
    {
        _demo = new() { Factor = _demo.Factor };
        _envios.DescartarPendiente();
        _posicionSimulada = null;
        _correoSimulacion = null;
        DesviarButton.Text = "Desviar";
        DetenerTemporizador(EstadoSimulacion.Inactiva);
    }

    private void DetenerTemporizador(EstadoSimulacion estado)
    {
        _temporizador.Stop();
        _simulacion = estado;
        ActualizarPantalla();
        ActualizarControlesSimulacion();
    }

    private void ActualizarControlesSimulacion()
    {
        ActualizarFinalizarRuta();
        var disponible = _navegacion is not null && !ReintentarButton.IsVisible;
        EntregarButton.IsEnabled = !_abriendoEntrega
            && (!ReintentarButton.IsVisible || _ruta is { Puntos.Count: < 2 });
#if DEBUG
        DevButton.IsVisible = disponible && AccionesParada.IsVisible;
#else
        DevButton.IsVisible = false;
#endif
        if (!DevButton.IsVisible) PanelDemo.IsVisible = false;
        DevButton.Text = PanelDemo.IsVisible ? "✕" : "DEV";
        SalirDemoButton.IsVisible = _simulacion != EstadoSimulacion.Inactiva;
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
        if (DeviceInfo.Platform != DevicePlatform.Android || _gpsActivo || (_navegacion == null && _ruta is not { Vuelta: true, PuntoDestino: not null })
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
                    GpsLabel.Text = "Sin permiso de ubicación: actívalo en los ajustes del móvil y toca aquí";
                    GpsLabel.IsVisible = true;
                    return;
                }

                Geolocation.LocationChanged += OnUbicacionCambiada;
                _gpsActivo = await Geolocation.StartListeningForegroundAsync(
                    new GeolocationListeningRequest(GeolocationAccuracy.Best, EnvioPosiciones.Intervalo));
                if (token.IsCancellationRequested || _simulacion != EstadoSimulacion.Inactiva)
                    PararGps();
                else if (_gpsActivo && _simulacion == EstadoSimulacion.Inactiva)
                {
                    _vigilarGps.Start();
                    ActualizarPantalla();
                    if (!GpsReciente)
                    {
                        GpsLabel.Text = "Buscando señal GPS…";
                        GpsLabel.IsVisible = true;
                    }
                    else Seguir(true);
                }
                else if (!_gpsActivo)
                {
                    GpsLabel.Text = "GPS no disponible. Toca aquí para reintentar.";
                    GpsLabel.IsVisible = true;
                }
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
                    ? "El GPS está apagado: actívalo y toca aquí"
                    : "No se puede utilizar el GPS en este dispositivo";
                GpsLabel.IsVisible = true;
            }
        }
    }

    private DateTimeOffset? _detenidoDesde;

    private void AjustarAcciones(Microsoft.Maui.Devices.Sensors.Location lectura)
    {
        var visibles = AccionesParada.IsVisible;
        var velocidad = lectura.Speed;
        if (velocidad is not >= 0 && _posicionGps is { } previa && lectura.Timestamp > _ultimaLectura)
            velocidad = Microsoft.Maui.Devices.Sensors.Location.CalculateDistance(
                previa.Latitud, previa.Longitud, lectura.Latitude, lectura.Longitude,
                DistanceUnits.Kilometers) * 1000 / (lectura.Timestamp - _ultimaLectura).TotalSeconds;

        if (velocidad >= 2)
            AccionesParada.IsVisible = false;
        if (velocidad is >= 0 and < 1)
        {
            _detenidoDesde ??= lectura.Timestamp;
            if (lectura.Timestamp - _detenidoDesde.Value >= TimeSpan.FromSeconds(5))
                AccionesParada.IsVisible = true;
        }
        else _detenidoDesde = null;
        if (visibles != AccionesParada.IsVisible) ActualizarControlesSimulacion();
    }

    private void PararGps()
    {
        _vigilarGps.Stop();
        _detenidoDesde = null;
        AccionesParada.IsVisible = true;
        ActualizarControlesSimulacion();
        if (!_gpsActivo) return;
        Geolocation.LocationChanged -= OnUbicacionCambiada;
        Geolocation.StopListeningForeground();
        _gpsActivo = false;
        _ultimoGpsEnviado = null;
        ActualizarPantalla();
    }

    private void PausarGuiaGps()
    {
        ActualizarFinalizarRuta();
        if (_simulacion != EstadoSimulacion.Inactiva || _navegacion == null || ReintentarButton.IsVisible) return;
        _ultimaVista = null;
        _detenidoDesde = null;
        Camara.IsVisible = false;
        if (_capaFurgoneta != null) _capaFurgoneta.Enabled = false;
        Mapa.Map.RefreshGraphics();
        RestanteLabel.Text = "Esperando GPS";
        MostrarAviso("Guía en pausa", "Se reanudará al recuperar la ubicación.");
        GpsLabel.Text = "Sin señal GPS reciente";
        if (!GpsLabel.IsVisible) MostrarPaneles(true);
        GpsLabel.IsVisible = true;
    }

    private void OnUbicacionCambiada(object? sender, GeolocationLocationChangedEventArgs e)
    {
        var ubicacion = e.Location;
        MainThread.BeginInvokeOnMainThread(() => UsarUbicacion(ubicacion));
    }

    private void UsarUbicacion(Microsoft.Maui.Devices.Sensors.Location ubicacion)
    {
        if (_simulacion != EstadoSimulacion.Inactiva || !_gpsActivo || _pantalla is null || ubicacion.Timestamp <= _ultimaLectura) return;

        // Precisión: cuántos metros puede estar equivocado el GPS.
        // Si es mala (por ejemplo, con la "ubicación aproximada" de Android) no se usa para guiar.
        if (!CalidadGps.Fiable(ubicacion.Latitude, ubicacion.Longitude, ubicacion.Accuracy,
                ubicacion.Timestamp, DateTimeOffset.UtcNow))
        {
            GpsLabel.Text = "Señal imprecisa · Esperando ubicación precisa";
            GpsLabel.IsVisible = true;
            return;
        }
        if (GpsReciente && _posicionGps is { } anterior)
        {
            var metros = Microsoft.Maui.Devices.Sensors.Location.CalculateDistance(
                anterior.Latitud, anterior.Longitud, ubicacion.Latitude, ubicacion.Longitude, DistanceUnits.Kilometers) * 1000;
            if (!CalidadGps.DesplazamientoPlausible(metros, ubicacion.Timestamp - _ultimaLectura))
            {
                GpsLabel.Text = "Salto de GPS · Esperando otra lectura";
                GpsLabel.IsVisible = true;
                return;
            }
        }
        GpsLabel.IsVisible = false;
        if (_posicionGps is null) Seguir(true);
        AjustarAcciones(ubicacion);
        _ultimaLectura = ubicacion.Timestamp;
        _posicionGps = (ubicacion.Latitude, ubicacion.Longitude);
        ActualizarFinalizarRuta();
        ProcesarPosicion(ubicacion.Latitude, ubicacion.Longitude, ubicacion.Course is >= 0 and < 360 ? ubicacion.Course : null, ubicacion.Speed);
    }

    // ---- Ayudas para dibujar ----

    private void EncuadrarRuta()
    {
        if (_ruta == null || Mapa.Width <= 0 || Mapa.Height <= 0) return;

        // El mapa ya excluye los paneles. Reservar margen para los marcadores.
        var puntos = _ruta.Puntos.Select(p => APunto(p[0], p[1])).ToList();
        puntos.AddRange(_ruta.EntregasHechas.Select(entrega => APunto(entrega.Lat, entrega.Lon)));
        if (_ruta.PuntoDestino is { } destino)
            puntos.Add(APunto(destino.Latitud, destino.Longitud));
        if (!_siguiendo && _ruta.Plan is { } plan)
            puntos.AddRange(plan.Trazado.Select(p => APunto(p.Latitud, p.Longitud)));

        if (puntos.Count == 0) return;

        var caja = new MRect(puntos.Min(p => p.X), puntos.Min(p => p.Y), puntos.Max(p => p.X), puntos.Max(p => p.Y));
        Mapa.Map.Navigator.ZoomToBox(caja.Grow(Math.Max(caja.Width * 0.16, 45), Math.Max(caja.Height * 0.24, 45)), MBoxFit.Fit);
    }

    // Los mapas web no usan latitud/longitud directamente, sino metros ("SphericalMercator").
    private static MPoint APunto(double lat, double lon)
    {
        var (x, y) = SphericalMercator.FromLonLat(lon, lat);
        return new MPoint(x, y);
    }

    internal static GeometryFeature Linea(MPoint[] puntos, bool tenue = false, bool punteada = false, bool noche = false)
    {
        var linea = new GeometryFeature(new LineString(puntos.Select(p => new Coordinate(p.X, p.Y)).ToArray()));
        var lapiz = new Pen(tenue ? Color.FromString("#9BAC9F") : noche ? Color.FromString("#C8F04B") : Marca, tenue ? 4 : 6)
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

    // "Calle Argéntea 10, 29010" → "Calle Argéntea 10" (la dirección completa está en la tarjeta de abajo)
    private static string SinCodigoPostal(string direccion)
    {
        var coma = direccion.LastIndexOf(", ", StringComparison.Ordinal);
        return coma > 0 && direccion.Length == coma + 7 && direccion[(coma + 2)..].All(char.IsAsciiDigit)
            ? direccion[..coma] : direccion;
    }

    internal static PointFeature Marcador(MPoint punto, string svg, string? texto = null)
    {
        var marcador = new PointFeature(punto);

        // El icono (círculo o paquete) dibujado con SVG
        marcador.Styles.Add(new ImageStyle { Image = "svg-content://" + svg });
        if (!string.IsNullOrWhiteSpace(texto))
            marcador.Styles.Add(Etiqueta(texto));
        return marcador;
    }

    // Etiqueta pequeña, de una línea, debajo del icono: que tape lo menos posible la ruta
    private static LabelStyle Etiqueta(string texto) => new()
    {
        Text = texto.Length > 32 ? texto[..31].TrimEnd() + "…" : texto,
        Font = new Mapsui.Styles.Font { Size = 12, Bold = true },
        ForeColor = Marca,
        BackColor = new Mapsui.Styles.Brush(Color.White),
        BorderColor = Color.FromString("#E2E8DE"),
        BorderThickness = 1,
        CornerRounding = 6,
        Offset = new Offset(0, 24)
    };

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
