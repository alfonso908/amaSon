using System.Net;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class RepartidoresPage : ContentPage
{
    private enum Filtro { Activos, ConRuta, DeBaja }

    private CancellationTokenSource? _carga;
    private List<RepartidorDto> _repartidores = [];
    private Filtro _filtro = Filtro.Activos;

    public RepartidoresPage()
    {
        InitializeComponent();
        MostrarLista();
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

    private void OnActivosTocado(object? sender, TappedEventArgs e) => Filtrar(Filtro.Activos);

    private void OnEnRutaTocado(object? sender, TappedEventArgs e) => Filtrar(Filtro.ConRuta);

    private void OnBajaTocado(object? sender, TappedEventArgs e) => Filtrar(Filtro.DeBaja);

    private void Filtrar(Filtro filtro)
    {
        _filtro = filtro;
        MostrarLista();
    }

    private static bool Entra(RepartidorDto repartidor, Filtro filtro) => filtro switch
    {
        Filtro.ConRuta => repartidor.Activo && repartidor.Matricula is not null,
        Filtro.DeBaja => !repartidor.Activo,
        _ => repartidor.Activo
    };

    // Las cifras, cuál está elegida y los repartidores de ese grupo, por nombre (como llegan de la API)
    private void MostrarLista()
    {
        MostrarCifra(Filtro.Activos, ActivosBorder, ActivosLabel, ActivosTexto);
        MostrarCifra(Filtro.ConRuta, EnRutaBorder, EnRutaLabel, EnRutaTexto);
        MostrarCifra(Filtro.DeBaja, BajaBorder, BajaLabel, BajaTexto);

        var filas = _repartidores.Where(repartidor => Entra(repartidor, _filtro)).Select(FilaRepartidor.Crear).ToList();
        (SeccionLabel.Text, VacioAviso.Texto) = _filtro switch
        {
            Filtro.ConRuta => ("Con ruta hoy", "Ningún repartidor tiene ruta hoy."),
            Filtro.DeBaja => ("De baja", "No hay repartidores de baja."),
            _ => ("Repartidores activos", "No hay repartidores activos.")
        };
        VacioAviso.IsVisible = _repartidores.Count > 0 && filas.Count == 0;
        Lista.ItemsSource = filas;
    }

    private void MostrarCifra(Filtro filtro, Border tarjeta, Label cifra, Label texto)
    {
        var elegida = filtro == _filtro;
        cifra.Text = _repartidores.Count(repartidor => Entra(repartidor, filtro)).ToString();
        tarjeta.Style = Recurso<Style>(elegida ? "TarjetaMarca" : "Tarjeta");
        cifra.TextColor = Recurso<Color>(elegida ? "Boton" : "Marca");
        texto.TextColor = Recurso<Color>(elegida ? "Base" : "TextoSuave");
        SemanticProperties.SetDescription(tarjeta, $"{texto.Text}: {cifra.Text}{(elegida ? ", elegido" : "")}");
    }

    private static T Recurso<T>(string nombre) => (T)Application.Current!.Resources[nombre];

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

            EstadoLabel.Text = repartidores.Count == 0
                ? "Todavía no hay repartidores."
                : "Tu equipo y sus rutas de hoy";
            Cifras.IsVisible = repartidores.Count > 0;
            _repartidores = repartidores;
            MostrarLista();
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
    public string Email { get; init; } = "";
    public bool Activo { get; init; }
    public string Ruta { get; init; } = "";
    public bool TieneRuta { get; init; }
    public bool TienePaquetes { get; init; }
    public string Progreso { get; init; } = "";
    public double Avance { get; init; }   // De 0 a 1, para la barra
    public string TextoEstado => Activo ? "Activo" : "De baja";
    public string Tono => Activo ? "activo" : "baja";   // El estado que da color a la etiqueta
    public string TextoBoton => Activo ? "Dar de baja" : "Reactivar";
    // Dar de baja en el color de error, como las acciones de borrar de la web; Reactivar, como un enlace
    public Color ColorBoton => (Color)Application.Current!.Resources[Activo ? "Error" : "Enlace"];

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
