using System.Net;
using AmaSonReparto.Servicios;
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

// Mapa del administrador: las rutas del día elegido (al abrirlo, hoy), cada una con su color (las terminadas, en tonos claros
// y con la línea discontinua), los puntos donde se ha dejado cada paquete (tócalos para ver sus datos)
// y, si el día es hoy, las furgonetas moviéndose en tiempo real (se pide su posición a la API cada pocos segundos).
public partial class AdminMapaPage : ContentPage, IQueryAttributable
{
    // Un color por ruta. El primero es el verde de marca; los demás se distinguen bien entre sí.
    private static readonly string[] ColoresRuta =
        ["#0F3D2E", "#2F6FDB", "#E0673A", "#8E44AD", "#1C9C74", "#C9A100", "#D6336C", "#5F6F68"];

    // Furgoneta que reparte hoy con una ruta de otro día
    private const string ColorOtroDia = "#5F6F68";

    // Las terminadas, en tonos claros: se distinguen entre sí y de las que están en marcha
    private static readonly string[] ColoresTerminada =
        ["#8DA0B8", "#D9A48F", "#B79AC8", "#8FBFAE", "#D3BC6A", "#DE9DB5", "#A3A3A3", "#9DB3E0"];

    // Tamaño de la marca de una entrega: una chincheta cuya punta está en el sitio exacto
    private const double AnchoMarca = 40;
    private const double AltoMarca = 50;

    // A cuántos píxeles del centro de la chincheta vale un toque (el ancho de un dedo)
    private const double RadioToque = 28;

    // Y a cuántos de la línea de una ruta
    private const double RadioLinea = 16;

    // Píxeles libres alrededor de una ruta al acercarse a ella
    private const double MargenRuta = 32;

    // Lado de la marca de un punto de recogida
    private const double LadoPunto = 36;

    // Margen del globo con los bordes
    private const double MargenGlobo = 8;

    // Cada cuánto se pregunta a la API dónde están las furgonetas
    private static readonly TimeSpan EsperaEntrePosiciones = EnvioPosiciones.Intervalo;

    private readonly List<MemoryLayer> _capas = [];
    private readonly MemoryLayer _capaPuntos = new("Puntos de recogida") { Style = null };
    private readonly MemoryLayer _capaFurgonetas = new("Furgonetas") { Style = null };
    private readonly IDispatcherTimer _temporizador;
    private readonly IDispatcherTimer _animacion;
    private readonly System.Diagnostics.Stopwatch _tiempo = new();
    private Dictionary<int, PosicionFurgonetaDto> _origen = [];
    private List<PosicionFurgonetaDto> _posiciones = [];
    private List<PosicionFurgonetaDto> _desviadas = [];   // Las que se han salido de su ruta
    private string _firmaTarjetas = "";
    private CancellationTokenSource? _pantalla;
    private bool _pidiendoPosiciones;
    private List<RutaAdminDto> _rutas = [];
    private CancellationTokenSource? _carga;
    private Dictionary<int, string> _colores = [];   // Color de cada ruta, por su id
    private DateOnly _fecha = Hoy;   // El día que se está viendo
    private List<PuntoAdminDto> _puntos = [];
    private List<Marca> _tocadas = [];   // Entregas y puntos de recogida bajo el último toque
    private int _tocada;
    private int? _rutaSeleccionada;
    private int? _repartidorPedido;   // El que llega desde la pestaña Repartidores

