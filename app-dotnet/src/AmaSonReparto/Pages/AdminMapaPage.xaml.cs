using System.Net;
using AmaSon.Shared.Dtos;
using Mapsui;
using Mapsui.Extensions;
using Mapsui.Layers;
using Mapsui.Manipulations;
using Mapsui.Nts;
using Mapsui.Projections;
using Mapsui.Styles;
using Mapsui.Tiling;
using NetTopologySuite.Geometries;
using Color = Mapsui.Styles.Color;
using ColorMaui = Microsoft.Maui.Graphics.Color;

namespace AmaSonReparto.Pages;

// Mapa del administrador: todas las rutas a la vez, cada una con su color (las terminadas, en tonos claros
// y con la línea discontinua), los puntos donde se ha dejado cada paquete (tócalos para ver sus datos)
// y las furgonetas moviéndose en tiempo real (se pide su posición a la API cada pocos segundos).
public partial class AdminMapaPage : ContentPage, IQueryAttributable
{
    // Un color por ruta. El primero es el verde de marca; los demás se distinguen bien entre sí.
    private static readonly string[] ColoresRuta =
        ["#0F3D2E", "#2F6FDB", "#E0673A", "#8E44AD", "#1C9C74", "#C9A100", "#D6336C", "#5F6F68"];

    // Las terminadas, en tonos claros: se distinguen entre sí y de las que están en marcha
    private static readonly string[] ColoresTerminada =
        ["#8DA0B8", "#D9A48F", "#B79AC8", "#8FBFAE", "#D3BC6A", "#DE9DB5", "#A3A3A3", "#9DB3E0"];

    // Tamaño de la marca de una entrega: una chincheta cuya punta está en el sitio exacto
    private const double AnchoMarca = 40;
    private const double AltoMarca = 50;

    // A cuántos píxeles del centro de la chincheta vale un toque (el ancho de un dedo)
    private const double RadioToque = 28;

    // Píxeles del sitio de la entrega a la punta del globo con sus datos, y margen del globo con los bordes
    private const double SeparacionGlobo = AltoMarca + 2;
    private const double MargenGlobo = 8;

    // Cada cuánto se pregunta a la API dónde están las furgonetas
    private static readonly TimeSpan EsperaEntrePosiciones = TimeSpan.FromSeconds(5);

    private readonly List<MemoryLayer> _capas = [];
    private readonly MemoryLayer _capaFurgonetas = new("Furgonetas") { Style = null };
    private readonly IDispatcherTimer _temporizador;
    private List<PosicionFurgonetaDto> _posiciones = [];
    private List<PosicionFurgonetaDto> _desviadas = [];   // Las que se han salido de su ruta
    private string _firmaTarjetas = "";
    private CancellationTokenSource? _pantalla;
    private bool _pidiendoPosiciones;
    private List<RutaAdminDto> _rutas = [];
    private CancellationTokenSource? _carga;
    private Dictionary<int, string> _colores = [];   // Color de cada ruta, por su id
    private Dictionary<int, int> _rutaActual = [];   // La ruta actual de cada repartidor
    private List<(RutaAdminDto Ruta, EntregaHechaDto Entrega)> _tocadas = [];   // Entregas bajo el último toque
    private int _tocada;
    private int? _rutaSeleccionada;
    private int? _repartidorPedido;   // El que llega desde la pestaña Repartidores

    public AdminMapaPage()
    {
        InitializeComponent();
        _temporizador = Dispatcher.CreateTimer();
        _temporizador.Interval = EsperaEntrePosiciones;
        _temporizador.Tick += async (_, _) => await ActualizarPosicionesAsync();

        var mapa = Mapa.Map;
        // El mismo fondo que el mapa del repartidor: OpenStreetMap "apagado" sobre el verde suave.
        mapa.BackColor = Color.FromString("#F3F6EF");
        var fondo = OpenStreetMap.CreateTileLayer("amaSon-Reparto");
        fondo.Opacity = 0.45f;
        mapa.Layers.Add(fondo);
        mapa.Layers.Add(_capaFurgonetas);

        Mapa.MapTapped += OnMapaTocado;
        // El globo sigue a su marca cuando el mapa se mueve o se acerca
        mapa.Navigator.ViewportChanged += (_, _) => Dispatcher.Dispatch(ColocarGlobo);
        EntregaGlobo.SizeChanged += (_, _) => EncajarGlobo();
        mapa.ViewportInitialized += (_, _) => Encuadrar();
        Mapa.SizeChanged += (_, _) =>
        {
            if (Mapa.Width > 0 && Mapa.Height > 0) Encuadrar();
        };
    }

