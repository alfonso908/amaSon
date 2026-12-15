namespace AmaSonReparto.Controles;

// El botón ← para volver atrás que va arriba a la izquierda de cada pantalla.
// Se oculta solo cuando no hay adónde volver (la primera pestaña, nada más entrar).
public sealed class BotonVolver : Button
{
    private Page? _pagina;

    public BotonVolver()
    {
        Text = "←";
        SemanticProperties.SetDescription(this, "Volver atrás");
        if (Application.Current?.Resources.TryGetValue("BotonSecundario", out var estilo) == true)
            Style = (Style)estilo;
        FontSize = 22;
        WidthRequest = 44;
        HeightRequest = 44;
        MinimumWidthRequest = 44;
        MinimumHeightRequest = 44;
        CornerRadius = 22;
        Padding = 0;
        VerticalOptions = LayoutOptions.Center;
        HorizontalOptions = LayoutOptions.Start;

        Clicked += async (_, _) =>
        {
            IsEnabled = false;
            try { await Volver.VolverAsync(_pagina); }
            finally { IsEnabled = true; }
        };
        Loaded += (_, _) =>
        {
            _pagina = BuscarPagina();
            if (_pagina is not null)
                _pagina.Appearing += AlCambiar;
            Volver.Cambio += Actualizar;
            Actualizar();
        };
        Unloaded += (_, _) =>
        {
            if (_pagina is not null)
                _pagina.Appearing -= AlCambiar;
            Volver.Cambio -= Actualizar;
        };
    }

    private void AlCambiar(object? sender, EventArgs e) => Actualizar();

    private void Actualizar() => IsVisible = Volver.PuedeVolver(_pagina);

    private Page? BuscarPagina()
    {
        Element? elemento = Parent;
        while (elemento is not null and not Page)
            elemento = elemento.Parent;
        return elemento as Page;
    }
}
