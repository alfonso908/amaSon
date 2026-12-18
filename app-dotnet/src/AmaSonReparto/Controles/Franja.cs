namespace AmaSonReparto.Controles;

// Panel con una franja de color en el lado izquierdo, como las paradas y los avisos de la web.
[ContentProperty(nameof(Cuerpo))]
public class Franja : Border
{
    public static readonly BindableProperty ColorFranjaProperty = BindableProperty.Create(
        nameof(ColorFranja), typeof(Color), typeof(Franja), Colors.Transparent,
        propertyChanged: (objeto, _, valor) => ((Franja)objeto)._franja.Color = (Color)valor);

    public static readonly BindableProperty GrosorFranjaProperty = BindableProperty.Create(
        nameof(GrosorFranja), typeof(double), typeof(Franja), 6d,
        propertyChanged: (objeto, _, valor) => ((Franja)objeto)._franja.WidthRequest = (double)valor);

    public static readonly BindableProperty RellenoProperty = BindableProperty.Create(
        nameof(Relleno), typeof(Thickness), typeof(Franja), default(Thickness),
        propertyChanged: (objeto, _, valor) => ((Franja)objeto)._hueco.Padding = (Thickness)valor);

    private readonly BoxView _franja = new() { WidthRequest = 6, BackgroundColor = Colors.Transparent };
    private readonly Grid _hueco = [];

    public Franja()
    {
        Padding = 0;
        var columnas = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)] };
        columnas.Add(_franja);
        columnas.Add(_hueco, 1);
        Content = columnas;
    }

    public Color ColorFranja { get => (Color)GetValue(ColorFranjaProperty); set => SetValue(ColorFranjaProperty, value); }
    public double GrosorFranja { get => (double)GetValue(GrosorFranjaProperty); set => SetValue(GrosorFranjaProperty, value); }
    public Thickness Relleno { get => (Thickness)GetValue(RellenoProperty); set => SetValue(RellenoProperty, value); }

    public View? Cuerpo
    {
        get => _hueco.Children.FirstOrDefault() as View;
        set
        {
            _hueco.Clear();
            if (value is not null) _hueco.Add(value);
        }
    }
}
