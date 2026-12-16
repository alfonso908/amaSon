namespace AmaSonReparto.Controles;

public partial class CampoContrasena : ContentView
{
    private bool _oculta = true;

#if ANDROID
    private readonly MascaraInmediata _mascara = new();
#endif

    public CampoContrasena()
    {
        InitializeComponent();
    }

    public string? Placeholder
    {
        get => Entrada.Placeholder;
        set => Entrada.Placeholder = value;
    }

    public string? Text
    {
        get => Entrada.Text;
        set
        {
            Entrada.Text = value;
            if (string.IsNullOrEmpty(value) && !_oculta)
                CambiarVisibilidad();
        }
    }

    private void AlPulsarOjo(object? sender, EventArgs e) => CambiarVisibilidad();

    private void CambiarVisibilidad()
    {
        _oculta = !_oculta;
#if ANDROID
        AplicarMascara(Entrada);
#else
        Entrada.IsPassword = _oculta;
#endif
        Ojo.Source = _oculta ? "contrasena_mostrar.png" : "contrasena_ocultar.png";
        SemanticProperties.SetDescription(Ojo, _oculta ? "Mostrar contraseña" : "Ocultar contraseña");
    }

    private void AlCambiarHandler(object? sender, EventArgs e)
    {
        if (sender is not Entry entrada)
            return;

#if ANDROID
        AplicarMascara(entrada);
#elif WINDOWS
        if (entrada.Handler?.PlatformView is Microsoft.Maui.Platform.MauiPasswordTextBox campo)
            campo.IsObfuscationDelayed = false;
#endif
    }

#if ANDROID
    private void AplicarMascara(Entry entrada)
    {
        if (entrada.Handler?.PlatformView is not Android.Widget.EditText campo)
            return;

        var inicio = campo.SelectionStart;
        var fin = campo.SelectionEnd;
        // Conserva el tipo de entrada de contraseña incluso al mostrar el texto.
        campo.TransformationMethod = _oculta ? _mascara : null;
        if (inicio >= 0 && fin >= 0)
            campo.SetSelection(inicio, fin);
    }

    private sealed class MascaraInmediata : Android.Text.Method.PasswordTransformationMethod
    {
        public override void OnTextChanged(Java.Lang.ICharSequence? s, int start, int before, int count)
        {
            // Android usa esta llamada para revelar temporalmente el último carácter.
        }
    }
#endif
}