    // La pestaña Repartidores puede abrir este mapa centrado en uno: GoToAsync("//rutas", { repartidor = id })
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("repartidor", out var valor) && valor is int id)
            _repartidorPedido = id;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _rutaSeleccionada = null;
        MostrarEntregas([]);
        _pantalla = new CancellationTokenSource();
        _temporizador.Start();
        await CargarAsync();
        await ActualizarPosicionesAsync();
    }

    protected override void OnDisappearing()
    {
        _carga?.Cancel();
        _temporizador.Stop();
        _pantalla?.Cancel();
        _pantalla?.Dispose();
        _pantalla = null;
        base.OnDisappearing();
    }

    private async void OnRecargarClicked(object? sender, EventArgs e) => await CargarAsync();

    private void OnVerTodasClicked(object? sender, EventArgs e) => Seleccionar(null);

    // Tocar el aviso acerca el mapa a la furgoneta desviada (si hay varias, va pasando de una a otra)
    private void OnDesvioTocado(object? sender, TappedEventArgs e)
    {
        if (_desviadas.Count == 0)
            return;

        var actual = _desviadas.FindIndex(posicion => posicion.IdRuta == _rutaSeleccionada);
        Seleccionar(_desviadas[(actual + 1) % _desviadas.Count].IdRuta);
    }

    private void OnTarjetaTocada(object? sender, TappedEventArgs e)
    {
        if (e.Parameter is not TarjetaRuta tarjeta)
            return;

        // Tocar otra vez la misma tarjeta vuelve a enseñar todas las rutas
        Seleccionar(tarjeta.IdRuta == _rutaSeleccionada ? null : tarjeta.IdRuta);
    }

    private async Task CargarAsync()
    {
        _carga?.Cancel();
        using var carga = new CancellationTokenSource();
        _carga = carga;
        RecargarButton.IsEnabled = false;
        ResumenLabel.Text = "Cargando rutas…";

        try
        {
            var rutas = await AdminClient.ObtenerRutasAsync(carga.Token);
            carga.Token.ThrowIfCancellationRequested();
            MostrarEntregas([]);
            if (_repartidorPedido is int repartidor)
                _rutaSeleccionada = rutas.FirstOrDefault(ruta => ruta.IdRepartidor == repartidor)?.Ruta.Id;
            _repartidorPedido = null;

            // Las que están en marcha se enseñan ya; las demás tardan más y se añaden después
            // (mientras tanto se siguen viendo las de la carga anterior)
            MostrarRutas(rutas, _rutas);
            try
            {
                var otras = await AdminClient.ObtenerOtrasRutasAsync(carga.Token);
                carga.Token.ThrowIfCancellationRequested();
                MostrarRutas(rutas, otras);
            }
            catch (Exception error) when (!carga.IsCancellationRequested
                && error is not HttpRequestException { StatusCode: HttpStatusCode.Unauthorized })
            {
                ResumenLabel.Text += " · No se pudieron cargar las terminadas";
            }
        }
        catch (HttpRequestException error) when (!carga.IsCancellationRequested && error.StatusCode == HttpStatusCode.Unauthorized)
        {
            await Shell.Current.GoToAsync("//login");
        }
        catch (Exception error)
        {
            if (!carga.IsCancellationRequested)
                ResumenLabel.Text = AdminClient.MensajeError(error);
        }
        finally
        {
            if (_carga == carga)
            {
                _carga = null;
                RecargarButton.IsEnabled = true;
            }
        }
    }

    // Las terminadas, al final y las más recientes primero
    private void MostrarRutas(IReadOnlyCollection<RutaAdminDto> actuales, IReadOnlyCollection<RutaAdminDto> otras)
    {
        var rutas = actuales.Concat(otras).DistinctBy(ruta => ruta.Ruta.Id).ToList();
        _rutas = rutas.Where(ruta => !ruta.Terminada)
            .Concat(rutas.Where(ruta => ruta.Terminada).OrderByDescending(ruta => ruta.Ruta.Fecha)).ToList();
        _colores = Colorear(_rutas);
        _rutaActual = actuales.DistinctBy(ruta => ruta.IdRepartidor).ToDictionary(ruta => ruta.IdRepartidor, ruta => ruta.Ruta.Id);
        _posiciones = _posiciones.Select(ConRuta).ToList();
        if (!_colores.ContainsKey(_rutaSeleccionada ?? 0))
            _rutaSeleccionada = null;

        ResumenLabel.Text = Resumen(_rutas);
        Dibujar();
    }

    // Una API anterior no dice de qué ruta es cada furgoneta: es la actual de su repartidor
    private PosicionFurgonetaDto ConRuta(PosicionFurgonetaDto posicion) =>
        posicion.IdRuta == 0 && _rutaActual.TryGetValue(posicion.IdRepartidor, out var idRuta)
            ? posicion with { IdRuta = idRuta } : posicion;

    // ---- Furgonetas en tiempo real ----

    private async Task ActualizarPosicionesAsync()
    {
        var pantalla = _pantalla;
        if (pantalla is null || _pidiendoPosiciones)
            return;

        _pidiendoPosiciones = true;
        try
        {
            var posiciones = await AdminClient.ObtenerPosicionesAsync(pantalla.Token);
            if (pantalla.IsCancellationRequested)
                return;

            _posiciones = posiciones.Select(ConRuta).ToList();
            DibujarFurgonetas();
        }
        catch (Exception) when (!pantalla.IsCancellationRequested)
        {
            // Sin conexión un momento: se deja la última posición y se vuelve a intentar en unos segundos
            DirectoLabel.Text = "Sin conexión: posiciones sin actualizar";
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _pidiendoPosiciones = false;
        }
    }

    private void DibujarFurgonetas()
    {
        var elementos = new List<IFeature>();
        var dibujadas = new List<MPoint>();
        var resolucion = Mapa.Map.Navigator.Viewport.Resolution;   // Metros del mapa que ocupa cada píxel
        foreach (var posicion in _posiciones)
        {
            if (!_colores.TryGetValue(posicion.IdRuta, out var color))
                continue;   // Ruta nueva que aún no está en el mapa: saldrá al recargar

            var apagada = _rutaSeleccionada is not null && posicion.IdRuta != _rutaSeleccionada;
            var punto = APunto(new(posicion.Latitud, posicion.Longitud));
            // Si hay otras furgonetas casi en el mismo sitio (por ejemplo, en el almacén), su etiqueta baja
            // un escalón por cada una para que se lean todas
            var juntas = dibujadas.Count(otra => Math.Abs(otra.X - punto.X) < 130 * resolucion
                && Math.Abs(otra.Y - punto.Y) < 30 * resolucion);
            dibujadas.Add(punto);

            var marcador = new PointFeature(punto);
            marcador.Styles.Add(new ImageStyle
            {
                Image = "svg-content://" + SvgFurgoneta(color, posicion.DesviadoDesde is not null),
                SymbolRotation = posicion.Rumbo ?? 0,
                Opacity = apagada ? 0.4f : 1f
            });
            marcador.Styles.Add(EtiquetaFurgoneta(posicion, color, 40 + juntas * 24, apagada ? 0.4f : 1f));
            elementos.Add(marcador);
        }
        _capaFurgonetas.Features = elementos;
        Mapa.Map.RefreshGraphics();
        MostrarDesvios();

        DirectoLabel.Text = elementos.Count switch
        {
            0 => "Ninguna furgoneta está enviando su posición",
            1 => "● 1 furgoneta en directo",
            var numero => $"● {numero} furgonetas en directo"
        };
    }

    // ---- Desvíos ----

    private void MostrarDesvios()
    {
        _desviadas = _posiciones
            .Where(posicion => posicion.DesviadoDesde is not null && _colores.ContainsKey(posicion.IdRuta))
            .OrderBy(posicion => posicion.DesviadoDesde)
            .ToList();

        DesvioBorder.IsVisible = _desviadas.Count > 0;
        if (_desviadas.Count == 1)
        {
            var desviada = _desviadas[0];
            DesvioTitulo.Text = $"{desviada.Repartidor} se ha salido de su ruta";
            DesvioDetalle.Text = $"{TextoDesvio(desviada)} · Toca para verla";
        }
        else if (_desviadas.Count > 1)
        {
            DesvioTitulo.Text = $"{_desviadas.Count} furgonetas fuera de su ruta";
            DesvioDetalle.Text = string.Join(", ", _desviadas.Select(posicion => posicion.Repartidor)) + " · Toca para verlas";
        }

        // Las tarjetas solo se rehacen si ha cambiado algo de los desvíos (cada 5 s llegan posiciones)
        var firma = string.Join(";", _desviadas.Select(posicion =>
            $"{posicion.IdRuta}:{Math.Round((posicion.DistanciaRuta ?? 0) / 50)}"));
        if (firma != _firmaTarjetas)
        {
            _firmaTarjetas = firma;
            ActualizarTarjetas();
        }
    }

    // "A 320 m de la ruta desde las 10:42"
    internal static string TextoDesvio(PosicionFurgonetaDto posicion)
    {
        var distancia = posicion.DistanciaRuta is double metros
            ? metros >= 1000 ? $"A {metros / 1000:0.0} km de la ruta" : $"A {metros:0} m de la ruta"
            : "Fuera de la ruta";
        return posicion.DesviadoDesde is { } desde ? $"{distancia} desde las {desde.ToLocalTime():HH:mm}" : distancia;
    }

    private static string Resumen(IReadOnlyCollection<RutaAdminDto> rutas)
    {
        if (rutas.Count == 0)
            return "Todavía no hay rutas.";

        var pendientes = rutas.Where(ruta => !ruta.Terminada).Sum(ruta => ruta.Ruta.Entregas.Count);
        var entregadas = rutas.Sum(ruta => ruta.Entregadas);
        var terminadas = rutas.Count(ruta => ruta.Terminada);
        return $"{Plural(rutas.Count, "ruta", "rutas")} ({Plural(terminadas, "terminada", "terminadas")}) · {Plural(pendientes, "pendiente", "pendientes")} · "
            + Plural(entregadas, "entregada", "entregadas");
    }

    private static string Plural(int numero, string uno, string varios) => $"{numero} {(numero == 1 ? uno : varios)}";

    private static Dictionary<int, string> Colorear(IEnumerable<RutaAdminDto> rutas)
    {
        var colores = new Dictionary<int, string>();
        int enMarcha = 0, terminadas = 0;
        foreach (var ruta in rutas)
            colores[ruta.Ruta.Id] = ruta.Terminada
                ? ColoresTerminada[terminadas++ % ColoresTerminada.Length]
                : ColoresRuta[enMarcha++ % ColoresRuta.Length];
        return colores;
    }

    private void Seleccionar(int? idRuta)
    {
        _rutaSeleccionada = idRuta;
        MostrarEntregas([]);
        Dibujar();
    }

    // ---- Información de una entrega ----

    // Se buscan las entregas cercanas al toque. Con una ruta elegida, solo las suyas
    private void OnMapaTocado(object? sender, MapEventArgs e)
    {
        var resolucion = Mapa.Map.Navigator.Viewport.Resolution;
        var radio = RadioToque * resolucion;
        // La chincheta queda por encima de su sitio: se compara con el centro del dibujo
        var toque = new MPoint(e.WorldPosition.X, e.WorldPosition.Y - AltoMarca / 2 * resolucion);
        MostrarEntregas(_rutas
            .Where(ruta => _rutaSeleccionada is null || ruta.Ruta.Id == _rutaSeleccionada)
            .SelectMany(ruta => ruta.Ruta.EntregasHechas.Select(entrega =>
                (Ruta: ruta, Entrega: entrega, Distancia: APunto(new(entrega.Lat, entrega.Lon)).Distance(toque))))
            .Where(cercana => cercana.Distancia <= radio)
            .OrderBy(cercana => cercana.Distancia)
            .Select(cercana => (cercana.Ruta, cercana.Entrega))
            .ToList());
    }

    private void MostrarEntregas(List<(RutaAdminDto Ruta, EntregaHechaDto Entrega)> entregas)
    {
        _tocadas = entregas;
        _tocada = 0;
        MostrarEntrega();
    }

    private void MostrarEntrega()
    {
        EntregaGlobo.IsVisible = _tocadas.Count > 0;
        if (_tocadas.Count == 0)
            return;

        var (ruta, entrega) = _tocadas[_tocada];
        EntregaPunto.Fill = new Microsoft.Maui.Controls.SolidColorBrush(ColorMaui.FromArgb(_colores.GetValueOrDefault(ruta.Ruta.Id, ColoresRuta[0])));
        EntregaTitulo.Text = entrega.Tipo == TipoEntrega.PuntoRecogida ? "En punto de recogida" : "Entregado a domicilio";
        EntregaHora.Text = $"{entrega.Hora.ToLocalTime():dd/MM/yyyy · HH:mm}";
        EntregaDireccion.Text = string.IsNullOrEmpty(entrega.CodigoPostal)
            ? entrega.Destino : $"{entrega.Destino}, {entrega.CodigoPostal}";
        EntregaDestinatario.Text = $"Para {entrega.Destinatario}";
        EntregaDestinatario.IsVisible = !string.IsNullOrEmpty(entrega.Destinatario);
        EntregaRepartidor.Text = $"{ruta.Repartidor} · Furgoneta {ruta.Ruta.Matricula}";
        EntregaCodigo.Text = $"Paquete {entrega.CodigoPedido}";
        EntregaAproximada.IsVisible = entrega.Aproximada;
        EntregaPedidoButton.IsVisible = entrega.IdPedido is not null;
        EntregaSiguienteButton.IsVisible = _tocadas.Count > 1;
        EntregaSiguienteButton.Text = $"{_tocada + 1} de {_tocadas.Count}  ›";
        EncajarGlobo();
    }

    // Dónde cae en la pantalla la marca de la entrega que se está enseñando
    private ScreenPosition PosicionMarca()
    {
        var entrega = _tocadas[_tocada].Entrega;
        return Mapa.Map.Navigator.Viewport.WorldToScreen(APunto(new(entrega.Lat, entrega.Lon)));
    }

    // Pone el globo encima de la marca, centrado con ella
    private void ColocarGlobo()
    {
        if (_tocadas.Count == 0 || EntregaGlobo.Height <= 0)
            return;

        var marca = PosicionMarca();
        EntregaGlobo.TranslationX = marca.X - EntregaGlobo.Width / 2;
        EntregaGlobo.TranslationY = marca.Y - SeparacionGlobo - EntregaGlobo.Height;
    }

    // Si la marca está tan cerca de un borde que el globo no cabe, se mueve el mapa lo justo para que quepa
    private void EncajarGlobo()
    {
        if (_tocadas.Count == 0 || EntregaGlobo.Height <= 0)
            return;

        var marca = PosicionMarca();
        var medio = EntregaGlobo.Width / 2 + MargenGlobo;
        var alto = Cabecera.Y + Cabecera.Height + MargenGlobo + EntregaGlobo.Height + SeparacionGlobo;
        var x = Math.Max(medio, Math.Min(marca.X, Mapa.Width - medio));
        var y = Math.Max(marca.Y, alto);
        if (Math.Abs(x - marca.X) > 1 || Math.Abs(y - marca.Y) > 1)
        {
            var vista = Mapa.Map.Navigator.Viewport;
            Mapa.Map.Navigator.CenterOn(
                vista.CenterX - (x - marca.X) * vista.Resolution,
                vista.CenterY + (y - marca.Y) * vista.Resolution);
        }
        ColocarGlobo();
    }

    // Varios paquetes en el mismo sitio: se va pasando de uno a otro
    private void OnEntregaSiguienteClicked(object? sender, EventArgs e)
    {
        if (_tocadas.Count == 0)
            return;

        _tocada = (_tocada + 1) % _tocadas.Count;
        MostrarEntrega();
    }

    private void OnEntregaCerrarClicked(object? sender, EventArgs e) => MostrarEntregas([]);

    private async void OnEntregaPedidoClicked(object? sender, EventArgs e)
    {
        if (_tocadas.Count > 0 && _tocadas[_tocada].Entrega.IdPedido is int idPedido)
            await Navigation.PushAsync(new PedidoDetallePage(idPedido));
    }

    // ---- Dibujo ----

    private void Dibujar()
    {
        foreach (var capa in _capas)
            Mapa.Map.Layers.Remove(capa);
        _capas.Clear();

        CoordenadaDto? almacen = null;
        var entregas = new List<IFeature>();
        var entregasElegidas = new List<IFeature>();
        // Las terminadas se dibujan primero, para que las que están en marcha queden encima
        foreach (var asignada in _rutas.AsEnumerable().Reverse())
        {
            var color = _colores[asignada.Ruta.Id];
            var seleccionada = asignada.Ruta.Id == _rutaSeleccionada;
            // Con una ruta elegida, las demás se ven más claras para que destaque
            var apagada = _rutaSeleccionada is not null && !seleccionada;

            var elementos = new List<IFeature>();
            if (asignada.Ruta.Plan is { } plan)
            {
                almacen ??= plan.Salida;
                if (plan.Trazado.Count >= 2)
                    elementos.Add(Linea(plan.Trazado, color, apagada ? 0.25f : 1f, seleccionada ? 7 : 5, asignada.Terminada));
            }
            else if (asignada.Terminada && asignada.Ruta.EntregasHechas.Count >= 2)
            {
                // Sin el recorrido por calles, las entregas se unen en línea recta
                elementos.Add(Linea(asignada.Ruta.EntregasHechas.Select(entrega => new CoordenadaDto(entrega.Lat, entrega.Lon)),
                    color, apagada ? 0.25f : 1f, seleccionada ? 7 : 5, true));
            }
            // Sin recorrido (por ejemplo, si falla el cálculo) se enseñan al menos las paradas localizadas
            elementos.AddRange((asignada.Ruta.Plan?.Paradas ?? asignada.Ruta.Localizadas).Select(parada =>
                (IFeature)Marcador(parada.Ubicacion, SvgParada(color), apagada ? 0.35f : 1f)));
            (seleccionada ? entregasElegidas : entregas).AddRange(asignada.Ruta.EntregasHechas.Select(entrega =>
                (IFeature)MarcadorEntrega(entrega, color, apagada ? 0.35f : 1f)));

            if (elementos.Count == 0)
                continue;

            var capaRuta = new MemoryLayer(NombreCapa(asignada.Ruta.Id)) { Style = null, Features = elementos };
            _capas.Add(capaRuta);
        }

        // Las líneas apagadas primero y la elegida la última, para que quede encima
        foreach (var capa in _capas.OrderBy(capa => capa.Name == NombreCapa(_rutaSeleccionada)))
            Mapa.Map.Layers.Add(capa);

        // El almacén (de donde salen todas las rutas), encima de todo
        if (almacen is not null)
        {
            var capaAlmacen = new MemoryLayer("Almacén")
            {
                Style = null,
                Features = [Marcador(almacen, SvgAlmacen, 1f)]
            };
            _capas.Add(capaAlmacen);
            Mapa.Map.Layers.Add(capaAlmacen);
        }

        // Las entregas, encima de todas las líneas para que ninguna las tape
        var capaEntregas = new MemoryLayer("Entregas") { Style = null, Features = [.. entregas, .. entregasElegidas] };
        _capas.Add(capaEntregas);
        Mapa.Map.Layers.Add(capaEntregas);

        // Las furgonetas, siempre encima de las rutas
        Mapa.Map.Layers.Remove(_capaFurgonetas);
        Mapa.Map.Layers.Add(_capaFurgonetas);
        DibujarFurgonetas();

        ActualizarTarjetas();
        VerTodasButton.IsVisible = _rutaSeleccionada is not null;
        Mapa.Map.RefreshGraphics();
        // Si se está leyendo una entrega, no se le mueve el mapa
        if (_tocadas.Count == 0)
            Encuadrar();
    }

    private void ActualizarTarjetas()
    {
        var tarjetas = _rutas.Select(asignada => TarjetaRuta.Crear(asignada, _colores[asignada.Ruta.Id],
            asignada.Ruta.Id == _rutaSeleccionada,
            _desviadas.FirstOrDefault(posicion => posicion.IdRuta == asignada.Ruta.Id))).ToList();
        BindableLayout.SetItemsSource(Tarjetas, tarjetas);
    }

    private RutaAdminDto? Seleccionada() =>
        _rutas.FirstOrDefault(ruta => ruta.Ruta.Id == _rutaSeleccionada);

    private static string NombreCapa(int? idRuta) => $"Ruta {idRuta}";

    // Encuadra la ruta elegida. Si no hay ninguna, las que están en marcha y las de hoy (o todas, si no hay):
    // una ruta antigua en otra ciudad alejaría demasiado el mapa
    private void Encuadrar()
    {
        if (Mapa.Width <= 0 || Mapa.Height <= 0)
            return;

        var rutas = Seleccionada() is { } elegida ? [elegida]
            : _rutas.Any(DeHoy) ? _rutas.Where(DeHoy).ToList() : _rutas;
        var puntos = new List<MPoint>();
        foreach (var asignada in rutas)
        {
            if (asignada.Ruta.Plan is { } plan)
            {
                if (!asignada.Terminada)
                    puntos.Add(APunto(plan.Salida));
                puntos.AddRange(plan.Trazado.Select(APunto));
            }
            puntos.AddRange((asignada.Ruta.Plan?.Paradas ?? asignada.Ruta.Localizadas).Select(parada => APunto(parada.Ubicacion)));
            puntos.AddRange(asignada.Ruta.EntregasHechas.Select(entrega => APunto(new(entrega.Lat, entrega.Lon))));
        }
        if (puntos.Count == 0)
            return;

        var caja = new MRect(puntos.Min(p => p.X), puntos.Min(p => p.Y), puntos.Max(p => p.X), puntos.Max(p => p.Y));
        // Más margen arriba y abajo, que es donde están el resumen y las tarjetas
        Mapa.Map.Navigator.ZoomToBox(caja.Grow(Math.Max(caja.Width * 0.2, 150), Math.Max(caja.Height * 0.8, 150)), MBoxFit.Fit);
    }

    private static bool DeHoy(RutaAdminDto ruta) =>
        !ruta.Terminada || ruta.Ruta.Fecha == DateOnly.FromDateTime(DateTime.Today);

    private static MPoint APunto(CoordenadaDto coordenada)
    {
        var (x, y) = SphericalMercator.FromLonLat(coordenada.Longitud, coordenada.Latitud);
        return new MPoint(x, y);
    }

    private static GeometryFeature Linea(IEnumerable<CoordenadaDto> puntos, string color, float opacidad, double grosor, bool discontinua)
    {
        var linea = new GeometryFeature(new LineString(puntos
            .Select(APunto).Select(p => new Coordinate(p.X, p.Y)).ToArray()));
        var lapiz = new Pen(Color.FromString(color), grosor) { PenStrokeCap = PenStrokeCap.Round, StrokeJoin = StrokeJoin.Round };
        if (discontinua)
        {
            lapiz.PenStyle = PenStyle.UserDefined;
            lapiz.DashArray = [2.4f, 1.8f];
        }
        linea.Styles.Add(new VectorStyle { Line = lapiz, Outline = null, Opacity = opacidad });
        return linea;
    }

    private static PointFeature Marcador(CoordenadaDto coordenada, string svg, float opacidad)
    {
        var marcador = new PointFeature(APunto(coordenada));
        marcador.Styles.Add(new ImageStyle { Image = "svg-content://" + svg, Opacity = opacidad });
        return marcador;
    }

    // La punta de la chincheta es la que marca el sitio, así que el dibujo se sube media altura
    private static PointFeature MarcadorEntrega(EntregaHechaDto entrega, string color, float opacidad)
    {
        var marcador = new PointFeature(APunto(new(entrega.Lat, entrega.Lon)));
        marcador.Styles.Add(new ImageStyle
        {
            Image = "svg-content://" + SvgEntregado(color, entrega.Tipo == TipoEntrega.PuntoRecogida),
            Offset = new Offset(0, AltoMarca / 2),   // En las imágenes, hacia arriba es positivo
            Opacity = opacidad
        });
        return marcador;
    }

    // Debajo de cada furgoneta, quién la lleva y su matrícula. No gira con ella, así siempre se lee.
    private static LabelStyle EtiquetaFurgoneta(PosicionFurgonetaDto posicion, string color, double bajada, float opacidad) => new()
    {
        Text = $"{posicion.Repartidor.Split(' ')[0]} · {posicion.Matricula}",
        Font = new Mapsui.Styles.Font { Size = 13, Bold = true },
        ForeColor = Color.FromString("#0F3D2E"),
        BackColor = new Mapsui.Styles.Brush(Color.White),
        BorderColor = Color.FromString(color),
        BorderThickness = 2,
        CornerRounding = 6,
        Offset = new Offset(0, bajada),
        Opacity = opacidad
    };

    // Furgoneta vista desde arriba, del color de su ruta y con el parabrisas lima delante
    // (el marcador se gira con el rumbo, así se ve hacia dónde va).
    // Si se ha salido de su ruta, lleva además un anillo grande del color de aviso.
    private static string SvgFurgoneta(string color, bool desviada) =>
        "<svg xmlns='http://www.w3.org/2000/svg' width='56' height='56' viewBox='0 0 56 56'>" +
        (desviada
            ? "<circle cx='28' cy='28' r='27' fill='#FF9A76' fill-opacity='0.35'/>" +
              "<circle cx='28' cy='28' r='25' fill='none' stroke='#FF9A76' stroke-width='4'/>"
            : "") +
        // Retrovisores, carrocería con borde blanco, parabrisas y puertas de atrás
        "<rect x='13' y='17' width='30' height='6' rx='3' fill='#FFFFFF'/>" +
        $"<rect x='14.5' y='18.5' width='27' height='3' rx='1.5' fill='{color}'/>" +
        "<rect x='16' y='6' width='24' height='44' rx='8' fill='#FFFFFF'/>" +
        $"<rect x='18.5' y='8.5' width='19' height='39' rx='6' fill='{color}'/>" +
        "<path d='M21 19 L22.5 12.5 Q28 10.5 33.5 12.5 L35 19 Q28 17 21 19 Z' fill='#C8F04B'/>" +
        "<rect x='21.5' y='23' width='13' height='20' rx='2' fill='#FFFFFF' fill-opacity='0.22'/>" +
        "<rect x='27.3' y='43' width='1.4' height='4.5' fill='#FFFFFF'/>" +
        "</svg>";

    // Parada pendiente: círculo blanco con borde del color de la ruta
    private static string SvgParada(string color) =>
        "<svg xmlns='http://www.w3.org/2000/svg' width='22' height='22' viewBox='0 0 22 22'>" +
        $"<circle cx='11' cy='11' r='7.5' fill='#FFFFFF' stroke='{color}' stroke-width='4'/></svg>";

    // Entrega hecha: una chincheta del color de su ruta, con un ✓ si fue a domicilio
    // o una tienda si se dejó en un punto de recogida
    private static string SvgEntregado(string color, bool puntoRecogida) =>
        $"<svg xmlns='http://www.w3.org/2000/svg' width='{AnchoMarca}' height='{AltoMarca}' viewBox='0 0 40 50'>" +
        "<path d='M20 49 C17 41 2 33 2 19 A18 18 0 0 1 38 19 C38 33 23 41 20 49 Z' fill='#FFFFFF' stroke='#0F3D2E' stroke-width='1.5'/>" +
        $"<path d='M20 44 C17 38 5 31 5 19 A15 15 0 0 1 35 19 C35 31 23 38 20 44 Z' fill='{color}'/>" +
        "<circle cx='20' cy='19' r='11.5' fill='#C8F04B' stroke='#FFFFFF' stroke-width='1.5'/>" +
        (puntoRecogida
            ? "<path d='M13.5 17.5 L15 13 L25 13 L26.5 17.5 Z M14.5 18.5 L25.5 18.5 L25.5 25.5 L14.5 25.5 Z' fill='#0F3D2E'/>" +
              "<rect x='18' y='20.5' width='4' height='5' fill='#C8F04B'/>"
            : "<polyline points='14.5,19.5 18.5,23.5 25.5,15' fill='none' stroke='#0F3D2E' stroke-width='3.2' stroke-linecap='round' stroke-linejoin='round'/>") +
        "</svg>";

    // Almacén: cuadrado verde de marca con una casita lima
    private const string SvgAlmacen =
        "<svg xmlns='http://www.w3.org/2000/svg' width='36' height='36' viewBox='0 0 36 36'>" +
        "<rect x='1' y='1' width='34' height='34' rx='9' fill='#FFFFFF'/>" +
        "<rect x='3' y='3' width='30' height='30' rx='8' fill='#0F3D2E'/>" +
        "<path d='M10 17 L18 10 L26 17 L26 26 L10 26 Z' fill='#C8F04B'/>" +
        "<rect x='15.5' y='20' width='5' height='6' fill='#0F3D2E'/></svg>";
}

