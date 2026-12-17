using Microsoft.Maui.Controls.Shapes;

namespace AmaSonReparto.Controles;

public enum TipoAviso { Info, Alerta, Error, Vacio }

// Mensaje dentro de una pantalla, como <app-aviso> en la web. "Vacio" es el recuadro de puntos
// que se ve cuando una lista no tiene nada.
public sealed class Aviso : Franja
{
    private readonly Label _texto = new() { FontSize = 16, VerticalOptions = LayoutOptions.Center };
    private TipoAviso _tipo;

    public Aviso()
    {
        Cuerpo = _texto;
        Pintar();
    }

    public string? Texto { get => _texto.Text; set => _texto.Text = value; }

    public TipoAviso Tipo
    {
        get => _tipo;
        set { _tipo = value; Pintar(); }
    }

    private void Pintar()
    {
        var vacio = _tipo == TipoAviso.Vacio;
        StrokeShape = new RoundRectangle { CornerRadius = vacio ? 12 : 8 };
        StrokeThickness = 1;
        StrokeDashArray = vacio ? [4, 4] : [];
        Stroke = Recurso(vacio ? "BordeCampo" : _tipo == TipoAviso.Info ? "Borde" : "Aviso");
        BackgroundColor = vacio ? Colors.Transparent : Recurso(_tipo == TipoAviso.Info ? "Base" : "AvisoSuave");
        GrosorFranja = vacio ? 0 : 5;
        ColorFranja = Recurso(_tipo switch { TipoAviso.Error => "Error", TipoAviso.Alerta => "Aviso", _ => "Enlace" });
        Relleno = vacio ? new Thickness(20, 28) : new Thickness(12, 14, 16, 14);
        _texto.HorizontalTextAlignment = vacio ? TextAlignment.Center : TextAlignment.Start;
    }

    private static Color Recurso(string clave) => (Color)Application.Current!.Resources[clave];
}
