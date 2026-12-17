using System.Net;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace AmaSonReparto.Pages;

public partial class QrPuntoPage : ContentPage
{
    private CancellationTokenSource? _carga;

    public QrPuntoPage()
    {
        InitializeComponent();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await CargarAsync();
    }

    protected override void OnDisappearing()
    {
        _carga?.Cancel();
        base.OnDisappearing();
    }

    private async void OnReintentarClicked(object? sender, EventArgs e) => await CargarAsync();

    private async Task CargarAsync()
    {
        _carga?.Cancel();
        using var carga = new CancellationTokenSource();
        _carga = carga;
        ErrorAviso.IsVisible = ReintentarButton.IsVisible = false;
        Cargando.IsRunning = ContenedorQr.Content is null;

        try
        {
            var punto = await PuntoClient.ObtenerAsync(carga.Token);
            carga.Token.ThrowIfCancellationRequested();

            NombreLabel.Text = punto.Nombre;
            DireccionLabel.Text = punto.Horario is null
                ? $"{punto.Direccion}, {punto.CodigoPostal}"
                : $"{punto.Direccion}, {punto.CodigoPostal}\n{punto.Horario}";
            CodigoLabel.Text = punto.CodigoQr;

            // El QR, dibujado en verde de marca sobre blanco (se lee igual de bien que en negro)
            ContenedorQr.Content = new BarcodeGeneratorView
            {
                Format = BarcodeFormat.QrCode,
                Value = punto.CodigoQr,
                ForegroundColor = Color.FromArgb("#0F3D2E"),
                BackgroundColor = Colors.White,
                BarcodeMargin = 0,
                WidthRequest = 220,
                HeightRequest = 220
            };
        }
        catch (HttpRequestException error) when (!carga.IsCancellationRequested && error.StatusCode == HttpStatusCode.Unauthorized)
        {
            await Shell.Current.GoToAsync("//login");
        }
        catch (Exception error)
        {
            if (!carga.IsCancellationRequested)
            {
                ErrorAviso.Texto = PuntoClient.MensajeError(error);
                ErrorAviso.IsVisible = ReintentarButton.IsVisible = true;
            }
        }
        finally
        {
            Cargando.IsRunning = false;
            if (_carga == carga)
                _carga = null;
        }
    }
}