// Lo que enseña cada tarjeta de abajo
public sealed class TarjetaRuta
{
    public int IdRuta { get; init; }
    public string Repartidor { get; init; } = "";
    public string Furgoneta { get; init; } = "";
    public string Estado { get; init; } = "";
    public string Progreso { get; init; } = "";
    public double Avance { get; init; }   // De 0 a 1, para la barra
    public string Aviso { get; init; } = "";
    public bool HayAviso => Aviso != "";
    public ColorMaui Color { get; init; } = Colors.Transparent;
    public Microsoft.Maui.Controls.Brush Pincel => new Microsoft.Maui.Controls.SolidColorBrush(Color);
    public ColorMaui ColorEstado { get; init; } = Colors.Transparent;
    public ColorMaui ColorTextoEstado { get; init; } = Colors.Transparent;
    public ColorMaui ColorBorde { get; init; } = Colors.Transparent;
    public double GrosorBorde { get; init; }

    public static TarjetaRuta Crear(RutaAdminDto asignada, string color, bool seleccionada, PosicionFurgonetaDto? desvio)
    {
        var ruta = asignada.Ruta;
        var total = ruta.Entregas.Count + asignada.Entregadas;
        var enCurso = ruta.Estado == "en_curso" && !asignada.Terminada;
        var dia = ruta.Fecha == DateOnly.FromDateTime(DateTime.Today) ? "" : $" · {ruta.Fecha:dd/MM}";
        return new TarjetaRuta
        {
            IdRuta = ruta.Id,
            Repartidor = asignada.Repartidor,
            Furgoneta = $"Furgoneta {ruta.Matricula}{dia}",
            // "En curso" en verde de marca con texto lima; "Planificada" en el fondo suave; "Terminada" en gris
            Estado = asignada.Terminada ? "Terminada" : enCurso ? "En curso" : "Planificada",
            ColorEstado = ColorMaui.FromArgb(asignada.Terminada ? "#E3E8DE" : enCurso ? "#0F3D2E" : "#F3F6EF"),
            ColorTextoEstado = ColorMaui.FromArgb(enCurso ? "#C8F04B" : "#0F3D2E"),
            Progreso = total == 0 ? "Sin paquetes" : $"{asignada.Entregadas}/{total}",
            Avance = total == 0 ? 0 : (double)asignada.Entregadas / total,
            // El desvío es lo más urgente, así que va antes que cualquier otro aviso
            Aviso = desvio is not null ? $"⚠ {AdminMapaPage.TextoDesvio(desvio)}"
                : asignada.Terminada ? AvisoTerminada(asignada)
                : ruta.AvisoPlan ?? (ruta.Entregas.Count == 0 ? "Sin paquetes pendientes: no hay recorrido que dibujar" : ""),
            Color = ColorMaui.FromArgb(color),
            // La tarjeta elegida lleva un borde de su color; la desviada, uno del color de aviso
            ColorBorde = desvio is not null ? ColorMaui.FromArgb("#FF9A76")
                : seleccionada ? ColorMaui.FromArgb(color) : ColorMaui.FromArgb("#E3E8DE"),
            GrosorBorde = desvio is not null || seleccionada ? 2.5 : 1
        };
    }

    private static string AvisoTerminada(RutaAdminDto asignada)
    {
        if (asignada.Ruta.Entregas.Count > 0)
            return $"{asignada.Ruta.Entregas.Count} sin entregar";
        var sinPunto = asignada.Entregadas - asignada.Ruta.EntregasHechas.Count;
        return sinPunto > 0 ? $"{sinPunto} sin ubicación: no salen en el mapa" : "";
    }
}
