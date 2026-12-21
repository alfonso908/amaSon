using System.Globalization;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class InicioPage : ContentPage
{
    private CancellationTokenSource? _pantalla;
    private RutaRepartoDto? _ruta;
    private bool _ocupado;

    public InicioPage()
    {
        InitializeComponent();
        SizeChanged += (_, _) => DetalleScroll.MaximumHeightRequest = Math.Max(100, Height * .62);
    }

    internal async Task RefrescarRutaAsync()
    {
        if (Hoja.IsVisible) return;
        await Ejecutar(token => Cargar(token, silenciosa: true));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _pantalla = new();
        _ruta = null;
        Panel.IsVisible = SinRuta.IsVisible = Problema.IsVisible = false;
        SinLeer.IsVisible = false;
        Cerrar(this, EventArgs.Empty);
        var nombre = Preferences.Get("nombre", "").Trim().Split(' ')[0];
        var fecha = DateTime.Now.ToString("dddd, d 'de' MMMM", CultureInfo.GetCultureInfo("es-ES"));
        Saludo.Text = (nombre.Length == 0 ? "Hola" : $"Hola, {nombre}") + $". Hoy es {fecha}.";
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
            Error.Texto = (_ruta == null ? "" : "Datos sin actualizar. ") + RutaRepartoClient.MensajeError(ex);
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
        else SinLeer.IsVisible = false;
    }

    private void Mostrar(RutaRepartoDto r)
    {
        var visitas = r.Visitas;
        var planificada = r.Estado == "planificada";
        var fin = r.Estado == "finalizada" || (!planificada && visitas.Count == 0);
        // En la calle y sin nada pendiente: queda volver al almacén
        var vuelta = r.Estado == "en_curso" && visitas.Count == 0;
        var hechos = r.EntregadosPrevios + r.EntregasHechas.Count;
        var quedan = visitas.Count;
        var recogidas = r.Devoluciones.Count(d => d.Recogida);
        var pendientes = r.Devoluciones.Count - recogidas;
        var total = r.Total + r.Devoluciones.Count;
        var gestionados = hechos + r.Cancelados + recogidas;
        var avance = total == 0 ? 0 : (double)gestionados / total;
        Recogidas.Text = recogidas.ToString();
        PorRecoger.Text = pendientes.ToString();
        Numero.Text = $"Ruta {r.Id}";
        Estado.Estado = r.Atrasada ? "atrasado" : planificada ? "planificada" : fin ? "finalizada" : "en_curso";
        Estado.Texto = r.Atrasada ? $"Atrasada · {r.Fecha:dd/MM}" : planificada ? "Planificada" : fin ? "Sin pendientes" : "En curso";
        Hechos.Text = hechos.ToString();
        Pendientes.Text = r.Entregas.Count.ToString();
        Cancelados.Text = r.Cancelados.ToString();
        Porcentaje.Text = $"{avance * 100:0} %";
        Progreso.Text = $"{gestionados} de {total} paradas hechas";
        Distancia.Text = $"Vehículo {r.Matricula}." +
            (r.Plan is { } plan ? $" {(planificada ? "Recorrido de" : "Quedan")} {plan.Metros / 1000:N1} km." : "");
        this.AbortAnimation("avance");
        new Animation(v => Barra.Progress = v, Barra.Progress, avance)
            .Commit(this, "avance", length: 420, easing: Easing.CubicOut);
        SinLeer.IsVisible = HayRecogidasNuevas(r) || !string.IsNullOrEmpty(r.AvisoPlan) && Preferences.Get(ClaveAvisos(r), "") != r.AvisoPlan;
        SemanticProperties.SetDescription(Campana, SinLeer.IsVisible ? "Avisos sin leer" : "Avisos");
        AvisoPlan.Texto = string.Join("\n", new[]
        {
            r.Atrasada ? $"Es la ruta del {r.Fecha:dd/MM}. El recorrido se ha rehecho con lo que falta." : null,
            r.NombreBase is { } baseRuta ? $"Base de la furgoneta · {baseRuta}" : null,
            r.AvisoPlan
        }.Where(aviso => !string.IsNullOrEmpty(aviso)));
        AvisoPlan.IsVisible = AvisoPlan.Texto != "";
        Accion.Text = vuelta ? (r.NombreBase is null ? "Volver al almacén" : "Volver a la base")
            : fin ? "Ver resumen" : planificada ? "Empezar la ruta" : "Seguir la ruta";
        EscanearButton.IsVisible = quedan > 0;
        Accion.IsEnabled = !planificada || quedan > 0;
        Accion.ImageSource = quedan > 0 || vuelta ? "inicio_navegar.png" : null;
        DatosParada.IsVisible = quedan > 0;
        if (visitas.FirstOrDefault() is { } primera)
        {
            var portal = visitas.Where(e => e.Direccion == primera.Direccion && e.CodigoPostal == primera.CodigoPostal).ToArray();
            var cantidad = portal.Length;
            var retiros = portal.Count(e => e.IdPaquete < 0);
            Siguiente.Text = planificada ? "Primera parada" : "Siguiente parada";
            Direccion.Text = primera.Direccion;
            Detalle.Text = primera.EsCarga ? $"Cargar paquetes · {primera.CodigoPostal}" :
                (primera.IdPaquete < 0 ? "Recoger devolución · " : "") + $"{primera.CodigoPostal} · " +
                (primera.Tipo == TipoEntrega.Cliente ? "Domicilio" : "Punto de recogida");
            Paquetes.Text = primera.EsCarga ? (cantidad == 1 ? "1 paquete para cargar" : $"{cantidad} paquetes para cargar")
                : retiros == cantidad ? (cantidad == 1 ? "1 recogida" : $"{cantidad} recogidas")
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
            Siguiente.Text = planificada ? "Preparación" : "Fin del reparto";
            Direccion.Text = planificada ? "Sin paquetes asignados" : "Reparto completado";
            Detalle.Text = planificada ? "Actualiza cuando te asignen paquetes." :
                $"{hechos} entregados · {recogidas} recogidas"
                + (vuelta ? (r.NombreBase is null ? " · vuelve al almacén" : " · vuelve a la base") : "");
        }
    }

    private static string ClaveAvisos(RutaRepartoDto r) =>
        $"avisos-{Preferences.Get("email", "")}-{r.Id}-{r.Fecha:yyyyMMdd}";

    private static bool HayRecogidasNuevas(RutaRepartoDto ruta) =>
        ruta.Devoluciones.Any(d => !d.Recogida && !Preferences.Get($"{ClaveAvisos(ruta)}-leida-{d.Id}", false));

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
        if (r.Visitas.Count == 0 && r.Estado == "en_curso")
        {
            // El mapa guía hasta el almacén
            await Shell.Current.GoToAsync("//mapa");
            return;
        }
        if (r.Visitas.Count == 0)
        {
            await DisplayAlertAsync($"Ruta {r.Id}", $"{r.Matricula} · {r.Fecha:dd/MM/yyyy}\n{Progreso.Text}\n{Hechos.Text} entregados · {Cancelados.Text} cancelados · {Recogidas.Text} recogidas", "Cerrar");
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

    // Cargar los paquetes antes de salir, recoger devoluciones o abrir la entrega del que se tiene en la mano
    private async void Escanear(object? sender, EventArgs e)
    {
        if (_ocupado || _ruta is not { } r) return;
        await Navigation.PushModalAsync(new EscanerPage(
            r.Estado == "planificada" ? "Escanea cada paquete al cargarlo en la furgoneta."
                : "Escanea un paquete para entregarlo o una devolución para recogerla.", EscanearPaqueteAsync));
    }

    private static async Task<ResultadoEscaner> EscanearPaqueteAsync(string codigo)
    {
        if (CodigoPuntoRecogida.Parece(codigo))
            return new("Ese QR es de un punto de recogida. Abre la entrega del paquete para escanearlo en el segundo paso.", Bien: false);

        var (escaneo, error) = await RutaRepartoClient.EscanearAsync(codigo);
        if (escaneo is null) return new(error!, Bien: false);
        return escaneo.Accion switch
        {
            AccionEscaneo.Cargado => new($"{escaneo.Numero} cargado. Escanea el siguiente."),
            AccionEscaneo.EnReparto => new($"{escaneo.Numero} cargado y en reparto."),
            AccionEscaneo.Recogida => new($"Devolución de {escaneo.Numero} recogida."),
            _ => new($"Abriendo la entrega de {escaneo.Numero}…", AlCerrar: () =>
                Shell.Current.GoToAsync("//mapa", new ShellNavigationQueryParameters { ["paquete"] = escaneo.IdPaquete }))
        };
    }

    private void Abrir(string titulo, string descripcion)
    {
        TituloHoja.Text = titulo;
        Descripcion.Text = descripcion;
        Filas.Clear();
        Refrescar.IsEnabled = false;
        Hoja.IsVisible = true;
        _ = DetalleScroll.ScrollToAsync(0, 0, false);
    }

    private void Fila(string titulo, string detalle)
    {
        Filas.Add(new BoxView { Color = (Color)Application.Current!.Resources["Borde"], BackgroundColor = Colors.Transparent, HeightRequest = 1 });
        var contenido = new VerticalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center };
        contenido.Add(new Label { Text = titulo, FontFamily = "RedHatBold" });
        contenido.Add(new Label { Text = detalle, Style = (Style)Application.Current!.Resources["Subtitulo"] });
        Filas.Add(contenido);
    }

    private void Cerrar(object? sender, EventArgs e)
    {
        Hoja.IsVisible = false;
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
}
