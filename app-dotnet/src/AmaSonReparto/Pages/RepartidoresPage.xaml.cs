using System.Net;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class RepartidoresPage : ContentPage
{
    private CancellationTokenSource? _carga;

    public RepartidoresPage()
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

    private async void OnRefrescando(object? sender, EventArgs e) => await CargarAsync();

    private async void OnNuevoClicked(object? sender, EventArgs e)
    {
        // Al cerrar el formulario (si se ha creado alguno), la lista se recarga
        await Navigation.PushModalAsync(new NuevoRepartidorPage(async () => await CargarAsync()));
    }

    private async void OnVerRutaClicked(object? sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is not FilaRepartidor fila)
            return;

        await Shell.Current.GoToAsync("//rutas", new ShellNavigationQueryParameters
        {
            ["repartidor"] = fila.Id
        });
    }

    private async void OnCambiarActivoClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: FilaRepartidor fila } boton)
            return;

        var activar = !fila.Activo;
        var confirmar = activar
            ? await DisplayAlertAsync("Reactivar repartidor",
                $"{fila.Nombre} podrá volver a iniciar sesión en la app.", "Reactivar", "Cancelar")
            : await DisplayAlertAsync("Dar de baja",
                $"{fila.Nombre} no podrá iniciar sesión. Sus rutas y entregas se conservan y puedes reactivarlo cuando quieras.",
                "Dar de baja", "Cancelar");
        if (!confirmar)
            return;

        boton.IsEnabled = false;
        var error = await AdminClient.CambiarActivoAsync(fila.Id, activar);
        boton.IsEnabled = true;
        if (error is not null)
        {
            await DisplayAlertAsync("No se pudo cambiar", error, "Vale");
            return;
        }
        await CargarAsync();
    }

    private async Task CargarAsync()
    {
        _carga?.Cancel();
        using var carga = new CancellationTokenSource();
        _carga = carga;
        ReintentarButton.IsVisible = false;
        if (!Refresco.IsRefreshing)
            EstadoLabel.Text = "Cargando…";

        try
        {
            var repartidores = await AdminClient.ObtenerRepartidoresAsync(carga.Token);
            carga.Token.ThrowIfCancellationRequested();

            var activos = repartidores.Count(repartidor => repartidor.Activo);
            var enRuta = repartidores.Count(repartidor => repartidor.Activo && repartidor.Matricula is not null);
            EstadoLabel.Text = repartidores.Count == 0
                ? "Todavía no hay repartidores."
                : "Tu equipo y sus rutas de hoy";
            ActivosLabel.Text = activos.ToString();
            EnRutaLabel.Text = enRuta.ToString();
            BajaLabel.Text = (repartidores.Count - activos).ToString();
            Cifras.IsVisible = repartidores.Count > 0;
            // Primero los activos; dentro de cada grupo, por nombre (como llegan de la API)
            Lista.ItemsSource = repartidores
                .OrderByDescending(repartidor => repartidor.Activo)
                .Select(FilaRepartidor.Crear)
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
                EstadoLabel.Text = AdminClient.MensajeError(error);
                ReintentarButton.IsVisible = true;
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

// Lo que enseña cada fila de la lista
public sealed class FilaRepartidor
{
    public int Id { get; init; }
    public string Nombre { get; init; } = "";
    public string Iniciales { get; init; } = "";
    public string Email { get; init; } = "";
    public bool Activo { get; init; }
    public string Ruta { get; init; } = "";
    public bool TieneRuta { get; init; }
    public bool TienePaquetes { get; init; }
    public string Progreso { get; init; } = "";
    public double Avance { get; init; }   // De 0 a 1, para la barra
    public string TextoEstado => Activo ? "Activo" : "De baja";
    public Color ColorEstado => Color.FromArgb(Activo ? "#C8F04B" : "#FF9A76");
    public Color ColorAvatar => Color.FromArgb(Activo ? "#0F3D2E" : "#E3E8DE");
    public Color ColorTextoAvatar => Color.FromArgb(Activo ? "#C8F04B" : "#5F6F68");
    public string TextoBoton => Activo ? "Dar de baja" : "Reactivar";
    // Dar de baja en gris (discreto); Reactivar en verde de marca, que es lo que se busca en un repartidor de baja
    public Color ColorBoton => Color.FromArgb(Activo ? "#5F6F68" : "#0F3D2E");
    public double Opacidad => Activo ? 1 : 0.75;

    public static FilaRepartidor Crear(RepartidorDto repartidor)
    {
        var total = repartidor.Pendientes + repartidor.Entregadas;
        var ruta = repartidor.Matricula is null
            ? "Sin ruta asignada hoy"
            : $"{repartidor.Matricula} · {(repartidor.EstadoRuta == "en_curso" ? "En curso" : "Planificada")}"
              + (total == 0 ? " · sin paquetes" : "");
        return new FilaRepartidor
        {
            Id = repartidor.Id,
            Nombre = repartidor.Nombre,
            Iniciales = PerfilPage.Iniciales(repartidor.Nombre),
            Email = repartidor.Email,
            Activo = repartidor.Activo,
            Ruta = ruta,
            TieneRuta = repartidor.Matricula is not null,
            TienePaquetes = total > 0,
            Progreso = $"{repartidor.Entregadas}/{total} entregados",
            Avance = total == 0 ? 0 : (double)repartidor.Entregadas / total
        };
    }
}
