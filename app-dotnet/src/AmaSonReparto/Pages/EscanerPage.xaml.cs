using AmaSonReparto.Controles;
using AmaSonReparto.Servicios;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace AmaSonReparto.Pages;

// Qué ha pasado con un código. Con AlCerrar el escáner se cierra y después se hace eso (abrir el pedido, el mapa...);
// sin él sigue abierto para el siguiente paquete.
public sealed record ResultadoEscaner(string Mensaje, bool Bien = true, Func<Task>? AlCerrar = null);

public partial class EscanerPage : ContentPage
{
    private readonly Func<string, Task<ResultadoEscaner>> _alLeer;
    private readonly LecturaQr _lectura = new();
    private CameraBarcodeReaderView? _camara;
    private bool _ocupado;
    private bool _visible;

    public EscanerPage(string ayuda, Func<string, Task<ResultadoEscaner>> alLeer)
    {
        InitializeComponent();
        AyudaLabel.Text = ayuda;
        _alLeer = alLeer;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _visible = true;
        // La cámara solo en Android (en el PC se escribe el número a mano)
        if (DeviceInfo.Platform != DevicePlatform.Android) return;
        if (_camara is not null)
        {
            _camara.IsDetecting = true;
            return;
        }
        if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
        {
            Avisar("Sin permiso de cámara: escribe el número o actívalo en los ajustes del móvil.", TipoAviso.Error);
            return;
        }

        if (!_visible || _camara is not null) return;
        _camara = new CameraBarcodeReaderView
        {
            Options = new BarcodeReaderOptions { Formats = BarcodeFormat.QrCode, AutoRotate = true, Multiple = false }
        };
        _camara.BarcodesDetected += OnQrLeido;
        MarcoCamara.Content = _camara;
        MarcoCamara.IsVisible = LinternaButton.IsVisible = true;
    }

    protected override void OnDisappearing()
    {
        _visible = false;
        base.OnDisappearing();
        if (_camara is null) return;
        _camara.IsDetecting = false;
        if (_camara.IsTorchOn) OnLinternaClicked(this, EventArgs.Empty);
    }

    private void OnQrLeido(object? sender, BarcodeDetectionEventArgs e)
    {
        var texto = e.Results.FirstOrDefault()?.Value;
        if (string.IsNullOrWhiteSpace(texto)) return;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            if (_visible && !_ocupado && _lectura.EsNueva(texto, DateTimeOffset.UtcNow)) await UsarAsync(texto);
        });
    }

    private async void OnAceptarClicked(object? sender, EventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(CodigoEntry.Text)) await UsarAsync(CodigoEntry.Text);
    }

    private async Task UsarAsync(string texto)
    {
        if (_ocupado) return;
        _ocupado = true;
        AceptarButton.IsEnabled = false;
        Avisar("Comprobando…", TipoAviso.Info);
        try
        {
            var resultado = await _alLeer(texto.Trim());
            if (!_visible) return; // Se ha cerrado mientras se comprobaba
            if (resultado.Bien)
            {
                CodigoEntry.Text = "";
                Vibrar();
            }
            Avisar(resultado.Mensaje, resultado.Bien ? TipoAviso.Info : TipoAviso.Error);
            if (resultado.AlCerrar is { } despues)
            {
                await Navigation.PopModalAsync();
                await despues();
            }
        }
        catch (Exception error)
        {
            // Un fallo al comprobar el código no puede cerrar la app (esto corre en un async void de la cámara)
            System.Diagnostics.Debug.WriteLine($"Escáner: {error}");
            if (_visible) Avisar("No se pudo comprobar el código. Inténtalo de nuevo.", TipoAviso.Error);
        }
        finally
        {
            _lectura.Anotar(texto, DateTimeOffset.UtcNow); // Sigue delante de la cámara: no repetirlo
            _ocupado = false;
            AceptarButton.IsEnabled = true;
        }
    }

    private void Avisar(string mensaje, TipoAviso tipo)
    {
        ResultadoAviso.Tipo = tipo;
        ResultadoAviso.Texto = mensaje;
        ResultadoAviso.IsVisible = true;
        if (mensaje.Length > 0) SemanticScreenReader.Announce(mensaje);
    }

    private void OnLinternaClicked(object? sender, EventArgs e)
    {
        if (_camara is null) return;
        _camara.IsTorchOn = !_camara.IsTorchOn;
        LinternaButton.Text = _camara.IsTorchOn ? "Apagar la linterna" : "Encender la linterna";
    }

    private static void Vibrar()
    {
        // Vibrar es solo un aviso: si el móvil no puede (o falta el permiso), se sigue sin vibrar
        try { HapticFeedback.Default.Perform(HapticFeedbackType.Click); }
        catch (Exception) { }
    }
}
