using AmaSon.Shared;
using AmaSon.Shared.Dtos;
using AmaSonReparto.Servicios;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace AmaSonReparto.Pages;

// Pasos de la entrega:
//   Cliente:           1) QR del paquete  2) DNI de quien lo recoge  3) Su firma
//   Punto de recogida: 1) QR del paquete  2) QR del punto de recogida
// Cada QR se comprueba al leerlo: que sea el de este paquete y el del punto al que va (no el de otro).
// Si el cliente no está, el paquete se lleva al punto de recogida más cercano y se le avisa.
// Al confirmar, la API lo comprueba; si está bien, se vuelve al mapa con el siguiente pedido.
public partial class EntregaPage : ContentPage
{
    private readonly RutaDto _ruta;
    private readonly Func<ConfirmarEntregaRequest, Task<string?>> _enviar; // Devuelve el error, o null si va bien
    private readonly Func<Task<(CoordenadaDto? Posicion, string? Error)>> _ubicar; // Dónde está el repartidor
    private readonly LecturaQr _lectura = new();
    private CameraBarcodeReaderView? _camara;

    private string? _codigoPedido;
    private string? _segundo; // DNI o código del punto
    private bool _enviando;
    private bool _visible;

    // Entregado, o cambiado de destino porque el cliente no estaba
    public bool Hecha { get; private set; }

    // El número que se lee en la etiqueta, junto al QR
    private string Numero => _ruta.Numero ?? _ruta.CodigoPedido;

    private bool EsCliente => _ruta.TipoEntrega == TipoEntrega.Cliente;

