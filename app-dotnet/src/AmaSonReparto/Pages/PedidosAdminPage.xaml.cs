using System.Globalization;
using System.Net;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class PedidosAdminPage : ContentPage
{
    private List<PedidoResumenDto> _pedidos = [];
    private string _filtro = "";   // "" = todos; si no, el estado ("pendiente", "en_curso"...)
    private CancellationTokenSource? _carga;

    public PedidosAdminPage()
    {
        InitializeComponent();
        MarcarFiltro();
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

    private void OnBuscarCambiado(object? sender, TextChangedEventArgs e) => Mostrar();

    private void OnFiltroClicked(object? sender, EventArgs e)
    {
        _filtro = (sender as Button)?.CommandParameter as string ?? "";
        MarcarFiltro();
        Mostrar();
    }

    private async void OnPedidoSeleccionado(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not FilaPedidoAdmin fila)
            return;

        Lista.SelectedItem = null;
        await Navigation.PushAsync(new PedidoDetallePage(fila.Id));
    }

    private async Task CargarAsync()
    {
        _carga?.Cancel();
        using var carga = new CancellationTokenSource();
        _carga = carga;
        AvisoBorder.IsVisible = ReintentarButton.IsVisible = false;

        try
        {
            _pedidos = await AdminClient.ObtenerPedidosAsync(carga.Token);
            carga.Token.ThrowIfCancellationRequested();
            Mostrar();
        }
        catch (HttpRequestException error) when (!carga.IsCancellationRequested && error.StatusCode == HttpStatusCode.Unauthorized)
        {
            await Shell.Current.GoToAsync("//login");
        }
        catch (Exception error)
        {
            if (!carga.IsCancellationRequested)
            {
                EstadoLabel.Text = "No se pudieron cargar los pedidos";
                AvisoLabel.Text = AdminClient.MensajeError(error);
                AvisoBorder.IsVisible = ReintentarButton.IsVisible = true;
            }
        }
        finally
        {
            Refresco.IsRefreshing = false;
            if (_carga == carga)
                _carga = null;
        }
    }

    // Aplica el filtro de estado y el buscador, y actualiza la lista y el resumen
    private void Mostrar()
    {
        var texto = BuscarEntry.Text?.Trim() ?? "";
        var numero = texto.TrimStart('#').TrimStart('0');
        var visibles = _pedidos
            .Where(pedido => _filtro == "" || pedido.Estado == _filtro)
            .Where(pedido => texto == ""
                || pedido.Cliente.Contains(texto, StringComparison.CurrentCultureIgnoreCase)
                || (numero != "" && pedido.Id.ToString(CultureInfo.InvariantCulture).StartsWith(numero, StringComparison.Ordinal)))
            .ToList();

        var total = visibles.Sum(pedido => pedido.Estado == "cancelado" ? 0 : pedido.Total);
        EstadoLabel.Text = visibles.Count == 1
            ? $"1 pedido · {FilaPedidoAdmin.Euros(total)}"
            : $"{visibles.Count} pedidos · {FilaPedidoAdmin.Euros(total)}";
        AvisoLabel.Text = _pedidos.Count == 0 ? "Todavía no hay pedidos." : "Ningún pedido coincide con la búsqueda.";
        AvisoBorder.IsVisible = visibles.Count == 0;
        Lista.ItemsSource = visibles.Select(FilaPedidoAdmin.Crear).ToList();
    }

    // El filtro elegido, en verde de marca; los demás, en blanco con borde
    private void MarcarFiltro()
    {
        foreach (var boton in Filtros.Children.OfType<Button>())
        {
            var elegido = (boton.CommandParameter as string ?? "") == _filtro;
            boton.Style = (Style)Application.Current!.Resources[elegido ? "BotonMarca" : "BotonSecundario"];
            boton.HeightRequest = 38;
            boton.MinimumHeightRequest = 38;
            boton.CornerRadius = 19;
            boton.Padding = new Thickness(16, 0);
            boton.FontSize = 13;
        }
    }
}

// Lo que enseña cada pedido de la lista
public sealed class FilaPedidoAdmin
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-ES");

    public int Id { get; init; }
    public string Numero { get; init; } = "";
    public string Cliente { get; init; } = "";
    public string Detalle { get; init; } = "";
    public string Total { get; init; } = "";
    public string Estado { get; init; } = "";
    public Color ColorEstado { get; init; } = Colors.Transparent;
    public Color ColorTextoEstado { get; init; } = Colors.Transparent;

    public static FilaPedidoAdmin Crear(PedidoResumenDto pedido)
    {
        var (texto, fondo, letra) = EstiloEstado(pedido.Estado);
        return new FilaPedidoAdmin
        {
            Id = pedido.Id,
            Numero = NumeroPedido(pedido.Id),
            Cliente = pedido.Cliente,
            Detalle = $"{pedido.Fecha.ToString("d MMM, HH:mm", Espanol)} · "
                + (pedido.Articulos == 1 ? "1 artículo" : $"{pedido.Articulos} artículos"),
            Total = Euros(pedido.Total),
            Estado = texto,
            ColorEstado = fondo,
            ColorTextoEstado = letra
        };
    }

    public static string NumeroPedido(int id) => $"Pedido #{id:D4}";

    public static string Euros(decimal importe) => importe.ToString("C", Espanol);

    // Texto y colores de la etiqueta de cada estado (los mismos en la lista y en el detalle)
    public static (string Texto, Color Fondo, Color Letra) EstiloEstado(string estado) => estado switch
    {
        "pendiente" => ("Pendiente", Color.FromArgb("#F3F6EF"), Color.FromArgb("#0F3D2E")),
        "en_curso" => ("En curso", Color.FromArgb("#0F3D2E"), Color.FromArgb("#C8F04B")),
        "entregado" => ("Entregado", Color.FromArgb("#C8F04B"), Color.FromArgb("#0F3D2E")),
        "cancelado" => ("Cancelado", Color.FromArgb("#FF9A76"), Color.FromArgb("#0F3D2E")),
        _ => (estado, Color.FromArgb("#F3F6EF"), Color.FromArgb("#0F3D2E"))
    };
}
