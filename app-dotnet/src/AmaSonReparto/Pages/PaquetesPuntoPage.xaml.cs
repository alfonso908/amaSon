using System.Net;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class PaquetesPuntoPage : ContentPage
{
    private CancellationTokenSource? _carga;

    public PaquetesPuntoPage()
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

    private async Task CargarAsync()
    {
        _carga?.Cancel();
        using var carga = new CancellationTokenSource();
        _carga = carga;
        AvisoBorder.IsVisible = ReintentarButton.IsVisible = false;
        if (!Refresco.IsRefreshing)
            DireccionLabel.Text = "Cargando…";

        try
        {
            var punto = await PuntoClient.ObtenerAsync(carga.Token);
            carga.Token.ThrowIfCancellationRequested();

            NombreLabel.Text = punto.Nombre;
            DireccionLabel.Text = $"{punto.Direccion}, {punto.CodigoPostal}";
            var enPunto = punto.Paquetes.Count(paquete => paquete.Estado == EstadoPaquetePunto.EnElPunto);
            EnPuntoLabel.Text = enPunto.ToString();
            EnCaminoLabel.Text = (punto.Paquetes.Count - enPunto).ToString();
            Cifras.IsVisible = true;
            SeccionLabel.IsVisible = punto.Paquetes.Count > 0;
            if (punto.Paquetes.Count == 0)
            {
                AvisoLabel.Text = "Hoy no hay paquetes para tu punto.";
                AvisoBorder.IsVisible = true;
            }

            // Primero los que ya están en el punto (el cliente puede venir a por ellos)
            Lista.ItemsSource = punto.Paquetes
                .OrderByDescending(paquete => paquete.Estado)
                .Select(FilaPaquetePunto.Crear)
                .ToList();
        }
        catch (HttpRequestException error) when (!carga.IsCancellationRequested && error.StatusCode == HttpStatusCode.Unauthorized)
        {
            await Shell.Current.GoToAsync("//login");
        }
        catch (Exception error)
        {
            if (!carga.IsCancellationRequested)
            {
                DireccionLabel.Text = "";
                AvisoLabel.Text = PuntoClient.MensajeError(error);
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
}

// Lo que enseña cada paquete de la lista
public sealed class FilaPaquetePunto
{
    public string Codigo { get; init; } = "";
    public string Detalle { get; init; } = "";
    public string Estado { get; init; } = "";
    public string Icono { get; init; } = "";
    public Color ColorEstado { get; init; } = Colors.Transparent;
    public Color ColorIcono { get; init; } = Colors.Transparent;
    public Color ColorTextoIcono { get; init; } = Colors.Transparent;

    public static FilaPaquetePunto Crear(PaquetePuntoDto paquete)
    {
        var enPunto = paquete.Estado == EstadoPaquetePunto.EnElPunto;
        string detalle;
        if (enPunto)
            detalle = paquete.Llegada is DateTime llegada
                ? $"Llegó {Cuando(llegada.ToLocalTime())} · espera al cliente"
                : "Espera al cliente";
        else
            detalle = paquete.Matricula is null
                ? "Pendiente de salir del almacén"
                : $"En la furgoneta {paquete.Matricula}" + (paquete.Repartidor is null ? "" : $" · {paquete.Repartidor}");

        return new FilaPaquetePunto
        {
            Codigo = paquete.Codigo,
            Detalle = detalle,
            // "En el punto" en lima, como lo que está listo; "En camino" en el fondo suave
            Estado = enPunto ? "En el punto" : "En camino",
            ColorEstado = Color.FromArgb(enPunto ? "#C8F04B" : "#F3F6EF"),
            Icono = enPunto ? "✓" : "→",
            ColorIcono = Color.FromArgb(enPunto ? "#0F3D2E" : "#F3F6EF"),
            ColorTextoIcono = Color.FromArgb(enPunto ? "#C8F04B" : "#0F3D2E")
        };
    }

    // "hoy a las 18:40", "ayer a las 18:40" o "12/12 a las 18:40"
    private static string Cuando(DateTime hora)
    {
        var dia = hora.Date == DateTime.Today ? "hoy"
            : hora.Date == DateTime.Today.AddDays(-1) ? "ayer"
            : hora.ToString("dd/MM");
        return $"{dia} a las {hora:HH:mm}";
    }
}
