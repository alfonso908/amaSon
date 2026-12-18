using System.Globalization;
using System.Net;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class PaquetesRutaPage : ContentPage
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-ES");
    private readonly RutaAdminDto _ruta;
    private List<PaqueteAdminDto> _paquetes = [];
    private bool _cargado;

    public PaquetesRutaPage(RutaAdminDto ruta)
    {
        InitializeComponent();
        _ruta = ruta;
        TituloLabel.Text = $"Ruta {ruta.Ruta.Id}";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_cargado)
            await CargarAsync();
    }

    private async void OnRefrescando(object? sender, EventArgs e) => await CargarAsync();

    private async void OnReintentarClicked(object? sender, EventArgs e) => await CargarAsync();

    private void OnBuscarCambiado(object? sender, TextChangedEventArgs e) => Mostrar();

    private async void OnPaqueteSeleccionado(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not FilaPaqueteRuta fila)
            return;

        Lista.SelectedItem = null;
        await Navigation.PushAsync(new PaqueteAdminPage(fila.Id));
    }

    private async Task CargarAsync()
    {
        AvisoLista.IsVisible = ReintentarButton.IsVisible = false;
        try
        {
            _paquetes = await AdminClient.ObtenerPaquetesDeRutaAsync(_ruta.Ruta.Id, CancellationToken.None);
            _cargado = true;
            Mostrar();
        }
        catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.Unauthorized)
        {
            await Shell.Current.GoToAsync("//login");
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            EstadoLabel.Text = Resumen();
            AvisoLista.Tipo = Controles.TipoAviso.Error;
            AvisoLista.Texto = AdminClient.MensajeError(error);
            AvisoLista.IsVisible = ReintentarButton.IsVisible = true;
        }
        finally
        {
            Refresco.IsRefreshing = false;
        }
    }

    private void Mostrar()
    {
        var texto = BuscarEntry.Text?.Trim() ?? "";
        var filas = _paquetes.Where(paquete => Coincide(paquete, texto)).Select(FilaPaqueteRuta.Crear).ToList();
        Lista.ItemsSource = filas;
        EstadoLabel.Text = _cargado
            ? $"{Resumen()} · {(_paquetes.Count == 1 ? "1 paquete" : $"{_paquetes.Count} paquetes")}"
            : Resumen();

        AvisoLista.IsVisible = _cargado && filas.Count == 0;
        if (AvisoLista.IsVisible)
        {
            AvisoLista.Tipo = Controles.TipoAviso.Info;
            AvisoLista.Texto = _paquetes.Count == 0 ? "Esta ruta no tiene paquetes." : "Ningún paquete coincide con la búsqueda.";
        }
    }

    private string Resumen() => $"{_ruta.Repartidor} · {_ruta.Ruta.Fecha.ToString("dd/MM/yyyy", Espanol)}";

    // Vale el número de seguimiento (entero, sin los ceros o solo la cifra), el id, el QR, el destinatario o la dirección.
    // Si se escribe un número o un código AMS, solo salen los paquetes con ese id o número (no los que lo llevan en la dirección).
    private static bool Coincide(PaqueteAdminDto paquete, string texto)
    {
        if (texto == "" || CodigoPaquete.Es(texto, paquete.CodigoQr, paquete.Numero))
            return true;

        if (CodigoPaquete.NumeroCompleto(texto) is string numero)
            return numero == paquete.Numero
                || CodigoPaquete.Id(texto) == paquete.IdPaquete
                || (texto.StartsWith("AMS", StringComparison.OrdinalIgnoreCase)
                    && paquete.Numero.Contains(texto.Replace(" ", ""), StringComparison.OrdinalIgnoreCase));

        return paquete.Destinatario.Contains(texto, StringComparison.CurrentCultureIgnoreCase)
            || paquete.Direccion.Contains(texto, StringComparison.CurrentCultureIgnoreCase);
    }
}

// Un paquete de la lista
public sealed class FilaPaqueteRuta
{
    public int Id { get; init; }
    public string Parada { get; init; } = "";
    public string Numero { get; init; } = "";
    public string Destinatario { get; init; } = "";
    public string Detalle { get; init; } = "";
    public string Estado { get; init; } = "";
    public string Tono { get; init; } = "";

    public static FilaPaqueteRuta Crear(PaqueteAdminDto paquete) => new()
    {
        Id = paquete.IdPaquete,
        Parada = paquete.Orden?.ToString(CultureInfo.InvariantCulture) ?? "–",
        Numero = paquete.Numero,
        Destinatario = paquete.Destinatario,
        Detalle = paquete.Punto is null
            ? $"Id {paquete.IdPaquete} · {paquete.Direccion}, {paquete.CodigoPostal}"
            : $"Id {paquete.IdPaquete} · Punto: {paquete.Punto}",
        Estado = FilaPaquetePedido.TextoEstado(paquete.Estado),
        Tono = paquete.Estado
    };
}
