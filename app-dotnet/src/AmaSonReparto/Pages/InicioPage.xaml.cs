using System.Globalization;
using AmaSon.Shared.Dtos;
using Mapsui;
using Mapsui.Layers;
using Mapsui.Projections;
using Mapsui.Tiling;

namespace AmaSonReparto.Pages;

public partial class InicioPage : ContentPage
{
    private readonly MemoryLayer _trazado = new("Trazado") { Style = null };
    private readonly MemoryLayer _recorrido = new("Recorrido") { Style = null };
    private CancellationTokenSource? _pantalla;
    private RutaRepartoDto? _ruta;
    private bool _ocupado;

    public InicioPage()
    {
        InitializeComponent();
        var fondo = OpenStreetMap.CreateTileLayer("amaSon-Reparto");
        fondo.Opacity = 0.8f;
        Mapa.Map.Layers.Add(fondo);
        Mapa.Map.Layers.Add(_trazado);
        Mapa.Map.Layers.Add(_recorrido);
        Mapa.Map.ViewportInitialized += (_, _) => Encuadrar();
        Mapa.SizeChanged += (_, _) => Encuadrar();
        SizeChanged += (_, _) => DetalleScroll.MaximumHeightRequest = Math.Max(100, Height * .62);
    }

    internal async Task RefrescarRutaAsync()
    {
        if (Hoja.IsVisible && !Vista.IsVisible) return;
        await Ejecutar(async token =>
        {
            var anteriores = _ruta?.Visitas;
            var planAnterior = _ruta?.Plan;
            var locales = _ruta?.Localizadas;
            var avisoAnterior = _ruta?.AvisoPlan;
            await Cargar(token, silenciosa: true);
            if (anteriores != null && _ruta != null && anteriores.SequenceEqual(_ruta.Visitas)
                && avisoAnterior == _ruta.AvisoPlan
                && (locales ?? []).SequenceEqual(_ruta.Localizadas)
                && planAnterior?.Segundos == _ruta.Plan?.Segundos
                && (planAnterior?.Paradas ?? []).SequenceEqual(_ruta.Plan?.Paradas ?? [])
                && (planAnterior?.Trazado ?? []).SequenceEqual(_ruta.Plan?.Trazado ?? [])) return;
            if (!Vista.IsVisible) return;
            if (_ruta?.Visitas.Count > 0) VerRecorrido(this, EventArgs.Empty);
            else Cerrar(this, EventArgs.Empty);
        });
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _pantalla = new();
        _ruta = null;
        Panel.IsVisible = SinRuta.IsVisible = Problema.IsVisible = false;
        SinLeer.IsVisible = Recorrido.IsVisible = false;
        Cerrar(this, EventArgs.Empty);
        var nombre = Preferences.Get("nombre", "").Trim().Split(' ')[0];
        Saludo.Text = nombre.Length == 0 ? "Hola" : $"Hola, {nombre}";
        var fecha = DateTime.Now.ToString("dddd, d 'de' MMMM", CultureInfo.GetCultureInfo("es-ES"));
        Fecha.Text = char.ToUpper(fecha[0]) + fecha[1..];
        await Ejecutar(Cargar);
    }

    protected override void OnDisappearing()
    {
        _pantalla?.Cancel();
        _pantalla?.Dispose();
        _pantalla = null;
        _ocupado = false;
        base.OnDisappearing();
    }

