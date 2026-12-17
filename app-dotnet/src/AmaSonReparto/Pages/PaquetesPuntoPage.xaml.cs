using System.ComponentModel;
using System.Net;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class PaquetesPuntoPage : ContentPage
{
    private CancellationTokenSource? _carga;
    private readonly IDispatcherTimer _consulta;   // Con la pantalla abierta, los cambios de estado llegan solos
    private readonly HashSet<string> _abiertos = [];   // Envíos con sus cambios desplegados

    public PaquetesPuntoPage()
    {
        InitializeComponent();
        _consulta = Dispatcher.CreateTimer();
        _consulta.Interval = TimeSpan.FromSeconds(30);
        _consulta.Tick += async (_, _) =>
        {
            if (_carga is null)
                await CargarAsync(silenciosa: true);
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _consulta.Start();
        await CargarAsync();
    }

    protected override void OnDisappearing()
    {
        _consulta.Stop();
        _carga?.Cancel();
        base.OnDisappearing();
    }

    private async void OnRefrescando(object? sender, EventArgs e) => await CargarAsync();

    private async void OnReintentarClicked(object? sender, EventArgs e) => await CargarAsync();

    private void OnPaqueteTocado(object? sender, TappedEventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not FilaPaquetePunto { HayCambios: true } fila)
            return;

        fila.Abierto = !fila.Abierto;
        if (fila.Abierto)
            _abiertos.Add(fila.Codigo);
        else
            _abiertos.Remove(fila.Codigo);
    }

    // silenciosa: la consulta automática. No enseña "Cargando…" y, si falla, deja lo que ya se veía.
    private async Task CargarAsync(bool silenciosa = false)
    {
        _carga?.Cancel();
        using var carga = new CancellationTokenSource();
        _carga = carga;
        if (!silenciosa)
        {
            AvisoBorder.IsVisible = ReintentarButton.IsVisible = false;
            if (!Refresco.IsRefreshing)
                DireccionLabel.Text = "Cargando…";
        }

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
            // Primero los que ya están en el punto (el cliente puede venir a por ellos) y al final los terminados
            var filas = punto.Paquetes
                .OrderByDescending(paquete => paquete.Estado)
                .Concat(punto.Terminados)
                .Select(FilaPaquetePunto.Crear)
                .ToList();
            SeccionLabel.IsVisible = filas.Any(fila => fila.HayCambios);
            ReintentarButton.IsVisible = false;
            AvisoBorder.IsVisible = filas.Count == 0;
            AvisoLabel.Text = "No hay envíos para tu punto.";

            foreach (var fila in filas)
                fila.Abierto = _abiertos.Contains(fila.Codigo);
            // Si no ha cambiado nada no se toca la lista, para que no salte al principio mientras se lee
            if (Lista.ItemsSource is not List<FilaPaquetePunto> anteriores ||
                !anteriores.Select(fila => fila.Huella).SequenceEqual(filas.Select(fila => fila.Huella)))
                Lista.ItemsSource = filas;
        }
        catch (HttpRequestException error) when (!carga.IsCancellationRequested && error.StatusCode == HttpStatusCode.Unauthorized)
        {
            await Shell.Current.GoToAsync("//login");
        }
        catch (Exception error)
        {
            if (!carga.IsCancellationRequested && !silenciosa)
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
public sealed class FilaPaquetePunto : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<FilaCambio> Cambios { get; init; } = [];
    public bool HayCambios => Cambios.Count > 0;
    public string TextoAbrir => Abierto ? "Ocultar cambios ▴" : $"Ver cambios de estado ({Cambios.Count}) ▾";
    public string Huella => $"{Codigo}|{Estado}|{Detalle}|{Cambios.Count}";

    public bool Abierto
    {
        get;
        set
        {
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Abierto)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TextoAbrir)));
        }
    }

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
        var terminado = paquete.EstadoActual is "entregado" or "devuelto" or "cancelado";
        string detalle;
        if (terminado)
            detalle = paquete.Cambios.LastOrDefault() is { } ultimo
                ? $"{NombreEstado(paquete.EstadoActual!)} {Cuando(ultimo.Fecha.ToLocalTime())}"
                : NombreEstado(paquete.EstadoActual!);
        else if (enPunto)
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
            // "En el punto" en lima, como lo que está listo; el resto en el fondo suave
            // (los terminados, en los mismos tonos que usan las demás pantallas)
            Estado = paquete.EstadoActual is { } actual ? NombreEstado(actual) : enPunto ? "En el punto" : "En camino",
            ColorEstado = Color.FromArgb(paquete.EstadoActual switch
            {
                "entregado" => "#DBF4D6",
                "devuelto" => "#FFE2B8",
                "cancelado" => "#FFDCCA",
                _ => enPunto ? "#C8F04B" : "#F3F6EF"
            }),
            Cambios = paquete.Cambios.Reverse().Select((cambio, i) => new FilaCambio(
                NombreEstado(cambio.Estado), Cuando(cambio.Fecha.ToLocalTime()),
                Color.FromArgb(i == 0 ? "#0F3D2E" : "#E3E8DE"))).ToList(),
            Icono = paquete.EstadoActual is "devuelto" or "cancelado" ? "×" : enPunto || terminado ? "✓" : "→",
            ColorIcono = Color.FromArgb(enPunto ? "#0F3D2E" : "#F3F6EF"),
            ColorTextoIcono = Color.FromArgb(enPunto ? "#C8F04B" : "#0F3D2E")
        };
    }

    private static string NombreEstado(string estado) => estado switch
    {
        "en_preparacion" => "En preparación",
        "enviado" => "Enviado",
        "en_reparto" => "En reparto",
        "en_punto_recogida" => "En el punto",
        "entregado" => "Entregado",
        "devuelto" => "Devuelto",
        "cancelado" => "Cancelado",
        _ => estado
    };

    // "hoy a las 18:40", "ayer a las 18:40" o "12/12 a las 18:40"
    private static string Cuando(DateTime hora)
    {
        var dia = hora.Date == DateTime.Today ? "hoy"
            : hora.Date == DateTime.Today.AddDays(-1) ? "ayer"
            : hora.ToString("dd/MM");
        return $"{dia} a las {hora:HH:mm}";
    }
}

// Un cambio de estado dentro de un envío
public sealed record FilaCambio(string Estado, string Fecha, Color Color);