    public AdminMapaPage()
    {
        InitializeComponent();
        MostrarFecha();
        _temporizador = Dispatcher.CreateTimer();
        _temporizador.Interval = EsperaEntrePosiciones;
        _temporizador.Tick += async (_, _) => await ActualizarPosicionesAsync();

        _animacion = Dispatcher.CreateTimer();
        _animacion.Interval = TimeSpan.FromMilliseconds(50);
        _animacion.Tick += (_, _) =>
        {
            var t = Math.Min(1, _tiempo.Elapsed / EsperaEntrePosiciones);
            DibujarFurgonetas(t);
            if (t >= 1) _animacion.Stop();
        };

        var mapa = Mapa.Map;
        // El mismo fondo que el mapa del repartidor: OpenStreetMap "apagado" sobre el verde suave.
        mapa.BackColor = Color.FromString("#F3F6EF");
        var fondo = OpenStreetMap.CreateTileLayer("amaSon-Reparto");
        fondo.Opacity = 0.45f;
        mapa.Layers.Add(fondo);
        mapa.Layers.Add(_capaPuntos);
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
        _animacion.Stop();
        _pantalla?.Cancel();
        _pantalla?.Dispose();
        _pantalla = null;
        base.OnDisappearing();
    }

    private async void OnRecargarClicked(object? sender, EventArgs e) => await CargarAsync();

    // ---- Día que se ve ----

    private static DateOnly Hoy => DateOnly.FromDateTime(DateTime.Today);

    private bool EsHoy => _fecha == Hoy;

    private async void OnDiaAnteriorClicked(object? sender, EventArgs e) => await CambiarFechaAsync(_fecha.AddDays(-1));

    private async void OnDiaSiguienteClicked(object? sender, EventArgs e) => await CambiarFechaAsync(_fecha.AddDays(1));

    private async void OnHoyClicked(object? sender, EventArgs e) => await CambiarFechaAsync(Hoy);

    private async void OnFechaElegida(object? sender, DateChangedEventArgs e)
    {
        if (e.NewDate is DateTime elegida)
            await CambiarFechaAsync(DateOnly.FromDateTime(elegida));
    }

    private async Task CambiarFechaAsync(DateOnly fecha)
    {
        if (fecha == _fecha)
            return;

        PonerFecha(fecha);
        await CargarAsync();
        await ActualizarPosicionesAsync();
    }

    // Las rutas del día anterior se quitan ya, para que no se confundan con las del nuevo mientras carga
    private void PonerFecha(DateOnly fecha)
    {
        _fecha = fecha;
        MostrarFecha();
        _rutaSeleccionada = null;
        _animacion.Stop();
        _posiciones = [];
        MostrarEntregas([]);
        MostrarRutas([]);
    }

    private void MostrarFecha()
    {
        FechaPicker.Date = _fecha.ToDateTime(TimeOnly.MinValue);
        HoyButton.IsVisible = !EsHoy;
    }

    // Esconde los paneles o los vuelve a enseñar. El mapa no se mueve: sigue donde se estaba mirando
    private void OnSoloMapaClicked(object? sender, EventArgs e)
    {
        PanelFecha.IsVisible = PanelTarjetas.IsVisible = !PanelFecha.IsVisible;
        SoloMapaButton.Text = PanelFecha.IsVisible ? "Solo mapa" : "Mostrar paneles";
    }

    private void OnVerTodasClicked(object? sender, EventArgs e) => Seleccionar(null);

    private async void OnPaquetesClicked(object? sender, EventArgs e)
    {
        if (Seleccionada() is { } ruta)
            await Navigation.PushAsync(new PaquetesRutaPage(ruta));
    }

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
            _ = CargarPuntosAsync(carga.Token);
            // Desde Repartidores se abre la ruta actual de uno, que puede ser de otro día
            RutaRepartoDto? pedida = null;
            if (_repartidorPedido is int repartidor)
            {
                pedida = (await AdminClient.ObtenerRutasAsync(carga.Token))
                    .FirstOrDefault(ruta => ruta.IdRepartidor == repartidor)?.Ruta;
                carga.Token.ThrowIfCancellationRequested();
                _repartidorPedido = null;
                if (pedida is not null && pedida.Fecha != _fecha)
                {
                    PonerFecha(pedida.Fecha);
                    ResumenLabel.Text = "Cargando rutas…";
                }
            }

