namespace AmaSonReparto.Controles;

public partial class Cabecera : ContentView
{
    private View? _abierta;

    public Cabecera()
    {
        InitializeComponent();
        Loaded += (_, _) => PonerSecciones();
        Deslizar.SizeChanged += (_, _) => EnseñarAbierta();
    }

    // Con menú: las secciones y "Cerrar sesión". Sin menú (formularios): solo el logo.
    public bool ConMenu
    {
        get => Menu.IsVisible;
        set => Menu.IsVisible = Salir.IsVisible = value;
    }

    // Las secciones son las pestañas de AppShell.xaml: al añadir una allí, sale aquí sola.
    private void PonerSecciones()
    {
        if (!ConMenu || Secciones.Count > 0) return;
        var actual = Antecesor<ShellSection>();
        if (actual?.Parent is not ShellItem barra) return;

        foreach (var seccion in barra.Items)
        {
            if (seccion.Items.FirstOrDefault() is not { } pantalla) continue;
            var abierta = seccion == actual;
            var boton = new Button
            {
                Text = pantalla.Title,
                FontFamily = abierta ? "RedHatBold" : "RedHatRegular",
                FontSize = 16,
                TextColor = Recurso("Base"),
                BackgroundColor = abierta ? Recurso("MarcaHover") : Colors.Transparent,
                CornerRadius = 0,
                BorderWidth = 0,
                Padding = new Thickness(12, 0),
                HeightRequest = 48
            };
            SemanticProperties.SetDescription(boton, abierta ? $"{pantalla.Title}, sección abierta" : pantalla.Title);
            boton.Clicked += async (_, _) => await Shell.Current.GoToAsync("//" + pantalla.Route);

            var celda = new Grid { boton };
            if (abierta)
            {
                // La raya lima de la sección abierta
                celda.Add(new BoxView
                {
                    Color = Recurso("Boton"),
                    BackgroundColor = Colors.Transparent,
                    HeightRequest = 4,
                    VerticalOptions = LayoutOptions.End,
                    InputTransparent = true
                });
                _abierta = celda;
            }
            Secciones.Add(celda);
        }
        Dispatcher.Dispatch(EnseñarAbierta);
    }

    // Si no caben todas las secciones, la abierta queda a la vista
    private void EnseñarAbierta()
    {
        if (_abierta is { Width: > 0 } && Deslizar.Width > 0)
            _ = Deslizar.ScrollToAsync(Math.Max(0, _abierta.X + _abierta.Width / 2 - Deslizar.Width / 2), 0, false);
    }

    private async void AlSalir(object? sender, EventArgs e)
    {
        Salir.IsEnabled = false;
        try { await Sesion.CerrarAsync(); }
        finally { Salir.IsEnabled = true; }
    }

    private static Color Recurso(string clave) => (Color)Application.Current!.Resources[clave];

    private T? Antecesor<T>() where T : Element
    {
        Element? elemento = Parent;
        while (elemento is not null and not T)
            elemento = elemento.Parent;
        return elemento as T;
    }
}
