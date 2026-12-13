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
        if (e.CurrentSelection.FirstOrDefault() is not FilaPedido fila)
            return;

        Entregas.SelectedItem = null;
        await Shell.Current.GoToAsync("//mapa", new ShellNavigationQueryParameters
        {
            ["paquete"] = fila.IdPaquete
        });
    }

    private async Task CargarAsync()
    {
        _carga?.Cancel();
        using var carga = new CancellationTokenSource();
        _carga = carga;
        MatriculaLabel.Text = "Tu ruta de hoy";
        EstadoLabel.Text = "Cargando tus entregas…";
        Reintentar.IsVisible = false;
        AvisoBorder.IsVisible = false;
        SeccionLabel.IsVisible = false;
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
            EstadoLabel.Text = ruta.Entregas.Count switch
            {
                0 => "Sin entregas pendientes",
                1 => "1 entrega pendiente · toca para navegar",
                var n => $"{n} entregas pendientes · toca una para navegar"
            };
            if (ruta.AvisoPlan is not null)
            {
                AvisoLabel.Text = ruta.AvisoPlan;
                AvisoBorder.IsVisible = true;
            }

            Reintentar.IsVisible = ruta.AvisoPlan is not null;
            SeccionLabel.IsVisible = ruta.Entregas.Count > 0;
            Entregas.ItemsSource = ruta.Entregas.Select((entrega, indice) => FilaPedido.Crear(entrega, indice + 1)).ToList();
        }
        catch (Exception error)
        {
            if (!carga.IsCancellationRequested)
            {
                EstadoLabel.Text = "No se pudo cargar la ruta";
                AvisoLabel.Text = RutaRepartoClient.MensajeError(error);
                AvisoBorder.IsVisible = true;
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

// Lo que enseña cada entrega de la lista
public sealed class FilaPedido
{
    public int IdPaquete { get; init; }
    public int Numero { get; init; }        // Orden en el recorrido
    public string Direccion { get; init; } = "";
    public string Detalle { get; init; } = "";
    public string Tipo { get; init; } = "";
    public Color ColorTipo { get; init; } = Colors.Transparent;

    public static FilaPedido Crear(EntregaDto entrega, int numero) => new()
    {
        IdPaquete = entrega.IdPaquete,
        Numero = numero,
        Direccion = entrega.Direccion,
        Detalle = $"CP {entrega.CodigoPostal} · {entrega.Codigo}",
        // Domicilio en el fondo suave; punto de recogida en lima, para distinguirlos de un vistazo
        Tipo = entrega.Tipo == TipoEntrega.Cliente ? "Domicilio" : "Punto de recogida",
        ColorTipo = Color.FromArgb(entrega.Tipo == TipoEntrega.Cliente ? "#F3F6EF" : "#C8F04B")
    };
}
