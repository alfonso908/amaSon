using System.Net;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class PuntosPage : ContentPage
{
    private CancellationTokenSource? _carga;

    public PuntosPage()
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

    private async void OnRefrescando(object? sender, EventArgs e) => await CargarAsync();

    private async void OnReintentarClicked(object? sender, EventArgs e) => await CargarAsync();

    private async void OnPuntoSeleccionado(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not FilaPunto fila)
            return;

        Lista.SelectedItem = null;
        await Navigation.PushAsync(new PuntoAdminPage(fila.Punto));
    }

    private async void OnNuevoClicked(object? sender, EventArgs e)
    {
        // Al cerrar el formulario (si se ha creado alguno), la lista se recarga
        await Navigation.PushModalAsync(new NuevoPuntoPage(async () => await CargarAsync()));
    }

    private async Task CargarAsync()
    {
        _carga?.Cancel();
        using var carga = new CancellationTokenSource();
        _carga = carga;
        AvisoLista.IsVisible = ReintentarButton.IsVisible = false;

        try
        {
            var puntos = await AdminClient.ObtenerPuntosAsync(carga.Token);
            carga.Token.ThrowIfCancellationRequested();

            var enPunto = puntos.Sum(punto => punto.EnElPunto);
            EstadoLabel.Text = (puntos.Count == 1 ? "1 punto" : $"{puntos.Count} puntos")
                + (enPunto == 1 ? " · 1 paquete esperando" : $" · {enPunto} paquetes esperando");
            AvisoLista.Tipo = Controles.TipoAviso.Vacio;
            AvisoLista.Texto = "Todavía no hay puntos de recogida. Pulsa «Nuevo» para dar de alta el primero.";
            AvisoLista.IsVisible = puntos.Count == 0;
            Lista.ItemsSource = puntos.Select(FilaPunto.Crear).ToList();
        }
        catch (HttpRequestException error) when (!carga.IsCancellationRequested && error.StatusCode == HttpStatusCode.Unauthorized)
        {
            await Shell.Current.GoToAsync("//login");
        }
        catch (Exception error)
        {
            if (!carga.IsCancellationRequested)
            {
                EstadoLabel.Text = "No se pudieron cargar los puntos";
                AvisoLista.Tipo = Controles.TipoAviso.Error;
                AvisoLista.Texto = AdminClient.MensajeError(error);
                AvisoLista.IsVisible = ReintentarButton.IsVisible = true;
            }
        }
        finally
        {
            Refresco.IsRefreshing = false;
            if (_carga == carga)
                _carga = null;
        }
    }
}

// Lo que enseña cada punto de la lista
public sealed class FilaPunto
{
    public string Nombre { get; init; } = "";
    public string Email { get; init; } = "";
    public string Direccion { get; init; } = "";
    public string Contacto { get; init; } = "";
    public bool TieneContacto => Contacto != "";
    public string Paquetes { get; init; } = "";
    public string CodigoQr { get; init; } = "";
    public required PuntoAdminDto Punto { get; init; }

    public static FilaPunto Crear(PuntoAdminDto punto) => new()
    {
        Punto = punto,
        Nombre = punto.Nombre,
        Email = punto.Email,
        Direccion = $"{punto.Direccion}, {punto.CodigoPostal} {punto.Ciudad}",
        Contacto = string.Join(" · ", new[] { punto.Horario, punto.Telefono }.Where(dato => !string.IsNullOrEmpty(dato))),
        Paquetes = $"{punto.EnElPunto} en el punto · {punto.EnCamino} en camino",
        CodigoQr = punto.CodigoQr
    };
}