    public EntregaPage(RutaDto ruta, Func<ConfirmarEntregaRequest, Task<string?>> enviar,
        Func<Task<(CoordenadaDto? Posicion, string? Error)>> ubicar, bool simulacion = false)
    {
        InitializeComponent();
        _ruta = ruta;
        _enviar = enviar;
        _ubicar = ubicar;

        TipoLabel.Text = EsCliente ? "Entrega a domicilio"
            : ruta.NombrePunto is { } punto ? $"Entrega en el punto de recogida {punto}" : "Entrega en un punto de recogida";
        if (simulacion) TipoLabel.Text += " · Simulación: se guarda de verdad";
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
                (_codigoPedido == null || !EsCliente && _segundo == null) &&
                _lectura.EsNueva(texto, DateTimeOffset.UtcNow)) Usar(texto);
        });
    }

    private void OnCodigoCambiado(object? sender, TextChangedEventArgs e)
    {
        if (_codigoPedido == null || _segundo != null || !EsCliente) return;
        var texto = e.NewTextValue ?? "";
        var (limpio, cursor) = ValidadorDni.Editar(e.OldTextValue ?? "", texto);
        if (limpio == texto) return;
        CodigoEntry.Text = limpio;
        CodigoEntry.CursorPosition = cursor;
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
        ErrorAviso.IsVisible = false;

        if (_codigoPedido == null)
        {
            // Primer paso: el QR del paquete tiene que ser el de este pedido
            if (CodigoPuntoRecogida.Parece(texto))
            {
                MostrarError($"Ese es el QR de un punto de recogida. Primero escanea el del paquete ({Numero}).");
                return;
            }
            if (!CodigoPaquete.Es(texto, _ruta.CodigoPedido, _ruta.Numero))
            {
                MostrarError($"Ese QR no es el de este pedido (se espera {Numero}).");
                return;
            }
            _codigoPedido = _ruta.CodigoPedido; // Se envía siempre el del QR, aunque se haya escrito el número
            PaqueteOkLabel.Text = $"✓ Paquete {Numero}";
            PaqueteOkLabel.IsVisible = true;
            Vibrar();
        }
        else if (_segundo == null)
        {
            // El mismo QR del paquete otra vez (la cámara lo sigue viendo): no hacer nada
            if (CodigoPaquete.Es(texto, _ruta.CodigoPedido, _ruta.Numero)) return;
            if (EsCliente)
            {
                // El DNI tiene que ser correcto (letra de control incluida) antes de seguir
                if (ValidadorDni.Error(texto) is { } error)
                {
                    MostrarError(error);
                    return;
                }
                texto = ValidadorDni.Normalizar(texto);
            }
            else if (ErrorPunto(texto) is { } errorPunto)
            {
                MostrarError(errorPunto);
                return;
            }
            _segundo = texto;
            SegundoOkLabel.Text = EsCliente ? "✓ DNI introducido"
                : $"✓ Punto {_ruta.NombrePunto ?? texto}: el paquete y el lugar son correctos";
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
        AusenteButton.IsVisible = EsCliente && _segundo == null; // Con el DNI escrito, hay alguien para recibirlo
        ActualizarConfirmar();

        // La cámara se ve mientras haya algo que escanear (el DNI se escribe)
        var escaneando = !listo && (_codigoPedido == null || !EsCliente);
        MarcoCamara.IsVisible = _camara != null && escaneando;
        if (_camara != null) _camara.IsDetecting = escaneando;

        if (_codigoPedido == null)
        {
            PasoLabel.Text = _camara != null ? "1. Escanea el QR del paquete" : "1. Escribe el código del paquete";
            CodigoEntry.Placeholder = Numero;
            CodigoEntry.Keyboard = Keyboard.Default;
        }
        else if (_segundo == null && EsCliente)
        {
            PasoLabel.Text = "2. Escribe el DNI de quien lo recoge (8 números y una letra)";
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
            && (!EsCliente || Firma.TieneFirma);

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
            Hecha = true;
            await Navigation.PopModalAsync();
            return;
        }

        // En un punto suele ser el QR equivocado: repetir el segundo paso.
        // Con un cliente, el DNI ya se ha comprobado: se conservan el DNI y la firma para reintentarlo.
        if (!EsCliente)
        {
            // La cámara lo sigue viendo: que no lo vuelva a aceptar y tape el error
            _lectura.Anotar(_segundo, DateTimeOffset.UtcNow);
            _segundo = null;
            SegundoOkLabel.IsVisible = false;
        }
        MostrarPaso();
        MostrarError(error);
    }

    private async void OnAusenteClicked(object? sender, EventArgs e)
    {
        if (_enviando) return;
        _enviando = true;
        AusenteButton.IsEnabled = false;
        AusenteButton.Text = "Buscando el punto más cercano…";
        ErrorAviso.IsVisible = false;
        try
        {
            var (posicion, problema) = await _ubicar();
            if (posicion is null)
            {
                MostrarError(problema ?? "No se pudo obtener tu ubicación.");
                return;
            }

            var punto = await RutaRepartoClient.PuntoCercanoAsync(_ruta.CodigoPedido, posicion, CancellationToken.None);
            var distancia = punto.Metros < 1000 ? $"{punto.Metros:0} m" : $"{punto.Metros / 1000:0.0} km";
            if (!await DisplayAlertAsync("¿Llevarlo a un punto de recogida?",
                $"{punto.Nombre}\n{punto.Direccion}, {punto.CodigoPostal}\nA {distancia} en línea recta" +
                (string.IsNullOrWhiteSpace(punto.Horario) ? "" : $"\nHorario: {punto.Horario}") +
                "\n\nEl paquete cambiará de destino y se avisará al cliente.", "Llevarlo allí", "Volver"))
                return;

            string? foto = null;
            if (await DisplayAlertAsync("Justificante", "¿Adjuntar una foto de la entrega fallida?", "Elegir foto", "Sin foto"))
            {
                var fichero = await FilePicker.Default.PickAsync(new PickOptions { FileTypes = FilePickerFileType.Images });
                if (fichero is null) return;
                await using var entrada = await fichero.OpenReadAsync();
                using var buffer = new MemoryStream();
                var bloque = new byte[65536];
                int n;
                while ((n = await entrada.ReadAsync(bloque)) > 0)
                {
                    if (buffer.Length + n > 5242880)
                    {
                        MostrarError("Elige una imagen JPEG o PNG de hasta 5 MB.");
                        return;
                    }
                    buffer.Write(bloque, 0, n);
                }
                foto = Convert.ToBase64String(buffer.ToArray());
            }
            AusenteButton.Text = "Cambiando el destino…";
            if (await RutaRepartoClient.ClienteAusenteAsync(
                new(_ruta.CodigoPedido, punto.Id, posicion.Latitud, posicion.Longitud, foto)) is { } error)
            {
                MostrarError(error);
                return;
            }
            Hecha = true;
            await DisplayAlertAsync("Destino cambiado", $"Lleva el paquete a {punto.Nombre}. El mapa te guiará hasta allí.", "Entendido");
            await Navigation.PopModalAsync();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PermissionException or FeatureNotSupportedException)
        {
            MostrarError("No se pudo leer el justificante. Comprueba los permisos.");
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            MostrarError(error is HttpRequestException { StatusCode: System.Net.HttpStatusCode.NotFound } ? error.Message
                : "No se pudo buscar un punto de recogida. Comprueba la conexión e inténtalo de nuevo.");
        }
        finally
        {
            _enviando = false;
            AusenteButton.IsEnabled = true;
            AusenteButton.Text = "El cliente no está";
        }
    }

    protected override bool OnBackButtonPressed() => _enviando || base.OnBackButtonPressed();

    private async void OnCancelarClicked(object? sender, EventArgs e)
    {
        if (!_enviando)
            await Navigation.PopModalAsync();
    }

    // El segundo QR de una entrega en un punto: tiene que ser el del punto al que va este paquete.
    // Si la API no dice cuál es (una versión anterior), se acepta y lo comprueba ella al confirmar.
    private string? ErrorPunto(string texto)
    {
        if (!CodigoPuntoRecogida.Parece(texto))
            return "Ese QR no es el de un punto de recogida (puede ser el de otro paquete). "
                + "Escanea el QR que tiene el punto en el mostrador.";
        if (_ruta.CodigoPunto is { } esperado && !CodigoPuntoRecogida.Es(texto, esperado))
            return $"Ese QR es de otro punto ({texto}). Este paquete va a {_ruta.NombrePunto ?? "otro punto"} ({esperado}).";
        return null;
    }

    private void MostrarError(string mensaje)
    {
        ErrorAviso.Texto = mensaje;
        ErrorAviso.IsVisible = true;
    }

    private static void Vibrar()
    {
        // Vibrar es solo un aviso: si el móvil no puede (o falta el permiso), se sigue sin vibrar
        try { HapticFeedback.Default.Perform(HapticFeedbackType.Click); }
        catch (Exception) { }
    }
}