    private async Task Ejecutar(Func<CancellationToken, Task> tarea)
    {
        if (_ocupado || _pantalla is null) return;
        var pantalla = _pantalla;
        var token = pantalla.Token;
        _ocupado = true;
        try
        {
            await tarea(token);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            if (token.IsCancellationRequested) return;
            if (ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.Unauthorized })
            {
                Panel.IsVisible = false;
                _ruta = null;
                await Shell.Current.GoToAsync("//login");
                return;
            }
            Error.Text = (_ruta == null ? "" : "Datos sin actualizar. ") + RutaRepartoClient.MensajeError(ex);
            Problema.IsVisible = true;
        }
        finally
        {
            if (_pantalla == pantalla)
            {
                _ocupado = false;
                Espera.IsVisible = Espera.IsRunning = false;
                Panel.IsEnabled = true;
            }
        }
    }

    private Task Cargar(CancellationToken token) => Cargar(token, false);

    private async Task Cargar(CancellationToken token, bool silenciosa)
    {
        Espera.IsVisible = Espera.IsRunning = !silenciosa && !Refrescar.IsRefreshing;
        Panel.IsEnabled = silenciosa;
        Problema.IsVisible = false;
        var actual = await RutaRepartoClient.ObtenerRutaActualAsync(token);
        token.ThrowIfCancellationRequested();
        _ruta = actual;
        SinRuta.IsVisible = actual is null;
        Panel.IsVisible = actual is not null;
        if (actual is not null) Mostrar(actual);
        else SinLeer.IsVisible = Recorrido.IsVisible = false;
    }

    private static string Duracion(TimeSpan t) => $"{(int)t.TotalHours:00} h {t.Minutes:00} min";

    private void Mostrar(RutaRepartoDto r)
    {
        var visitas = r.Visitas;
        var planificada = r.Estado == "planificada";
        var fin = r.Estado == "finalizada" || (!planificada && visitas.Count == 0);
        var hechos = r.EntregadosPrevios + r.EntregasHechas.Count;
        var quedan = visitas.Count;
        var recogidas = r.Devoluciones.Count(d => d.Recogida);
        var pendientes = r.Devoluciones.Count - recogidas;
        var total = r.Total + r.Devoluciones.Count;
        var gestionados = hechos + r.Cancelados + recogidas;
        var avance = total == 0 ? 0 : (double)gestionados / total;
        Recogidas.Text = recogidas.ToString();
        PorRecoger.Text = pendientes.ToString();
        Numero.Text = $"Ruta #{r.Id:D4}";
        Estado.Text = planificada ? "Planificada" : fin ? "Sin pendientes" : "En curso";
        Hechos.Text = hechos.ToString();
        Pendientes.Text = r.Entregas.Count.ToString();
        Cancelados.Text = r.Cancelados.ToString();
        Porcentaje.Text = $"{avance * 100:0} %";
        Progreso.Text = $"{gestionados} de {total} tareas gestionadas";
        Distancia.Text = r.Plan is { } plan ? $"{plan.Metros / 1000:N1} km {(planificada ? "totales" : "restantes")}" : r.Matricula;
        this.AbortAnimation("avance");
        new Animation(v => Barra.Progress = v, Barra.Progress, avance)
            .Commit(this, "avance", length: 420, easing: Easing.CubicOut);
        SinLeer.IsVisible = HayRecogidasNuevas(r) || !string.IsNullOrEmpty(r.AvisoPlan) && Preferences.Get(ClaveAvisos(r), "") != r.AvisoPlan;
        SemanticProperties.SetDescription(Campana, SinLeer.IsVisible ? "Avisos sin leer" : "Avisos");
        AvisoPlan.Text = r.AvisoPlan;
        AvisoPlan.IsVisible = !string.IsNullOrEmpty(r.AvisoPlan);
        Recorrido.IsVisible = quedan > 0;
        Accion.Text = fin ? "Ver resumen" : planificada ? "Comenzar ruta" : "Continuar ruta";
        Accion.IsEnabled = !planificada || quedan > 0;
        Accion.ImageSource = quedan > 0 ? "inicio_navegar.png" : null;
        IconoParada.Source = quedan > 0 || planificada ? "inicio_destino.png" : "inicio_fin.png";
        DatosParada.IsVisible = quedan > 0;
        if (visitas.FirstOrDefault() is { } primera)
        {
            var portal = visitas.Where(e => e.Direccion == primera.Direccion && e.CodigoPostal == primera.CodigoPostal).ToArray();
            var cantidad = portal.Length;
            var retiros = portal.Count(e => e.IdPaquete < 0);
            Siguiente.Text = planificada ? "PRIMERA PARADA" : "PRÓXIMA PARADA";
            Direccion.Text = primera.Direccion;
            Detalle.Text = (primera.IdPaquete < 0 ? "Recoger devolución · " : "") + $"{primera.CodigoPostal} · " +
                (primera.Tipo == TipoEntrega.Cliente ? "Domicilio" : "Punto de recogida");
            Paquetes.Text = retiros == cantidad ? (cantidad == 1 ? "1 recogida" : $"{cantidad} recogidas")
                : retiros > 0 ? $"{cantidad - retiros} ent. · {retiros} rec."
                : cantidad == 1 ? "1 entrega" : $"{cantidad} entregas";
            GrupoTramo.IsVisible = r.Plan?.MetrosPrimera > 0;
            GrupoMinutos.IsVisible = r.Plan?.SegundosPrimera > 0;
            if (r.Plan is { } p)
            {
                Tramo.Text = p.MetrosPrimera < 1000 ? $"{p.MetrosPrimera:0} m" : $"{p.MetrosPrimera / 1000:N1} km";
                Minutos.Text = $"{Math.Ceiling(p.SegundosPrimera / 60)} min";
            }
        }
        else
        {
            Siguiente.Text = planificada ? "PREPARACIÓN" : "FIN DEL REPARTO";
            Direccion.Text = planificada ? "Sin paquetes asignados" : "Reparto completado";
            Detalle.Text = planificada ? "Actualiza cuando te asignen paquetes." :
                $"{hechos} entregados · {recogidas} recogidas";
        }
    }

    private static string ClaveAvisos(RutaRepartoDto r) =>
        $"avisos-{Preferences.Get("email", "")}-{r.Id}-{r.Fecha:yyyyMMdd}";

    private static bool HayRecogidasNuevas(RutaRepartoDto ruta) =>
        ruta.Devoluciones.Any(d => !d.Recogida && !Preferences.Get($"{ClaveAvisos(ruta)}-leida-{d.Id}", false));

    private static MPoint Punto(CoordenadaDto c)
    {
        var (x, y) = SphericalMercator.FromLonLat(c.Longitud, c.Latitud);
        return new MPoint(x,y);
    }

    private static string Pin(int numero, bool recogida)
    {
        var color = recogida ? "#853A11" : "#075441";
        var tamano = numero < 10 ? 17 : numero < 100 ? 14 : 11;
        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" width="36" height="36" viewBox="0 0 36 36">
              <circle cx="18" cy="18" r="16" stroke="white" stroke-width="3" fill="{color}"/>
              <text x="18" y="23" text-anchor="middle" font-family="sans-serif" font-size="{tamano}" font-weight="bold" fill="white">{numero}</text>
            </svg>
            """;
    }

    private void Encuadrar()
    {
        if (_ruta is not { } ruta || Mapa.Width <= 0 || Mapa.Height <= 0) return;
        var puntos = (ruta.Plan?.Trazado ?? []).Concat((ruta.Plan?.Paradas ?? ruta.Localizadas)
            .Select(p => p.Ubicacion)).Select(Punto).ToArray();
        if (puntos.Length == 0) return;
        var caja = new MRect(puntos.Min(p => p.X), puntos.Min(p => p.Y), puntos.Max(p => p.X), puntos.Max(p => p.Y));
        Mapa.Map.Navigator.ZoomToBox(caja.Grow(caja.Width * .12 + 30, caja.Height * .25 + 30), MBoxFit.Fit);
    }

    private async void VerPedidos(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: string filtro } || _ruta == null) return;
        await Ejecutar(_ => Shell.Current.GoToAsync("//pedidos", new ShellNavigationQueryParameters
        {
            ["filtro"] = filtro
        }));
    }

    private async void Actualizar(object? sender, EventArgs e)
    {
        try { await Ejecutar(Cargar); }
        finally { Refrescar.IsRefreshing = false; }
    }

    private async void Actuar(object? sender, EventArgs e) => await Ejecutar(async token =>
    {
        if (_ruta is not { } r) return;
        if (r.Visitas.Count == 0)
        {
            await DisplayAlertAsync($"Ruta #{r.Id:D4}", $"{r.Matricula} · {r.Fecha:dd/MM/yyyy}\n{Progreso.Text}\n{Hechos.Text} entregados · {Cancelados.Text} cancelados · {Recogidas.Text} recogidas", "Cerrar");
            return;
        }
        // La salida queda guardada en la base de datos: logística y el punto de recogida la ven al momento.
        if (r.Estado == "planificada")
        {
            Espera.IsVisible = Espera.IsRunning = true;
            if (await RutaRepartoClient.ComenzarRutaAsync(r.Id) is { } error)
            {
                token.ThrowIfCancellationRequested();
                await DisplayAlertAsync("No se puede comenzar la ruta", error, "Cerrar");
                return;
            }
        }
        token.ThrowIfCancellationRequested();
        await Shell.Current.GoToAsync("//mapa", new ShellNavigationQueryParameters
        {
            ["paquete"] = r.Visitas[0].IdPaquete
        });
    });

    private async void VerHistorial(object? sender, EventArgs e) => await Ejecutar(async token =>
    {
        Espera.IsVisible = Espera.IsRunning = true;
        var historial = await RutaRepartoClient.HistorialAsync(token) ?? [];
        token.ThrowIfCancellationRequested();
        Abrir("Historial y estadísticas", historial.Length == 0
            ? "Aún no hay rutas finalizadas."
            : $"Últimas rutas ({historial.Length}) · {historial.Sum(r => r.Entregados)} entregados · {historial.Sum(r => r.Cancelados)} cancelados");
        foreach (var r in historial)
            Fila($"{r.Fecha:dd/MM/yyyy} · Ruta #{r.Id:D4}",
                $"{r.Matricula} · {r.Entregados} entregados · {r.Cancelados} cancelados");
    });

    private void Abrir(string titulo, string descripcion)
    {
        TituloHoja.Text = titulo;
        Descripcion.Text = descripcion;
        Vista.IsVisible = false;
        Filas.Clear();
        Refrescar.IsEnabled = false;
        Hoja.IsVisible = true;
        _ = DetalleScroll.ScrollToAsync(0, 0, false);
    }

    private void Fila(string titulo, string detalle)
    {
        Filas.Add(new BoxView { Color = Color.FromArgb("#E3E8DE"), HeightRequest = 1 });
        var contenido = new VerticalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center };
        contenido.Add(new Label { Text = titulo, FontFamily = "BricolageBold", FontSize = 15 });
        contenido.Add(new Label { Text = detalle, TextColor = Color.FromArgb("#5F6F68"), FontSize = 13 });
        Filas.Add(contenido);
    }

    private void Cerrar(object? sender, EventArgs e)
    {
        Hoja.IsVisible = false;
        Vista.IsVisible = false;
        Refrescar.IsEnabled = true;
    }

    protected override bool OnBackButtonPressed()
    {
        if (!Hoja.IsVisible) return base.OnBackButtonPressed();
        Cerrar(this, EventArgs.Empty);
        return true;
    }

    private void VerAvisos(object? sender, EventArgs e)
    {
        var r = _ruta;
        Abrir("Avisos", r?.AvisoPlan ?? "Sin avisos de planificación.");
        if (r?.AvisoPlan != null) Preferences.Set(ClaveAvisos(r), r.AvisoPlan);
        if (r != null)
        {
            foreach (var d in r.Devoluciones.Where(d => !d.Recogida))
            {
                Fila($"Recoger devolución #{d.Id}", $"{d.Direccion} · {d.CodigoPostal}");
                Preferences.Set($"{ClaveAvisos(r)}-leida-{d.Id}", true);
            }
        }
        SinLeer.IsVisible = false;
        SemanticProperties.SetDescription(Campana, "Avisos");
    }

    private void VerRecorrido(object? sender, EventArgs e)
    {
        if (_ruta is not { } r) return;
        var grupos = r.Visitas.GroupBy(e => (e.Direccion, e.CodigoPostal)).ToArray();
        var detalle = $"{r.Matricula} · {r.Fecha:dd/MM/yyyy} · {grupos.Length} " +
            (grupos.Length == 1 ? "parada pendiente" : "paradas pendientes");
        if (r.Plan is { } plan)
        {
            var tiempo = TimeSpan.FromSeconds(plan.Segundos);
            detalle += $"\n{plan.Metros / 1000:N1} km · {Duracion(tiempo)} de conducción";
            if (r.Estado == "en_curso") detalle += $"\nFin estimado sin paradas · {DateTime.Now + tiempo:HH:mm}";
        }
        if (r.Plan is null) detalle += r.Localizadas.Count > 0
            ? "\nSin trazado. Se muestran las ubicaciones disponibles."
            : "\n" + (r.AvisoPlan ?? "No hay ubicaciones disponibles.");
        else if (r.Devoluciones.Any(d => !d.Recogida)) detalle += "\nVerde · Entrega     Naranja · Recogida";
        Abrir("Recorrido", detalle);
        var puntos = (r.Plan?.Paradas ?? r.Localizadas).DistinctBy(p => p.IdPaquete).ToDictionary(p => p.IdPaquete);
        var marcas = new List<IFeature>();
        int numero = 0;
        foreach (var grupo in grupos)
        {
            numero++;
            var recogidas = grupo.Count(e => e.IdPaquete < 0);
            var entregas = grupo.Count() - recogidas;
            var partes = new List<string> { grupo.Key.CodigoPostal };
            if (entregas > 0) partes.Add(entregas == 1 ? "1 entrega" : $"{entregas} entregas");
            if (recogidas > 0) partes.Add(recogidas == 1 ? "1 recogida" : $"{recogidas} recogidas");
            if (grupo.Select(v => puntos.GetValueOrDefault(v.IdPaquete)).FirstOrDefault(p => p != null) is { } punto)
            {
                marcas.Add(MapaPage.Marcador(Punto(punto.Ubicacion), Pin(numero, recogidas > 0)));
                if (!punto.DestinoExacto) partes.Add("Ubicación aproximada");
            }
            else partes.Add("Sin ubicación");
            Fila($"{numero}. {grupo.Key.Direccion}", string.Join(" · ", partes));
        }
        if (marcas.Count > 0)
        {
            _trazado.Features = r.Plan is { Trazado.Count: >= 2 } trazado
                ? [MapaPage.Linea(trazado.Trazado.Select(Punto).ToArray())] : [];
            _trazado.DataHasChanged();
            Vista.IsVisible = true;
            _recorrido.Features = marcas;
            _recorrido.DataHasChanged();
            Encuadrar();
        }
    }
}
