using System.Net;
using AmaSon.Shared.Dtos;
using Mapsui;
using Mapsui.Layers;
using Mapsui.Nts;
using Mapsui.Projections;
using Mapsui.Styles;
using Mapsui.Tiling;
using NetTopologySuite.Geometries;
using Color = Mapsui.Styles.Color;
using ColorMaui = Microsoft.Maui.Graphics.Color;

namespace AmaSonReparto.Pages;

// Mapa del administrador: todas las rutas actuales a la vez, cada repartidor con su color,
// y las furgonetas moviéndose en tiempo real (se pide su posición a la API cada pocos segundos).
public partial class AdminMapaPage : ContentPage, IQueryAttributable
{
    // Un color por ruta. El primero es el verde de marca; los demás se distinguen bien entre sí.
    private static readonly string[] ColoresRuta =
        ["#0F3D2E", "#2F6FDB", "#E0673A", "#8E44AD", "#1C9C74", "#C9A100", "#D6336C", "#5F6F68"];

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
    private int? _repartidorSeleccionado;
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
        _repartidorSeleccionado = _repartidorPedido;
        _repartidorPedido = null;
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

        var actual = _desviadas.FindIndex(posicion => posicion.IdRepartidor == _repartidorSeleccionado);
        Seleccionar(_desviadas[(actual + 1) % _desviadas.Count].IdRepartidor);
    }

    private void OnTarjetaTocada(object? sender, TappedEventArgs e)
    {
        if (e.Parameter is not TarjetaRuta tarjeta)
            return;

        // Tocar otra vez la misma tarjeta vuelve a enseñar todas las rutas
        Seleccionar(tarjeta.IdRepartidor == _repartidorSeleccionado ? null : tarjeta.IdRepartidor);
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
            _rutas = rutas;
            if (_repartidorSeleccionado is int id && !rutas.Any(ruta => ruta.IdRepartidor == id))
                _repartidorSeleccionado = null;

            ResumenLabel.Text = Resumen(rutas);
            Dibujar();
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

            _posiciones = posiciones;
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
        foreach (var posicion in _posiciones)
        {
            var indice = _rutas.FindIndex(ruta => ruta.IdRepartidor == posicion.IdRepartidor);
            if (indice < 0)
                continue;   // Ruta nueva que aún no está en el mapa: saldrá al recargar

            var apagada = _repartidorSeleccionado is not null && posicion.IdRepartidor != _repartidorSeleccionado;
            var marcador = new PointFeature(APunto(new(posicion.Latitud, posicion.Longitud)));
            marcador.Styles.Add(new ImageStyle
            {
                Image = "svg-content://" + SvgFurgoneta(ColoresRuta[indice % ColoresRuta.Length], posicion.Rumbo is not null,
                    posicion.DesviadoDesde is not null),
                SymbolRotation = posicion.Rumbo ?? 0,
                Opacity = apagada ? 0.4f : 1f
            });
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
            .Where(posicion => posicion.DesviadoDesde is not null && _rutas.Any(ruta => ruta.IdRepartidor == posicion.IdRepartidor))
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
            $"{posicion.IdRepartidor}:{Math.Round((posicion.DistanciaRuta ?? 0) / 50)}"));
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
            return "Ningún repartidor tiene una ruta asignada.";

        var pendientes = rutas.Sum(ruta => ruta.Ruta.Entregas.Count);
        var entregadas = rutas.Sum(ruta => ruta.Entregadas);
        return $"{Plural(rutas.Count, "ruta", "rutas")} · {Plural(pendientes, "pendiente", "pendientes")} · "
            + Plural(entregadas, "entregada", "entregadas");
    }

    private static string Plural(int numero, string uno, string varios) => $"{numero} {(numero == 1 ? uno : varios)}";

    private void Seleccionar(int? idRepartidor)
    {
        _repartidorSeleccionado = idRepartidor;
        Dibujar();
    }

    // ---- Dibujo ----

    private void Dibujar()
    {
        foreach (var capa in _capas)
            Mapa.Map.Layers.Remove(capa);
        _capas.Clear();

        CoordenadaDto? almacen = null;
        for (var i = 0; i < _rutas.Count; i++)
        {
            var asignada = _rutas[i];
            var color = ColoresRuta[i % ColoresRuta.Length];
            var seleccionada = asignada.IdRepartidor == _repartidorSeleccionado;
            // Con una ruta elegida, las demás se ven más claras para que destaque
            var apagada = _repartidorSeleccionado is not null && !seleccionada;

            var elementos = new List<IFeature>();
            if (asignada.Ruta.Plan is { } plan)
            {
                almacen ??= plan.Salida;
                if (plan.Trazado.Count >= 2)
                    elementos.Add(Linea(plan.Trazado, color, apagada ? 0.25f : 1f, seleccionada ? 7 : 5));

            }
            // Sin recorrido (por ejemplo, si falla el cálculo) se enseñan al menos las paradas localizadas
            elementos.AddRange((asignada.Ruta.Plan?.Paradas ?? asignada.Ruta.Localizadas).Select(parada =>
                (IFeature)Marcador(parada.Ubicacion, SvgParada(color), apagada ? 0.35f : 1f)));
            elementos.AddRange(asignada.Ruta.EntregasHechas.Select(entrega =>
                (IFeature)Marcador(new(entrega.Lat, entrega.Lon), SvgEntregado, apagada ? 0.35f : 1f)));

            if (elementos.Count == 0)
                continue;

            var capaRuta = new MemoryLayer($"Ruta de {asignada.Repartidor}") { Style = null, Features = elementos };
            _capas.Add(capaRuta);
        }

        // Las líneas apagadas primero y la elegida la última, para que quede encima
        foreach (var capa in _capas.OrderBy(capa => capa.Name == $"Ruta de {Seleccionada()?.Repartidor}"))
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

        // Las furgonetas, siempre encima de las rutas
        Mapa.Map.Layers.Remove(_capaFurgonetas);
        Mapa.Map.Layers.Add(_capaFurgonetas);
        DibujarFurgonetas();

        ActualizarTarjetas();
        VerTodasButton.IsVisible = _repartidorSeleccionado is not null;
        Mapa.Map.RefreshGraphics();
        Encuadrar();
    }

    private void ActualizarTarjetas()
    {
        var tarjetas = _rutas.Select((asignada, i) => TarjetaRuta.Crear(asignada, ColoresRuta[i % ColoresRuta.Length],
            asignada.IdRepartidor == _repartidorSeleccionado,
            _desviadas.FirstOrDefault(posicion => posicion.IdRepartidor == asignada.IdRepartidor))).ToList();
        BindableLayout.SetItemsSource(Tarjetas, tarjetas);
    }

    private RutaAdminDto? Seleccionada() =>
        _rutas.FirstOrDefault(ruta => ruta.IdRepartidor == _repartidorSeleccionado);

    // Encuadra la ruta elegida, o todas si no hay ninguna elegida
    private void Encuadrar()
    {
        if (Mapa.Width <= 0 || Mapa.Height <= 0)
            return;

        var rutas = Seleccionada() is { } elegida ? [elegida] : _rutas;
        var puntos = new List<MPoint>();
        foreach (var asignada in rutas)
        {
            if (asignada.Ruta.Plan is { } plan)
            {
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

    private static MPoint APunto(CoordenadaDto coordenada)
    {
        var (x, y) = SphericalMercator.FromLonLat(coordenada.Longitud, coordenada.Latitud);
        return new MPoint(x, y);
    }

    private static GeometryFeature Linea(IEnumerable<CoordenadaDto> puntos, string color, float opacidad, double grosor)
    {
        var linea = new GeometryFeature(new LineString(puntos
            .Select(APunto).Select(p => new Coordinate(p.X, p.Y)).ToArray()));
        var lapiz = new Pen(Color.FromString(color), grosor) { PenStrokeCap = PenStrokeCap.Round, StrokeJoin = StrokeJoin.Round };
        linea.Styles.Add(new VectorStyle { Line = lapiz, Outline = null, Opacity = opacidad });
        return linea;
    }

    private static PointFeature Marcador(CoordenadaDto coordenada, string svg, float opacidad)
    {
        var marcador = new PointFeature(APunto(coordenada));
        marcador.Styles.Add(new ImageStyle { Image = "svg-content://" + svg, Opacity = opacidad });
        return marcador;
    }

    // Furgoneta: círculo del color de su ruta con borde blanco y, si se sabe hacia dónde va,
    // una flecha lima apuntando hacia allí (el marcador se gira con el rumbo).
    // Si se ha salido de su ruta, lleva además un anillo grande del color de aviso.
    private static string SvgFurgoneta(string color, bool conRumbo, bool desviada) =>
        "<svg xmlns='http://www.w3.org/2000/svg' width='56' height='56' viewBox='0 0 56 56'>" +
        (desviada
            ? "<circle cx='28' cy='28' r='27' fill='#FF9A76' fill-opacity='0.35'/>" +
              "<circle cx='28' cy='28' r='23' fill='none' stroke='#FF9A76' stroke-width='4'/>"
            : "") +
        "<circle cx='28' cy='28' r='19' fill='#FFFFFF'/>" +
        $"<circle cx='28' cy='28' r='15.5' fill='{color}'/>" +
        (conRumbo
            ? "<polygon points='28,17 36.5,36 28,31.5 19.5,36' fill='#C8F04B'/>"
            : "<circle cx='28' cy='28' r='5.5' fill='#C8F04B'/>") +
        "</svg>";

    // Parada pendiente: círculo blanco con borde del color de la ruta
    private static string SvgParada(string color) =>
        "<svg xmlns='http://www.w3.org/2000/svg' width='22' height='22' viewBox='0 0 22 22'>" +
        $"<circle cx='11' cy='11' r='7.5' fill='#FFFFFF' stroke='{color}' stroke-width='4'/></svg>";

    // Entrega hecha: la misma marca que ve el repartidor
    private const string SvgEntregado =
        "<svg xmlns='http://www.w3.org/2000/svg' width='26' height='26' viewBox='0 0 30 30'>" +
        "<circle cx='15' cy='15' r='14' fill='#FFFFFF'/>" +
        "<circle cx='15' cy='15' r='11' fill='#C8F04B'/>" +
        "<polyline points='9.5,15.5 13.5,19.5 20.5,11' fill='none' stroke='#0F3D2E' stroke-width='3' stroke-linecap='round' stroke-linejoin='round'/></svg>";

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
    public int IdRepartidor { get; init; }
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
        var enCurso = ruta.Estado == "en_curso";
        return new TarjetaRuta
        {
            IdRepartidor = asignada.IdRepartidor,
            Repartidor = asignada.Repartidor,
            Furgoneta = $"Furgoneta {ruta.Matricula}",
            // "En curso" en verde de marca con texto lima; "Planificada" en el fondo suave
            Estado = enCurso ? "En curso" : "Planificada",
            ColorEstado = ColorMaui.FromArgb(enCurso ? "#0F3D2E" : "#F3F6EF"),
            ColorTextoEstado = ColorMaui.FromArgb(enCurso ? "#C8F04B" : "#0F3D2E"),
            Progreso = total == 0 ? "Sin paquetes" : $"{asignada.Entregadas}/{total}",
            Avance = total == 0 ? 0 : (double)asignada.Entregadas / total,
            // El desvío es lo más urgente, así que va antes que cualquier otro aviso
            Aviso = desvio is not null ? $"⚠ {AdminMapaPage.TextoDesvio(desvio)}"
                : ruta.AvisoPlan ?? (ruta.Entregas.Count == 0 ? "Sin paquetes pendientes: no hay recorrido que dibujar" : ""),
            Color = ColorMaui.FromArgb(color),
            // La tarjeta elegida lleva un borde de su color; la desviada, uno del color de aviso
            ColorBorde = desvio is not null ? ColorMaui.FromArgb("#FF9A76")
                : seleccionada ? ColorMaui.FromArgb(color) : ColorMaui.FromArgb("#E3E8DE"),
            GrosorBorde = desvio is not null || seleccionada ? 2.5 : 1
        };
    }
}