            var rutas = await AdminClient.ObtenerRutasDelDiaAsync(_fecha, carga.Token);
            carga.Token.ThrowIfCancellationRequested();
            MostrarEntregas([]);
            if (pedida is not null)
                _rutaSeleccionada = pedida.Id;
            MostrarRutas(rutas);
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

    // Los puntos de recogida son un añadido: si fallan, el mapa sigue con las rutas
    private async Task CargarPuntosAsync(CancellationToken cancellationToken)
    {
        try
        {
            var puntos = await AdminClient.ObtenerPuntosMapaAsync(cancellationToken);
            if (cancellationToken.IsCancellationRequested)
                return;

            _puntos = puntos;
            DibujarPuntos();
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException)
        {
        }
    }

    // Las terminadas, al final
    private void MostrarRutas(IReadOnlyCollection<RutaAdminDto> rutas)
    {
        _rutas = rutas.OrderBy(ruta => ruta.Terminada).ToList();
        _colores = Colorear(_rutas);
        if (!_colores.ContainsKey(_rutaSeleccionada ?? 0))
            _rutaSeleccionada = null;

        ResumenLabel.Text = Resumen(_rutas);
        Dibujar();
    }

    // ---- Furgonetas en tiempo real ----

    private async Task ActualizarPosicionesAsync()
    {
        var pantalla = _pantalla;
        if (pantalla is null || _pidiendoPosiciones || !EsHoy)
            return;

        _pidiendoPosiciones = true;
        try
        {
            var posiciones = await AdminClient.ObtenerPosicionesAsync(pantalla.Token);
            // Mientras llegaban se ha podido elegir otro día
            if (pantalla.IsCancellationRequested || !EsHoy)
                return;

            _temporizador.Interval = posiciones.Count == 0 ? TimeSpan.FromSeconds(2) : EsperaEntrePosiciones;
            _animacion.Stop();
            _origen = _posiciones.ToDictionary(p => p.IdRuta);
            _posiciones = posiciones;
            var mover = posiciones.Any(p => _origen.TryGetValue(p.IdRuta, out var a)
                && a.Simulada == p.Simulada && (a.Latitud != p.Latitud || a.Longitud != p.Longitud));
            DibujarFurgonetas(mover ? 0 : 1);
            if (mover)
            {
                _tiempo.Restart();
                _animacion.Start();
            }
        }
        catch (Exception) when (!pantalla.IsCancellationRequested && EsHoy)
        {
            // Sin conexión un momento: se deja la última posición y se vuelve a intentar en unos segundos
            _temporizador.Interval = TimeSpan.FromSeconds(2);
            DirectoLabel.Text = "Sin conexión: posiciones sin actualizar";
        }
        catch (Exception)
        {
            // Se ha salido de la pantalla o se está viendo otro día: ya no hacen falta
        }
        finally
        {
            _pidiendoPosiciones = false;
        }
    }

