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

    internal async Task CargarAsync(bool silenciosa = false)
    {
        _carga?.Cancel();
        using var carga = new CancellationTokenSource();
        _carga = carga;
        if (!silenciosa)
        {
            MatriculaLabel.Text = "Tu ruta de hoy";
            EstadoLabel.Text = "Cargando pedidos y recogidas…";
            Reintentar.IsVisible = false;
            AvisoBorder.IsVisible = false;
            SeccionLabel.IsVisible = false;
            Entregas.ItemsSource = null;
        }

        try
        {
            var ruta = await RutaRepartoClient.ObtenerRutaActualAsync(carga.Token);
            carga.Token.ThrowIfCancellationRequested();
            AvisoBorder.IsVisible = Reintentar.IsVisible = false;
            if (ruta is null)
            {
                MatriculaLabel.Text = "Tu ruta de hoy";
                Entregas.ItemsSource = null;
                SeccionLabel.IsVisible = false;
                EstadoLabel.Text = "No tienes una ruta asignada.";
                return;
            }

            MatriculaLabel.Text = $"Furgoneta {ruta.Matricula}";
            var visitas = ruta.Visitas;
            var entregas = ruta.Entregas.Count;
            var recogidas = visitas.Count - entregas;
            EstadoLabel.Text = visitas.Count == 0 ? "Sin tareas pendientes" :
                (entregas == 1 ? "1 entrega" : $"{entregas} entregas") + " · " +
                (recogidas == 1 ? "1 recogida" : $"{recogidas} recogidas");
            if (ruta.AvisoPlan is not null)
            {
                AvisoLabel.Text = ruta.AvisoPlan;
                AvisoBorder.IsVisible = true;
            }

            Reintentar.IsVisible = ruta.AvisoPlan is not null;
            SeccionLabel.IsVisible = visitas.Count > 0;
            var numeros = visitas.Select(v => (v.Direccion, v.CodigoPostal)).Distinct()
                .Select((clave, i) => (clave, numero: i + 1)).ToDictionary(x => x.clave, x => x.numero);
            Entregas.ItemsSource = visitas.Select(v => FilaPedido.Crear(v, numeros[(v.Direccion, v.CodigoPostal)])).ToList();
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
        Tipo = (entrega.IdPaquete < 0 ? "Recoger" : "Entregar") +
            (entrega.Tipo == TipoEntrega.Cliente ? " · Domicilio" : " · Punto"),
        ColorTipo = Color.FromArgb(entrega.IdPaquete < 0 ? "#FFE2B8" : "#DBF4D6")
    };
}
