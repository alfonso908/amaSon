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

    private async void OnEscanearClicked(object? sender, EventArgs e) =>
        await Navigation.PushModalAsync(new EscanerPage(
            "Escanea el QR de un paquete o de un punto de recogida. También puedes escribir el código.", AbrirPorCodigoAsync));

    private async Task<ResultadoEscaner> AbrirPorCodigoAsync(string codigo)
    {
        try
        {
            if (CodigoPuntoRecogida.Parece(codigo))
            {
                var puntos = await AdminClient.ObtenerPuntosAsync(CancellationToken.None);
                var punto = puntos.FirstOrDefault(p => CodigoPuntoRecogida.Es(codigo, p.CodigoQr));
                return punto is null
                    ? new("No se encontró el punto de recogida de ese QR.", Bien: false)
                    : new($"Abriendo {punto.Nombre}…", AlCerrar: () => Navigation.PushAsync(new PuntoAdminPage(punto)));
            }

            var paquete = await AdminClient.BuscarPaqueteAsync(codigo, CancellationToken.None);
            return new($"Abriendo {paquete.Numero}…",
                AlCerrar: () => Navigation.PushAsync(new PaqueteAdminPage(paquete.IdPaquete, paquete)));
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            return new(AdminClient.MensajeError(error), Bien: false);
        }
    }

    private async Task CargarAsync()
    {
        _carga?.Cancel();
        using var carga = new CancellationTokenSource();
        _carga = carga;
        AvisoLista.IsVisible = ReintentarButton.IsVisible = false;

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

        EstadoLabel.Text = visibles.Count == 1 ? "1 pedido" : $"{visibles.Count} pedidos";
        AvisoLista.Tipo = Controles.TipoAviso.Vacio;
        AvisoLista.Texto = _pedidos.Count == 0 ? "Todavía no hay pedidos." : "Ningún pedido coincide con la búsqueda.";
        AvisoLista.IsVisible = visibles.Count == 0;
        Lista.ItemsSource = visibles.Select(FilaPedidoAdmin.Crear).ToList();
    }

    // El filtro elegido, en verde de marca; los demás, en blanco con borde
    private void MarcarFiltro()
    {
        foreach (var boton in Filtros.Children.OfType<Button>())
        {
            var elegido = (boton.CommandParameter as string ?? "") == _filtro;
            boton.Style = (Style)Application.Current!.Resources[elegido ? "BotonFiltroElegido" : "BotonFiltro"];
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
    public string Estado { get; init; } = "";
    public string Tono { get; init; } = "";   // El estado que da color a la etiqueta

    public static FilaPedidoAdmin Crear(PedidoResumenDto pedido)
    {
        return new FilaPedidoAdmin
        {
            Id = pedido.Id,
            Numero = NumeroPedido(pedido.Id),
            Cliente = pedido.Cliente,
            Detalle = $"{pedido.Fecha.ToString("d MMM, HH:mm", Espanol)} · "
                + (pedido.Articulos == 1 ? "1 artículo" : $"{pedido.Articulos} artículos"),
            Estado = TextoEstado(pedido.Estado),
            Tono = pedido.Estado
        };
    }

    public static string NumeroPedido(int id) => $"Pedido #{id:D4}";

    // Texto de cada estado (el mismo en la lista y en el detalle)
    public static string TextoEstado(string estado) => estado switch
    {
        "pendiente" => "Pendiente",
        "en_curso" => "En curso",
        "entregado" => "Entregado",
        "cancelado" => "Cancelado",
        _ => estado.Replace('_', ' ')
    };
}
