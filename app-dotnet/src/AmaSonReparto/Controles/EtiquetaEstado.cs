using Microsoft.Maui.Controls.Shapes;

namespace AmaSonReparto.Controles;

// Etiqueta de estado, como <app-etiqueta-estado> en la web: el texto y una marca
// con una forma distinta según cómo va (no depende solo del color).
public sealed class EtiquetaEstado : Border
{
    private enum Tono { Espera, Marcha, Hecho, Problema }

    public static readonly BindableProperty EstadoProperty = BindableProperty.Create(
        nameof(Estado), typeof(string), typeof(EtiquetaEstado), "",
        propertyChanged: (objeto, _, _) => ((EtiquetaEstado)objeto).Pintar());

    public static readonly BindableProperty TextoProperty = BindableProperty.Create(
        nameof(Texto), typeof(string), typeof(EtiquetaEstado), "",
        propertyChanged: (objeto, _, valor) => ((EtiquetaEstado)objeto)._texto.Text = (string)valor);

    private readonly Label _texto = new() { FontSize = 14, FontFamily = "RedHatMedium", VerticalOptions = LayoutOptions.Center };
    private readonly ContentView _marca = new() { WidthRequest = 10, HeightRequest = 10, VerticalOptions = LayoutOptions.Center };

    public EtiquetaEstado()
    {
        StrokeShape = new RoundRectangle { CornerRadius = 14 };
        StrokeThickness = 1;
        Padding = new Thickness(10, 3);
        HorizontalOptions = LayoutOptions.Start;
        VerticalOptions = LayoutOptions.Center;
        Content = new HorizontalStackLayout { Spacing = 6, Children = { _marca, _texto } };
        Pintar();
    }

    // El estado de la base de datos: "en_reparto", "entregado"... Decide el color y la marca.
    public string Estado { get => (string)GetValue(EstadoProperty); set => SetValue(EstadoProperty, value); }

    public string Texto { get => (string)GetValue(TextoProperty); set => SetValue(TextoProperty, value); }

    // Los mismos tonos que frontend/src/app/ui/etiqueta-estado.ts
    private static Tono TonoDe(string? estado) => estado switch
    {
        "entregado" or "finalizada" or "activo" => Tono.Hecho,
        "enviado" or "en_reparto" or "en_curso" or "recogida" => Tono.Marcha,
        "cancelado" or "devuelto" or "baja" or "atrasado" => Tono.Problema,
        _ => Tono.Espera
    };

    private void Pintar()
    {
        var tono = TonoDe(Estado);
        (BackgroundColor, var borde, _texto.TextColor) = tono switch
        {
            Tono.Hecho => (Recurso("Marca"), Recurso("Marca"), Recurso("Base")),
            Tono.Marcha => (Recurso("Boton"), Recurso("Boton"), Recurso("Marca")),
            Tono.Problema => (Recurso("AvisoSuave"), Recurso("Aviso"), Recurso("Texto")),
            _ => (Recurso("Base"), Recurso("Borde"), Recurso("Texto"))
        };
        Stroke = borde;
        _marca.Content = tono switch
        {
            Tono.Hecho => new Ellipse { Fill = Recurso("Boton"), WidthRequest = 8, HeightRequest = 8 },
            // Un círculo abierto por arriba
            Tono.Marcha => Trazo("M 2,2.5 A 4,4 0 1 0 8,2.5", "Marca"),
            // Un rombo
            Tono.Problema => Trazo("M 5,1 L 9,5 L 5,9 L 1,5 Z", "Error"),
            _ => new Ellipse { Stroke = Recurso("TextoSuave"), StrokeThickness = 2, WidthRequest = 8, HeightRequest = 8 }
        };
    }

    private static Microsoft.Maui.Controls.Shapes.Path Trazo(string forma, string color) => new()
    {
        Data = (Geometry)new PathGeometryConverter().ConvertFromInvariantString(forma)!,
        Stroke = Recurso(color),
        StrokeThickness = 2,
        WidthRequest = 10,
        HeightRequest = 10
    };

    private static Color Recurso(string clave) => (Color)Application.Current!.Resources[clave];
}