    private void DibujarFurgonetas(double t = 1)
    {
        var elementos = new List<IFeature>();
        var dibujadas = new List<MPoint>();
        var resolucion = Mapa.Map.Navigator.Viewport.Resolution;   // Metros del mapa que ocupa cada píxel
        foreach (var destino in _posiciones)
        {
            var posicion = t < 1 && _origen.TryGetValue(destino.IdRuta, out var a)
                ? Simulacion.Interpolar(a, destino, t) : destino;
            // Se ven todas las que están repartiendo, aunque su ruta empezara otro día y no esté en el mapa
            var color = _colores.GetValueOrDefault(posicion.IdRuta, ColorOtroDia);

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
        if (t > 0 && t < 1) return;
        MostrarDesvios();

        DirectoLabel.IsVisible = EsHoy;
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

        // Las tarjetas solo se rehacen si ha cambiado algo de los desvíos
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
            return "No hay rutas este día.";

        var pendientes = rutas.Where(ruta => !ruta.Terminada).Sum(ruta => ruta.Ruta.Entregas.Count);
        var entregadas = rutas.Sum(ruta => ruta.Entregadas);
        var terminadas = rutas.Count(ruta => ruta.Terminada);
        var atrasadas = rutas.Count(ruta => ruta.Ruta.Atrasada);
        var detalle = Plural(terminadas, "terminada", "terminadas")
            + (atrasadas > 0 ? $", {Plural(atrasadas, "atrasada", "atrasadas")}" : "");
        return $"{Plural(rutas.Count, "ruta", "rutas")} ({detalle}) · {Plural(pendientes, "pendiente", "pendientes")} · "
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

    // ---- Tocar el mapa ----

    // Algo que se puede tocar: una entrega hecha (con su ruta) o un punto de recogida
    private sealed record Marca(RutaAdminDto? Ruta, EntregaHechaDto? Entrega, PuntoAdminDto? Punto)
    {
        public CoordenadaDto Sitio => Entrega is not null
            ? new(Entrega.Lat, Entrega.Lon) : new(Punto!.Latitud!.Value, Punto.Longitud!.Value);

        // Píxeles del sitio a la punta del globo, para que no tape la marca
        public double Separacion => Entrega is not null ? AltoMarca + 2 : LadoPunto / 2 + 2;
    }

    // Lo primero, las entregas y los puntos de recogida cercanos al toque. Si no hay, la ruta que pase por ahí
    private void OnMapaTocado(object? sender, MapEventArgs e)
    {
        var resolucion = Mapa.Map.Navigator.Viewport.Resolution;
        // La chincheta queda por encima de su sitio: se compara con el centro del dibujo
        var toque = new MPoint(e.WorldPosition.X, e.WorldPosition.Y - AltoMarca / 2 * resolucion);
        var entregas = _rutas
            .Where(ruta => _rutaSeleccionada is null || ruta.Ruta.Id == _rutaSeleccionada)
            .SelectMany(ruta => ruta.Ruta.EntregasHechas.Select(entrega => new Marca(ruta, entrega, null)))
            .Select(marca => (Marca: marca, Distancia: APunto(marca.Sitio).Distance(toque)));
        var puntos = _puntos
            .Select(punto => new Marca(null, null, punto))
            .Select(marca => (Marca: marca, Distancia: APunto(marca.Sitio).Distance(e.WorldPosition)));

        var marcas = entregas.Concat(puntos)
            .Where(cercana => cercana.Distancia <= RadioToque * resolucion)
            .OrderBy(cercana => cercana.Distancia)
            .Select(cercana => cercana.Marca)
            .ToList();
        // Con el globo abierto, tocar fuera solo lo cierra
        var cerrar = marcas.Count == 0 && _tocadas.Count > 0;
        MostrarEntregas(marcas);
        if (marcas.Count == 0 && !cerrar && RutaCercana(e.WorldPosition, RadioLinea * resolucion) is int idRuta
            && idRuta != _rutaSeleccionada)
            Seleccionar(idRuta);
    }

    // La ruta cuya línea pasa más cerca (si hay varias juntas, la que está dibujada encima)
    private int? RutaCercana(MPoint toque, double maximo)
    {
        var punto = new NetTopologySuite.Geometries.Point(toque.X, toque.Y);
        int? cercana = null;
        foreach (var ruta in _rutas)
        {
            if (TrazadoDe(ruta) is not { } trazado)
                continue;

            var distancia = punto.Distance(ALinea(trazado));
            if (distancia < maximo)
                (cercana, maximo) = (ruta.Ruta.Id, distancia);
        }
        return cercana;
    }

    // Lo que se dibuja como línea: el recorrido por calles o, en una terminada que no lo tenga,
    // sus entregas unidas en línea recta
    private static IReadOnlyList<CoordenadaDto>? TrazadoDe(RutaAdminDto ruta) =>
        ruta.Ruta.Plan is { } plan
            ? plan.Trazado.Count >= 2 ? plan.Trazado : null
            : ruta.Terminada && ruta.Ruta.EntregasHechas.Count >= 2
                ? ruta.Ruta.EntregasHechas.Select(entrega => new CoordenadaDto(entrega.Lat, entrega.Lon)).ToArray()
                : null;

    // ---- Información de una entrega o de un punto de recogida ----

    private void MostrarEntregas(List<Marca> marcas)
    {
        _tocadas = marcas;
        _tocada = 0;
        MostrarEntrega();
    }

    private void MostrarEntrega()
    {
        EntregaGlobo.IsVisible = _tocadas.Count > 0;
        if (_tocadas.Count == 0)
            return;

        var marca = _tocadas[_tocada];
        if (marca is { Ruta: { } ruta, Entrega: { } entrega })
        {
            EscribirGlobo(_colores.GetValueOrDefault(ruta.Ruta.Id, ColoresRuta[0]),
                entrega.Tipo == TipoEntrega.PuntoRecogida ? "En punto de recogida" : "Entregado a domicilio",
                ConCodigoPostal(entrega.Destino, entrega.CodigoPostal),
                $"{entrega.Hora.ToLocalTime():dd/MM/yyyy · HH:mm}",
                string.IsNullOrEmpty(entrega.Destinatario) ? "" : $"Para {entrega.Destinatario}",
                $"{ruta.Repartidor} · Furgoneta {ruta.Ruta.Matricula}",
                $"Paquete {entrega.CodigoPedido}");
        }
        else if (marca.Punto is { } punto)
        {
            EscribirGlobo(ColoresRuta[0], punto.Nombre,
                ConCodigoPostal(punto.Direccion, punto.CodigoPostal),
                string.IsNullOrEmpty(punto.Horario) ? "" : $"Horario: {punto.Horario}",
                $"{Plural(punto.EnElPunto, "paquete", "paquetes")} en el punto · {punto.EnCamino} en camino",
                string.IsNullOrEmpty(punto.Telefono) ? "" : $"Teléfono: {punto.Telefono}",
                $"Punto de recogida {punto.CodigoQr}");
        }
        EntregaAproximada.IsVisible = marca.Entrega?.Aproximada == true;
        EntregaPedidoButton.IsVisible = marca.Entrega?.IdPedido is not null;
        EntregaSiguienteButton.IsVisible = _tocadas.Count > 1;
        EntregaSiguienteButton.Text = $"{_tocada + 1} de {_tocadas.Count}  ›";
        EncajarGlobo();
    }

    // Las líneas vacías no ocupan sitio
    private void EscribirGlobo(string color, string titulo, string direccion, string hora, string linea1, string linea2, string codigo)
    {
        EntregaPunto.Fill = new Microsoft.Maui.Controls.SolidColorBrush(ColorMaui.FromArgb(color));
        foreach (var (etiqueta, texto) in new[]
        {
            (EntregaTitulo, titulo), (EntregaDireccion, direccion), (EntregaHora, hora),
            (EntregaDestinatario, linea1), (EntregaRepartidor, linea2), (EntregaCodigo, codigo)
        })
        {
            etiqueta.Text = texto;
            etiqueta.IsVisible = texto != "";
        }
    }

    private static string ConCodigoPostal(string direccion, string? codigoPostal) =>
        string.IsNullOrEmpty(codigoPostal) ? direccion : $"{direccion}, {codigoPostal}";

    // Dónde cae en la pantalla la marca que se está enseñando
    private ScreenPosition PosicionMarca() =>
        Mapa.Map.Navigator.Viewport.WorldToScreen(APunto(_tocadas[_tocada].Sitio));

    // Pone el globo encima de la marca, centrado con ella
    private void ColocarGlobo()
    {
        if (_tocadas.Count == 0 || EntregaGlobo.Height <= 0)
            return;

        var marca = PosicionMarca();
        EntregaGlobo.TranslationX = marca.X - EntregaGlobo.Width / 2;
        EntregaGlobo.TranslationY = marca.Y - _tocadas[_tocada].Separacion - EntregaGlobo.Height;
    }

    // Si la marca está tan cerca de un borde que el globo no cabe, se mueve el mapa lo justo para que quepa
    private void EncajarGlobo()
    {
        if (_tocadas.Count == 0 || EntregaGlobo.Height <= 0)
            return;

        var marca = PosicionMarca();
        var medio = EntregaGlobo.Width / 2 + MargenGlobo;
        var alto = Cabecera.Y + Cabecera.Height + MargenGlobo + EntregaGlobo.Height + _tocadas[_tocada].Separacion;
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
        if (_tocadas.Count > 0 && _tocadas[_tocada].Entrega?.IdPedido is int idPedido)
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
            }
            if (TrazadoDe(asignada) is { } trazado)
                elementos.Add(Linea(trazado, color, apagada ? 0.25f : 1f, seleccionada ? 7 : 5, asignada.Terminada));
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

        // Los puntos de recogida y las entregas, encima de todas las líneas para que ninguna las tape
        Mapa.Map.Layers.Remove(_capaPuntos);
        Mapa.Map.Layers.Add(_capaPuntos);
        var capaEntregas = new MemoryLayer("Entregas") { Style = null, Features = [.. entregas, .. entregasElegidas] };
        _capas.Add(capaEntregas);
        Mapa.Map.Layers.Add(capaEntregas);

        // Las furgonetas, siempre encima de las rutas
        Mapa.Map.Layers.Remove(_capaFurgonetas);
        Mapa.Map.Layers.Add(_capaFurgonetas);
        DibujarFurgonetas();

        ActualizarTarjetas();
        VerTodasButton.IsVisible = PaquetesButton.IsVisible = _rutaSeleccionada is not null;
        Mapa.Map.RefreshGraphics();
        // Si se está leyendo una entrega, no se le mueve el mapa
        if (_tocadas.Count == 0)
            Encuadrar();
    }

    private void DibujarPuntos()
    {
        _capaPuntos.Features = _puntos
            .Select(punto => (IFeature)Marcador(new(punto.Latitud!.Value, punto.Longitud!.Value), SvgPunto, 1f)).ToList();
        Mapa.Map.RefreshGraphics();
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

    // Encuadra la ruta elegida o, si no hay ninguna, todas las del día
    private void Encuadrar()
    {
        if (Mapa.Width <= 0 || Mapa.Height <= 0)
            return;

        List<RutaAdminDto> rutas = Seleccionada() is { } elegida ? [elegida] : _rutas;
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

        // La parte del mapa que se ve: la que queda entre la cabecera y las tarjetas de abajo
        var arriba = Math.Max(0, Cabecera.Y + Cabecera.Height);
        var abajo = Pie.Height > 0 ? Pie.Y : Mapa.Height;
        if (abajo - arriba < 150)
            (arriba, abajo) = (0, Mapa.Height);   // Ventana muy baja: no hay hueco entre las dos

        // Un margen alrededor, y más por arriba, para que quepan enteras las marcas
        var caja = new MRect(puntos.Min(p => p.X), puntos.Min(p => p.Y), puntos.Max(p => p.X), puntos.Max(p => p.Y));
        var resolucion = Math.Max(1, Math.Max(
            caja.Width / Math.Max(50, Mapa.Width - 2 * MargenRuta),
            caja.Height / Math.Max(50, abajo - arriba - MargenRuta - AltoMarca)));
        var centro = (arriba + AltoMarca + abajo - MargenRuta) / 2;   // Dónde tiene que quedar el centro de la ruta
        Mapa.Map.Navigator.CenterOnAndZoomTo(
            new MPoint(caja.Centroid.X, caja.Centroid.Y + (centro - Mapa.Height / 2) * resolucion), resolucion,
            _rutas.Count > 0 && Seleccionada() is not null ? 400 : 0);
    }

    private static MPoint APunto(CoordenadaDto coordenada)
    {
        var (x, y) = SphericalMercator.FromLonLat(coordenada.Longitud, coordenada.Latitud);
        return new MPoint(x, y);
    }

    private static LineString ALinea(IEnumerable<CoordenadaDto> puntos) =>
        new(puntos.Select(APunto).Select(p => new Coordinate(p.X, p.Y)).ToArray());

    private static GeometryFeature Linea(IEnumerable<CoordenadaDto> puntos, string color, float opacidad, double grosor, bool discontinua)
    {
        var linea = new GeometryFeature(ALinea(puntos));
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
        Text = $"{posicion.Repartidor.Split(' ')[0]} · {posicion.Matricula}{(posicion.Simulada ? " · SIM" : "")}",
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

    // Punto de recogida: una tienda sobre un cuadrado lima, para no confundirla con el almacén
    private static readonly string SvgPunto =
        $"<svg xmlns='http://www.w3.org/2000/svg' width='{LadoPunto}' height='{LadoPunto}' viewBox='0 0 36 36'>" +
        "<rect x='1' y='1' width='34' height='34' rx='9' fill='#0F3D2E'/>" +
        "<rect x='3' y='3' width='30' height='30' rx='7.5' fill='#C8F04B'/>" +
        "<path d='M8 16 L10.5 9 L25.5 9 L28 16 Z M10 18 L26 18 L26 27 L10 27 Z' fill='#0F3D2E'/>" +
        "<rect x='15.5' y='20.5' width='5' height='6.5' fill='#C8F04B'/></svg>";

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
    public string Detalle { get; init; } = "";   // "En curso · 1234ABC"
    public ColorMaui ColorDetalle { get; init; } = Colors.Transparent;
    public string Progreso { get; init; } = "";
    public double Avance { get; init; }   // De 0 a 1, para la barra
    public string Aviso { get; init; } = "";
    public bool HayAviso => Aviso != "";
    public ColorMaui Color { get; init; } = Colors.Transparent;
    public Microsoft.Maui.Controls.Brush Pincel => new Microsoft.Maui.Controls.SolidColorBrush(Color);
    public ColorMaui ColorBorde { get; init; } = Colors.Transparent;
    public double GrosorBorde { get; init; }

    public static TarjetaRuta Crear(RutaAdminDto asignada, string color, bool seleccionada, PosicionFurgonetaDto? desvio)
    {
        var ruta = asignada.Ruta;
        var total = ruta.Entregas.Count + asignada.Entregadas;
        var enCurso = ruta.Estado == "en_curso" && !asignada.Terminada;
        var estado = asignada.Terminada ? "Terminada" : ruta.Atrasada ? $"Atrasada {ruta.Fecha:dd/MM}" : enCurso ? "En curso" : "Planificada";
        return new TarjetaRuta
        {
            IdRuta = ruta.Id,
            Repartidor = asignada.Repartidor,
            Detalle = $"{estado} · {ruta.Matricula}",
            ColorDetalle = (ColorMaui)Application.Current!.Resources[ruta.Atrasada ? "Error" : "TextoSuave"],
            Progreso = total == 0 ? "Sin paquetes" : $"{asignada.Entregadas}/{total}",
            Avance = total == 0 ? 0 : (double)asignada.Entregadas / total,
            // El desvío es lo más urgente, así que va antes que cualquier otro aviso
            Aviso = desvio is not null ? $"⚠ {AdminMapaPage.TextoDesvio(desvio)}"
                : asignada.Terminada ? AvisoTerminada(asignada)
                : ruta.AvisoPlan ?? (ruta.Entregas.Count == 0 ? "Sin paquetes pendientes: no hay recorrido que dibujar" : ""),
            Color = ColorMaui.FromArgb(color),
            // La tarjeta elegida lleva un borde de su color; la desviada, uno del color de aviso
            ColorBorde = desvio is not null ? ColorMaui.FromArgb("#FF9A76")
                : seleccionada ? ColorMaui.FromArgb(color) : ColorMaui.FromArgb("#E2E8DE"),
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
