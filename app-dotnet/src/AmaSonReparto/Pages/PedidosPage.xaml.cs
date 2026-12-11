using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class PedidosPage : ContentPage
{
    private CancellationTokenSource? _carga;

    public PedidosPage()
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

    private async void OnEntregaSeleccionada(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not EntregaDto entrega)
            return;

        Entregas.SelectedItem = null;
        await Shell.Current.GoToAsync("//mapa", new ShellNavigationQueryParameters
        {
            ["paquete"] = entrega.IdPaquete
        });
    }

    private async Task CargarAsync()
    {
        _carga?.Cancel();
        using var carga = new CancellationTokenSource();
        _carga = carga;
        MatriculaLabel.Text = "";
        EstadoLabel.Text = "Cargando tus entregas…";
        Reintentar.IsVisible = false;
        Entregas.ItemsSource = null;

        try
        {
            var ruta = await RutaRepartoClient.ObtenerRutaActualAsync(carga.Token);
            carga.Token.ThrowIfCancellationRequested();
            if (ruta is null)
            {
                EstadoLabel.Text = "No tienes una ruta asignada.";
                return;
            }

            MatriculaLabel.Text = $"Furgoneta {ruta.Matricula}";
            EstadoLabel.Text = ruta.Entregas.Count == 0
                ? "Sin entregas pendientes"
                : $"{ruta.Entregas.Count} entregas pendientes. Toca una para navegar.";
            if (ruta.AvisoPlan is not null)
                EstadoLabel.Text += $"\n{ruta.AvisoPlan}";

            Reintentar.IsVisible = ruta.AvisoPlan is not null;
            Entregas.ItemsSource = ruta.Entregas;
        }
        catch (Exception error)
        {
            if (!carga.IsCancellationRequested)
            {
                EstadoLabel.Text = RutaRepartoClient.MensajeError(error);
                Reintentar.IsVisible = true;
            }
        }
        finally
        {
            if (_carga == carga)
                _carga = null;
        }
    }
}
