using Microsoft.Maui.Controls.Shapes;

namespace AmaSonReparto.Controles;

// Campo de un formulario, como <app-campo> en la web: la etiqueta encima y la caja blanca con borde.
[ContentProperty(nameof(Control))]
public sealed class Campo : VerticalStackLayout
{
    private readonly Label _etiqueta = new() { FontFamily = "RedHatMedium", FontSize = 16 };
    private readonly Border _caja = new() { StrokeShape = new RoundRectangle { CornerRadius = 8 }, Padding = new Thickness(12, 0) };

    public Campo()
    {
        Spacing = 6;
        _etiqueta.IsVisible = false;
        _caja.BackgroundColor = Recurso("Base");
        Marcar(false);
        Add(_etiqueta);
        Add(_caja);
    }

    public string? Etiqueta
    {
        get => _etiqueta.Text;
        set
        {
            _etiqueta.Text = value;
            _etiqueta.IsVisible = !string.IsNullOrEmpty(value);
            Describir();
        }
    }

    public View? Control
    {
        get => _caja.Content;
        set
        {
            _caja.Content = value;
            if (value is CampoContrasena) _caja.Padding = new Thickness(12, 0, 0, 0);
            if (Entrada is { } entrada)
            {
                entrada.Focused += (_, _) => Marcar(true);
                entrada.Unfocused += (_, _) => Marcar(false);
            }
            Describir();
        }
    }

    private Entry? Entrada => _caja.Content switch
    {
        Entry entrada => entrada,
        CampoContrasena contrasena => contrasena.Entrada,
        _ => null
    };

    // Para el lector de pantalla, el campo se llama como su etiqueta
    private void Describir()
    {
        if (Entrada is { } entrada && !string.IsNullOrEmpty(Etiqueta))
            SemanticProperties.SetDescription(entrada, Etiqueta);
    }

    // Mientras se escribe, el borde va en verde y más grueso. El margen compensa el grosor para que nada se mueva.
    private void Marcar(bool conFoco)
    {
        _caja.Stroke = Recurso(conFoco ? "Marca" : "BordeCampo");
        _caja.StrokeThickness = conFoco ? 2 : 1;
        _caja.Margin = conFoco ? 0 : 1;
    }

    private static Color Recurso(string clave) => (Color)Application.Current!.Resources[clave];
}
