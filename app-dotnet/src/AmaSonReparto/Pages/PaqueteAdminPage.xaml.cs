using System.Globalization;
using System.Net;
using AmaSon.Shared.Dtos;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace AmaSonReparto.Pages;

public partial class PaqueteAdminPage : ContentPage
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-ES");
    private readonly int? _idPaquete;
    private readonly string? _codigoBusqueda;
    private PaqueteAdminDto? _paquete;

    // Con el paquete ya cargado (al buscarlo) se enseña sin volver a pedirlo
    public PaqueteAdminPage(int idPaquete, PaqueteAdminDto? paquete = null)
    {
        InitializeComponent();
        _idPaquete = idPaquete;
        _paquete = paquete;
        SubtituloLabel.Text = $"Paquete {idPaquete}";
    }

    public PaqueteAdminPage(string codigo, string numero)
    {
        InitializeComponent();
        _codigoBusqueda = codigo;
        SubtituloLabel.Text = numero;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_paquete is not null && !Contenido.IsVisible)
            MostrarCargado(_paquete);
        else if (_paquete is null)
            await CargarAsync();
    }

    private async void OnReintentarClicked(object? sender, EventArgs e) => await CargarAsync();

    private async void OnPedidoClicked(object? sender, EventArgs e)
    {
        if (_paquete?.IdPedido is int idPedido)
            await Navigation.PushAsync(new PedidoDetallePage(idPedido));
    }

    private async Task CargarAsync()
    {
        Estado.IsVisible = Cargando.IsRunning = true;
        ErrorAviso.IsVisible = ReintentarButton.IsVisible = false;
        try
        {
            _paquete = _idPaquete is int id
                ? await AdminClient.ObtenerPaqueteAsync(id, CancellationToken.None)
                : await AdminClient.BuscarPaqueteAsync(_codigoBusqueda!, CancellationToken.None);
            MostrarCargado(_paquete);
        }
        catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.Unauthorized)
        {
            await Shell.Current.GoToAsync("//login");
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            Cargando.IsRunning = false;
            ErrorAviso.Texto = AdminClient.MensajeError(error);
            ErrorAviso.IsVisible = ReintentarButton.IsVisible = true;
        }
    }

    private void MostrarCargado(PaqueteAdminDto paquete)
    {
        Mostrar(paquete);
        Contenido.IsVisible = true;
        Estado.IsVisible = Cargando.IsRunning = false;
    }

    private void Mostrar(PaqueteAdminDto paquete)
    {
        Title = TituloLabel.Text = paquete.Numero;
        EstadoPaquete.Estado = paquete.Estado;
        EstadoPaquete.Texto = FilaPaquetePedido.TextoEstado(paquete.Estado);

        // El mismo QR que lleva la etiqueta (paquete.codigo_qr): el repartidor lo puede escanear desde esta pantalla
        ContenedorQr.Content = Qr(paquete.CodigoQr);

        // El del punto de recogida al que va (el mismo que tiene el punto en «Mi QR»)
        var tieneQrPunto = !string.IsNullOrWhiteSpace(paquete.CodigoPunto);
        TarjetaPunto.IsVisible = tieneQrPunto || paquete.Punto is not null || paquete.EntregadoEn == "punto_recogida";
        PuntoLabel.Text = paquete.Punto;
        PuntoLabel.IsVisible = !string.IsNullOrWhiteSpace(paquete.Punto);
        ContenedorQrPunto.IsVisible = tieneQrPunto;
        CodigoPuntoLabel.Text = paquete.CodigoPunto;
        CodigoPuntoLabel.IsVisible = tieneQrPunto;
        AyudaQrPunto.IsVisible = tieneQrPunto;
        SinQrPunto.IsVisible = !tieneQrPunto;
        if (tieneQrPunto)
        {
            ContenedorQrPunto.Content = Qr(paquete.CodigoPunto!);
        }
        Poner(Codigos,
            ("Id del paquete", paquete.IdPaquete.ToString(Espanol)),
            ("N.º de seguimiento", paquete.Numero),
            ("Código del QR", paquete.CodigoQr),
            ("Código de recogida", paquete.Punto is null ? null : paquete.CodigoRecogida));
        PedidoButton.IsVisible = paquete.IdPedido is not null;
        PedidoButton.Text = paquete.IdPedido is int idPedido ? $"Ver el {FilaPedidoAdmin.NumeroPedido(idPedido).ToLower(Espanol)}" : "";

        Poner(Destinatario,
            ("Nombre", paquete.Destinatario),
            ("Dirección", $"{paquete.Direccion}, {paquete.CodigoPostal}"),
            ("Punto de recogida", paquete.Punto),
            ("Teléfono", paquete.Telefono),
            ("Email", paquete.Email));

        Poner(Reparto,
            ("Ruta", paquete.IdRuta is int idRuta
                ? $"Ruta {idRuta}{(paquete.FechaRuta is DateOnly fecha ? $" · {fecha.ToString("dd/MM/yyyy", Espanol)}" : "")}"
                : "Sin asignar"),
            ("Repartidor", paquete.Repartidor),
            ("Vehículo", paquete.Matricula),
            ("Parada", paquete.Orden?.ToString(Espanol)),
            ("Entrega prevista", Fecha(paquete.FechaEstimada)),
            ("Entregado", Fecha(paquete.FechaEntrega)),
            ("Entregado en", paquete.EntregadoEn switch
            {
                "domicilio" => "Domicilio",
                "punto_recogida" => "Punto de recogida",
                _ => null
            }),
            ("DNI de quien lo recoge", paquete.DniReceptor));

        Poner(Envio,
            ("Remitente", paquete.Remitente),
            ("Sale de", paquete.Origen ?? "Almacén de amaSón"),
            ("Peso", $"{paquete.PesoKg.ToString("0.##", Espanol)} kg"));

        BindableLayout.SetItemsSource(Historial, paquete.Eventos
            .Select(evento => new DatoPaquete(Fecha(evento.Fecha)!,
                FilaPaquetePedido.TextoEstado(evento.Estado) + (evento.Ciudad is { Length: > 0 } ciudad ? $" · {ciudad}" : "")))
            .ToList());
        SinHistorialLabel.IsVisible = paquete.Eventos.Count == 0;
    }

    private static BarcodeGeneratorView Qr(string codigo) => new()
    {
        Format = BarcodeFormat.QrCode,
        Value = codigo,
        ForegroundColor = Colors.Black,
        BackgroundColor = Colors.White,
        BarcodeMargin = 0,
        WidthRequest = 220,
        HeightRequest = 220
    };

    // Solo los datos que tienen valor
    private static void Poner(BindableObject lista, params (string Nombre, string? Valor)[] datos) =>
        BindableLayout.SetItemsSource(lista, datos
            .Where(dato => !string.IsNullOrWhiteSpace(dato.Valor))
            .Select(dato => new DatoPaquete(dato.Nombre, dato.Valor!))
            .ToList());

    private static string? Fecha(DateTime? fecha) => fecha?.ToString("dd/MM/yyyy HH:mm", Espanol);
}

public sealed record DatoPaquete(string Nombre, string Valor);
