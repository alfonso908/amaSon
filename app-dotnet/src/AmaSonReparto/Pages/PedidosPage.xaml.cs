using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class PedidosPage : ContentPage
{
    private CancellationTokenSource? _carga;

    private GrupoPedidos[] _grupos = [];
    private bool _abriendo;

    private void Buscar(object? sender, TextChangedEventArgs e) => Filtrar();

    private void Filtrar()
    {
        var texto = Busqueda.Text?.Trim() ?? "";
        var grupos = texto.Length == 0 ? _grupos : _grupos.Select(g => new GrupoPedidos(g.Titulo,
            g.Where(f => f.Direccion.Contains(texto, StringComparison.CurrentCultureIgnoreCase)
                || f.Detalle.Contains(texto, StringComparison.CurrentCultureIgnoreCase))))
            .Where(g => g.Count != 0).ToArray();
        SinResultados.IsVisible = grupos.Length == 0 && _grupos.Length > 0;
        Entregas.ItemsSource = grupos;
    }

    public PedidosPage()
    {
        InitializeComponent();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _grupos = [];
        Busqueda.Text = "";
        await CargarAsync();
    }

    protected override void OnDisappearing()
    {
        _carga?.Cancel();
        base.OnDisappearing();
    }

    private async void OnReintentarClicked(object? sender, EventArgs e) => await CargarAsync();

    private async void OnEntregaSeleccionada(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not FilaPedido fila)
            return;

        Entregas.SelectedItem = null;
        if (!fila.PuedeNavegar || _abriendo || _carga != null) return;
        _abriendo = true;
        try
        {
            await Shell.Current.GoToAsync("//mapa", new ShellNavigationQueryParameters
            {
                ["paquete"] = fila.IdPaquete
            });
        }
        finally { _abriendo = false; }
    }

    internal async Task CargarAsync(bool silenciosa = false)
    {
        if (_carga is { IsCancellationRequested: false }) return;
        using var carga = new CancellationTokenSource();
        _carga = carga;
        if (!silenciosa)
        {
            MatriculaLabel.Text = "Tu ruta de hoy";
            EstadoLabel.Text = "Cargando pedidos y recogidas…";
            Reintentar.IsVisible = false;
            AvisoBorder.IsVisible = false;
            _grupos = [];
            Busqueda.IsVisible = SinResultados.IsVisible = false;
            Entregas.ItemsSource = null;
        }

        try
        {
            var ruta = await RutaRepartoClient.ObtenerRutaActualAsync(carga.Token);
            carga.Token.ThrowIfCancellationRequested();
            AvisoBorder.IsVisible = Reintentar.IsVisible = false;
            if (ruta is null)
            {
                MatriculaLabel.Text = "Tu ruta de hoy";
                _grupos = [];
                Busqueda.IsVisible = SinResultados.IsVisible = false;
                Entregas.ItemsSource = null;
                EstadoLabel.Text = "No tienes una ruta asignada.";
                return;
            }

            MatriculaLabel.Text = $"Furgoneta {ruta.Matricula}";
            var visitas = ruta.Visitas;
            var entregas = ruta.Entregas.Count;
            var recogidas = visitas.Count - entregas;
            EstadoLabel.Text = visitas.Count == 0 ? "Sin tareas pendientes" :
                (entregas == 1 ? "1 entrega" : $"{entregas} entregas") + " · " +
                (recogidas == 1 ? "1 recogida" : $"{recogidas} recogidas");
            if (ruta.AvisoPlan is not null)
            {
                AvisoLabel.Text = ruta.AvisoPlan;
                AvisoBorder.IsVisible = true;
            }

            Reintentar.IsVisible = ruta.AvisoPlan is not null;
            var numeros = RutaRepartoDto.NumerarParadas(visitas);
            var tramitados = ruta.PaquetesNoPendientes;
            GrupoPedidos[] grupos =
            [
                new("Entregas y recogidas pendientes",
                    visitas.Select(v => FilaPedido.Crear(v, numeros[v.IdPaquete]))),
                new("Entregados", tramitados.Where(p => p.Estado is "entregado" or "en_punto_recogida")
                    .Select(p => FilaPedido.Crear(p))),
                new("Recogidos", ruta.Devoluciones.Where(d => d.Recogida).Select(FilaPedido.CrearRecogida)),
                new("Cancelados", tramitados.Where(p => p.Estado == "cancelado").Select(p => FilaPedido.Crear(p))),
                new("Otros estados", tramitados.Where(p => p.Estado is not ("entregado" or "en_punto_recogida" or "cancelado"))
                    .Select(p => FilaPedido.Crear(p)))
            ];
            _grupos = grupos.Where(grupo => grupo.Count > 0).ToArray();
            Busqueda.IsVisible = _grupos.Length > 0;
            Filtrar();
        }
        catch (Exception error)
        {
            if (!carga.IsCancellationRequested)
            {
                if (error is HttpRequestException { StatusCode: System.Net.HttpStatusCode.Unauthorized })
                {
                    _grupos = [];
                    Entregas.ItemsSource = null;
                    await Shell.Current.GoToAsync("//login");
                    return;
                }
                EstadoLabel.Text = _grupos.Length > 0 ? "Datos sin actualizar" : "No se pudo cargar la ruta";
                AvisoLabel.Text = RutaRepartoClient.MensajeError(error);
                AvisoBorder.IsVisible = true;
                Reintentar.IsVisible = true;
            }
        }
        finally
        {
            if (_carga == carga)
                _carga = null;
        }
    }
}

