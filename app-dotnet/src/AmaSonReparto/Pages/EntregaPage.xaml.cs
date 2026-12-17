using AmaSon.Shared;
using AmaSon.Shared.Dtos;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace AmaSonReparto.Pages;

// Pasos de la entrega:
//   Cliente:           1) QR del paquete  2) DNI de quien lo recoge  3) Su firma
//   Punto de recogida: 1) QR del paquete  2) QR del punto de recogida
// Al confirmar, la API lo comprueba; si está bien, se vuelve al mapa con el siguiente pedido.
public partial class EntregaPage : ContentPage
{
    private readonly RutaDto _ruta;
    private readonly Func<ConfirmarEntregaRequest, Task<string?>> _enviar; // Devuelve el error, o null si va bien
    private CameraBarcodeReaderView? _camara;

    private string? _codigoPedido;
    private string? _segundo; // DNI o código del punto
    private bool _enviando;
    private bool _visible;

    private bool EsCliente => _ruta.TipoEntrega == TipoEntrega.Cliente;

    public EntregaPage(RutaDto ruta, Func<ConfirmarEntregaRequest, Task<string?>> enviar)
    {
        InitializeComponent();
        _ruta = ruta;
        _enviar = enviar;

        TipoLabel.Text = EsCliente ? "ENTREGA A CLIENTE" : "PUNTO DE RECOGIDA";
        DestinoLabel.Text = ruta.Destino;
        DireccionLabel.Text = ruta.DireccionDestino;
        MostrarPaso();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _visible = true;
        // La cámara solo en Android (en el PC se escribe el código a mano)
        if (DeviceInfo.Platform != DevicePlatform.Android) return;
        if (_camara is not null)
        {
            MostrarPaso();
            return;
        }
        if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
        {
            MostrarError("Sin permiso de cámara: escribe el código a mano o actívalo en los ajustes.");
            return;
        }

        if (!_visible || _camara != null) return;
        _camara = new CameraBarcodeReaderView
        {
            Options = new BarcodeReaderOptions { Formats = BarcodeFormat.QrCode, AutoRotate = true, Multiple = false }
        };
        _camara.BarcodesDetected += OnQrLeido;
        MarcoCamara.Content = _camara;
        MostrarPaso();
    }

    protected override void OnDisappearing()
    {
        _visible = false;
        base.OnDisappearing();
        if (_camara != null) _camara.IsDetecting = false;
    }

