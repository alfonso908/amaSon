using System.Globalization;
using System.Net;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class PedidoDetallePage : ContentPage
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-ES");
    private readonly int _idPedido;
    private bool _cargado;

    public PedidoDetallePage(int idPedido)
    {
        InitializeComponent();
        _idPedido = idPedido;
        Title = TituloLabel.Text = FilaPedidoAdmin.NumeroPedido(idPedido);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_cargado)
            await CargarAsync();
    }

    private async void OnReintentarClicked(object? sender, EventArgs e) => await CargarAsync();

    private async void OnVerPaqueteClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: FilaPaquetePedido paquete })
            await Navigation.PushAsync(new PaqueteAdminPage(paquete.CodigoQr, paquete.Codigo));
    }

    private async Task CargarAsync()
    {
        Estado.IsVisible = Cargando.IsRunning = true;
        ErrorAviso.IsVisible = ReintentarButton.IsVisible = false;
        try
        {
            Mostrar(await AdminClient.ObtenerPedidoAsync(_idPedido, CancellationToken.None));
            _cargado = true;
            Contenido.IsVisible = true;
            Estado.IsVisible = false;
        }
        catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.Unauthorized)
        {
            await Shell.Current.GoToAsync("//login");
        }
        catch (Exception error)
        {
            ErrorAviso.Texto = AdminClient.MensajeError(error);
            ErrorAviso.IsVisible = ReintentarButton.IsVisible = true;
        }
        finally
        {
            Cargando.IsRunning = false;
        }
    }

    private void Mostrar(PedidoDetalleDto pedido)
    {
        // Cabecera
        FechaLabel.Text = pedido.Fecha.ToString("dddd d 'de' MMMM, HH:mm", Espanol);
        EstadoPedido.Estado = pedido.Estado;
        EstadoPedido.Texto = FilaPedidoAdmin.TextoEstado(pedido.Estado);

        // Productos
        var unidades = pedido.Lineas.Sum(linea => linea.Cantidad);
        ProductosTitulo.Text = unidades == 1 ? "Productos · 1 artículo" : $"Productos · {unidades} artículos";
        BindableLayout.SetItemsSource(Lineas, pedido.Lineas.Select(FilaLineaPedido.Crear).ToList());

        // Cliente
        var cliente = pedido.Cliente;
        ClienteLabel.Text = cliente.Nombre;
        ContactoLabel.Text = string.Join(" · ", new[] { cliente.Email, cliente.Telefono }.Where(dato => !string.IsNullOrEmpty(dato)));
        ContactoLabel.IsVisible = ContactoLabel.Text != "";
        var direccion = string.Join(", ", new[] { cliente.Direccion, $"{cliente.CodigoPostal} {cliente.Ciudad}".Trim() }
            .Where(dato => !string.IsNullOrWhiteSpace(dato)));
        DireccionLabel.Text = direccion;
        DireccionLabel.IsVisible = direccion != "";
        PagoLabel.Text = $"Pedido por {Canal(pedido.Canal)} · pago {FormaPago(pedido.FormaPago)}";

        // Paquetes
        BindableLayout.SetItemsSource(Paquetes, pedido.Paquetes.Select(FilaPaquetePedido.Crear).ToList());
        SinPaquetesLabel.IsVisible = pedido.Paquetes.Count == 0;
    }

    private static string Canal(string canal) => canal switch
    {
        "web" => "la web",
        "telefono" => "teléfono",
        _ => canal
    };

    private static string FormaPago(string forma) => forma switch
    {
        "tarjeta" => "con tarjeta",
        "efectivo" => "en efectivo",
        "plazos" => "a plazos",
        "fecha_indicada" => "en fecha indicada",
        "fraccionado" => "fraccionado",
        _ => forma
    };
}

// Un producto del pedido
public sealed class FilaLineaPedido
{
    public string Cantidad { get; init; } = "";
    public string Producto { get; init; } = "";
    public string Detalle { get; init; } = "";

    public static FilaLineaPedido Crear(LineaPedidoDto linea) => new()
    {
        Cantidad = $"×{linea.Cantidad}",
        Producto = linea.Producto,
        Detalle = string.Join(" · ", new[] { linea.Categoria, linea.Sku }.Where(dato => !string.IsNullOrEmpty(dato)))
    };
}

// Un paquete del pedido
public sealed class FilaPaquetePedido
{
    public string Codigo { get; init; } = "";
    public string CodigoQr { get; init; } = "";
    public string Estado { get; init; } = "";
    public string Tono { get; init; } = "";   // El estado que da color a la etiqueta

    public static FilaPaquetePedido Crear(PaquetePedidoDto paquete) => new()
    {
        Codigo = paquete.Numero ?? paquete.Codigo,
        CodigoQr = paquete.Codigo,
        Tono = paquete.Atrasado ? "atrasado" : paquete.Estado,
        Estado = paquete.Atrasado ? "Atrasado" : TextoEstado(paquete.Estado)
    };

    public static string TextoEstado(string estado) => estado switch
    {
        "registrado" or "en_preparacion" => "En preparación",
        "enviado" => "Enviado",
        "en_reparto" => "En reparto",
        "en_punto" or "en_punto_recogida" => "En el punto",
        "entregado" => "Entregado",
        "devuelto" => "Devuelto",
        "cancelado" => "Cancelado",
        _ => estado
    };
}
