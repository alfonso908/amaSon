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

    private async Task CargarAsync()
    {
        Estado.IsVisible = Cargando.IsRunning = true;
        ErrorLabel.IsVisible = ReintentarButton.IsVisible = false;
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
            ErrorLabel.Text = AdminClient.MensajeError(error);
            ErrorLabel.IsVisible = ReintentarButton.IsVisible = true;
        }
        finally
        {
            Cargando.IsRunning = false;
        }
    }

    private void Mostrar(PedidoDetalleDto pedido)
    {
        // Cabecera
        NumeroLabel.Text = FilaPedidoAdmin.NumeroPedido(pedido.Id);
        FechaLabel.Text = pedido.Fecha.ToString("dddd d 'de' MMMM, HH:mm", Espanol);
        var (texto, fondo, letra) = FilaPedidoAdmin.EstiloEstado(pedido.Estado);
        EstadoLabel.Text = texto;
        EstadoLabel.TextColor = letra;
        // Sobre la cabecera verde, "En curso" (verde) no se vería: se pone en lima
        EstadoChip.BackgroundColor = pedido.Estado == "en_curso" ? Color.FromArgb("#C8F04B") : fondo;
        if (pedido.Estado == "en_curso")
            EstadoLabel.TextColor = Color.FromArgb("#0F3D2E");
        TotalCabeceraLabel.Text = Euros(pedido.Total);

        // Productos y totales
        var unidades = pedido.Lineas.Sum(linea => linea.Cantidad);
        ProductosTitulo.Text = unidades == 1 ? "Productos · 1 artículo" : $"Productos · {unidades} artículos";
        BindableLayout.SetItemsSource(Lineas, pedido.Lineas.Select(FilaLineaPedido.Crear).ToList());
        SubtotalLabel.Text = Euros(pedido.Subtotal);
        EnvioLabel.Text = pedido.CosteEnvio == 0 ? "Gratis" : Euros(pedido.CosteEnvio);
        ImpuestosLabel.Text = Euros(pedido.Impuestos);
        TotalLabel.Text = Euros(pedido.Total);

        // Cliente
        var cliente = pedido.Cliente;
        ClienteLabel.Text = cliente.Nombre;
        InicialesLabel.Text = PerfilPage.Iniciales(cliente.Nombre);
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

    private static string Euros(decimal importe) => FilaPedidoAdmin.Euros(importe);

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
    public string Importe { get; init; } = "";

    public static FilaLineaPedido Crear(LineaPedidoDto linea) => new()
    {
        Cantidad = $"×{linea.Cantidad}",
        Producto = linea.Producto,
        Detalle = string.Join(" · ", new[]
        {
            linea.Categoria, linea.Sku,
            linea.Cantidad > 1 ? $"{FilaPedidoAdmin.Euros(linea.PrecioUnitario)} / ud." : null
        }.Where(dato => !string.IsNullOrEmpty(dato))),
        Importe = FilaPedidoAdmin.Euros(linea.Importe)
    };
}

// Un paquete del pedido
public sealed class FilaPaquetePedido
{
    public string Codigo { get; init; } = "";
    public string Estado { get; init; } = "";

    public static FilaPaquetePedido Crear(PaquetePedidoDto paquete) => new()
    {
        Codigo = paquete.Codigo,
        Estado = paquete.Estado switch
        {
            "registrado" or "en_preparacion" => "En preparación",
            "enviado" => "Enviado",
            "en_reparto" => "En reparto",
            "en_punto" => "En el punto",
            "entregado" => "Entregado",
            "devuelto" => "Devuelto",
            "cancelado" => "Cancelado",
            var otro => otro
        }
    };
}