    private void OnQrLeido(object? sender, BarcodeDetectionEventArgs e)
    {
        var texto = e.Results.FirstOrDefault()?.Value;
        if (string.IsNullOrWhiteSpace(texto)) return;
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (_visible && !_enviando && _camara?.IsDetecting == true &&
                (_codigoPedido == null || !EsCliente && _segundo == null)) Usar(texto);
        });
    }

    private void OnUsarClicked(object? sender, EventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(CodigoEntry.Text)) Usar(CodigoEntry.Text);
    }

    // Lo leído (por la cámara o escrito) se guarda en el paso que toque
    private void Usar(string texto)
    {
        if (_enviando || _segundo != null) return;
        texto = texto.Trim().ToUpperInvariant();
        ErrorLabel.IsVisible = false;

        if (_codigoPedido == null)
        {
            // Primer paso: el QR del paquete tiene que ser el de este pedido
            if (texto != _ruta.CodigoPedido.ToUpperInvariant())
            {
                MostrarError($"Ese QR no es el de este pedido (se espera {_ruta.CodigoPedido}).");
                return;
            }
            _codigoPedido = texto;
            PaqueteOkLabel.Text = $"✓ Paquete {texto}";
            PaqueteOkLabel.IsVisible = true;
            Vibrar();
        }
        else if (_segundo == null)
        {
            // El mismo QR del paquete otra vez (la cámara lo sigue viendo): no hacer nada
            if (texto == _codigoPedido) return;
            if (EsCliente)
            {
                // El DNI/NIE tiene que ser correcto (letra de control incluida) antes de seguir
                if (ValidadorDni.Error(texto) is { } error)
                {
                    MostrarError(error);
                    return;
                }
                texto = ValidadorDni.Normalizar(texto);
            }
            _segundo = texto;
            SegundoOkLabel.Text = EsCliente ? "✓ DNI introducido" : $"✓ Punto {texto}";
            SegundoOkLabel.IsVisible = true;
            Vibrar();
        }
        MostrarPaso();
    }

    private void MostrarPaso()
    {
        CodigoEntry.Text = "";
        var listo = _codigoPedido != null && _segundo != null;
        var firmando = listo && EsCliente;
        ZonaFirma.IsVisible = firmando;
        Escribir.IsVisible = !listo;
        ActualizarConfirmar();

        // La cámara se ve mientras haya algo que escanear (el DNI se escribe)
        var escaneando = !listo && (_codigoPedido == null || !EsCliente);
        MarcoCamara.IsVisible = _camara != null && escaneando;
        if (_camara != null) _camara.IsDetecting = escaneando;

        if (_codigoPedido == null)
        {
            PasoLabel.Text = _camara != null ? "1. Escanea el QR del paquete" : "1. Escribe el código del paquete";
            CodigoEntry.Placeholder = _ruta.CodigoPedido;
            CodigoEntry.Keyboard = Keyboard.Default;
        }
        else if (_segundo == null && EsCliente)
        {
            PasoLabel.Text = "2. Escribe el DNI o NIE de quien lo recoge";
            CodigoEntry.Placeholder = "12345678Z";
            CodigoEntry.Keyboard = Keyboard.Text;
            CodigoEntry.Focus();
        }
        else if (_segundo == null)
        {
            PasoLabel.Text = _camara != null ? "2. Escanea el QR del punto de recogida" : "2. Escribe el código del punto";
            CodigoEntry.Placeholder = "AMS-PR-0000";
            CodigoEntry.Keyboard = Keyboard.Default;
        }
        else
        {
            PasoLabel.Text = firmando ? "3. Firma de quien lo recoge" : "Todo listo: confirma la entrega";
        }
    }

    private void ActualizarConfirmar() =>
        ConfirmarButton.IsEnabled = !_enviando && _codigoPedido != null && _segundo != null
            && (!EsCliente || Firma.Leer() != null);

    private void OnFirmaCambiada(object? sender, EventArgs e) => ActualizarConfirmar();

    private void OnBorrarFirmaClicked(object? sender, EventArgs e)
    {
        if (!_enviando) Firma.Borrar();
    }

    private async void OnConfirmarClicked(object? sender, EventArgs e)
    {
        if (_codigoPedido == null || _segundo == null || _enviando) return;
        var firma = EsCliente ? Firma.Leer() : null;
        if (EsCliente && firma == null) return;
        _enviando = true;
        ConfirmarButton.IsEnabled = false;
        ConfirmarButton.Text = "Verificando…";
        ZonaFirma.IsEnabled = false;

        var error = await _enviar(new ConfirmarEntregaRequest
        {
            CodigoPedido = _codigoPedido,
            Dni = EsCliente ? _segundo : null,
            Firma = firma,
            CodigoPunto = EsCliente ? null : _segundo
        });

        ZonaFirma.IsEnabled = true;
        _enviando = false;
        ConfirmarButton.Text = "Confirmar entrega";
        if (error == null)
        {
            await Navigation.PopModalAsync();
            return;
        }

        // En un punto suele ser el QR equivocado: repetir el segundo paso.
        // Con un cliente, el DNI ya se ha comprobado: se conservan el DNI y la firma para reintentarlo.
        if (!EsCliente)
        {
            _segundo = null;
            SegundoOkLabel.IsVisible = false;
        }
        MostrarPaso();
        MostrarError(error);
    }

    protected override bool OnBackButtonPressed() => _enviando || base.OnBackButtonPressed();

    private async void OnCancelarClicked(object? sender, EventArgs e)
    {
        if (!_enviando)
            await Navigation.PopModalAsync();
    }

    private void MostrarError(string mensaje)
    {
        ErrorLabel.Text = mensaje;
        ErrorLabel.IsVisible = true;
    }

    private static void Vibrar()
    {
        try { HapticFeedback.Default.Perform(HapticFeedbackType.Click); }
        catch (FeatureNotSupportedException) { }
    }
}