public sealed class GrupoPedidos(string titulo, IEnumerable<FilaPedido> filas) : List<FilaPedido>(filas)
{
    public string Titulo { get; } = titulo;
}

public sealed class FilaPedido
{
    public int IdPaquete { get; init; }
    public int? Numero { get; init; }
    public bool PuedeNavegar => Numero.HasValue;
    public string Direccion { get; init; } = "";
    public string Detalle { get; init; } = "";
    public string Tipo { get; init; } = "";
    public Color ColorTipo { get; init; } = Colors.Transparent;

    public static FilaPedido Crear(EntregaDto entrega, int? numero = null) => new()
    {
        IdPaquete = entrega.IdPaquete,
        Numero = numero,
        Direccion = string.IsNullOrWhiteSpace(entrega.Direccion) ? "Dirección sin indicar" : entrega.Direccion,
        Detalle = string.IsNullOrEmpty(entrega.CodigoPostal) ? entrega.Codigo : $"CP {entrega.CodigoPostal} · {entrega.Codigo}",
        Tipo = TextoEstado(entrega) +
            (entrega.Tipo == TipoEntrega.Cliente ? " · Domicilio" : " · Punto"),
        ColorTipo = (Color)Application.Current!.Resources[entrega.Estado == "cancelado" ? "CanceladoSuave"
            : entrega.IdPaquete < 0 && numero.HasValue ? "RecogidaSuave" : "EntregaSuave"]
    };

    public static FilaPedido CrearRecogida(DevolucionDto devolucion) =>
        Crear(new EntregaDto(-devolucion.Id, null, $"Devolución #{devolucion.Id}", devolucion.Direccion,
            devolucion.CodigoPostal, devolucion.Tipo) { Estado = "recogida" });

    private static string TextoEstado(EntregaDto entrega) => entrega.Estado switch
    {
        "en_preparacion" => "En preparación",
        "enviado" => "Enviado",
        "en_reparto" => "En reparto",
        "entregado" => "Entregado",
        "en_punto_recogida" => "En punto de recogida",
        "cancelado" => "Cancelado",
        "recogida" => "Recogido",
        "devuelto" => "Devuelto",
        { } estado => estado.Replace('_', ' '),
        null => entrega.IdPaquete < 0 ? "Por recoger" : "Por entregar"
    };
}
