using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class PedidosPage : ContentPage, IQueryAttributable
{
    private CancellationTokenSource? _carga;

    private GrupoPedidos[] _grupos = [];
    private bool _abriendo;
    private string? _filtro;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("filtro", out var filtro))
        {
            _filtro = filtro as string;
            if (_grupos.Length > 0) Filtrar();
        }
    }

    private void VerTodos(object? sender, EventArgs e)
    {
        _filtro = null;
        Busqueda.Text = "";
        Filtrar();
    }

    private string? _resumen;
    private string TituloFiltro => _filtro switch
    {
        "pendientes" => "Pedidos pendientes",
        "entregados" => "Pedidos entregados",
        "cancelados" => "Pedidos cancelados",
        "devoluciones" => "Devoluciones",
        "recogidas" => "Devoluciones recogidas",
        "porRecoger" => "Devoluciones pendientes",
        _ => "Pedidos"
    };

    private void Buscar(object? sender, TextChangedEventArgs e) => Filtrar();

    private void Filtrar()
    {
        var texto = Busqueda.Text?.Trim() ?? "";
        var grupos = _grupos.Select(g => new GrupoPedidos(_filtro switch
            {
                null => g.Titulo,
                "devoluciones" => g.Any(f => f.PuedeNavegar) ? "Por recoger" : "Recogidas",
                _ => TituloFiltro
            },
            g.Where(f => _filtro switch
            {
                "pendientes" => f.PuedeNavegar && f.IdPaquete > 0,
                "entregados" => f.Estado is "entregado" or "en_punto_recogida",
                "cancelados" => f.Estado == "cancelado",
                "devoluciones" => f.IdPaquete < 0,
                "recogidas" => f.IdPaquete < 0 && !f.PuedeNavegar,
                "porRecoger" => f.IdPaquete < 0 && f.PuedeNavegar,
                _ => true
            }).Where(f => texto.Length == 0 || f.Direccion.Contains(texto, StringComparison.CurrentCultureIgnoreCase)
                || f.Codigo.Contains(texto, StringComparison.CurrentCultureIgnoreCase)
                || f.Detalle.Contains(texto, StringComparison.CurrentCultureIgnoreCase))))
            .Where(g => g.Count != 0).ToArray();
        QuitarFiltro.IsVisible = _filtro != null;
        if (_resumen != null)
            EstadoLabel.Text = _filtro == null ? _resumen : $"{TituloFiltro} · {grupos.Sum(g => g.Count)}";
        SinResultados.Texto = texto.Length > 0 ? "Sin coincidencias. Prueba otro código o dirección."
            : $"Sin resultados para «{TituloFiltro}».";
        SinResultados.IsVisible = grupos.Length == 0 && (_grupos.Length > 0 || _filtro != null);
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
        _filtro = null;
        _resumen = null;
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
            QuitarFiltro.IsVisible = false;
            _resumen = null;
            MatriculaLabel.Text = "Tu ruta de hoy";
            EstadoLabel.Text = "Cargando pedidos y recogidas…";
            Reintentar.IsVisible = false;
            AvisoRuta.IsVisible = false;
            _grupos = [];
            CampoBusqueda.IsVisible = SinResultados.IsVisible = false;
            Entregas.ItemsSource = null;
        }

        try
        {
            var ruta = await RutaRepartoClient.ObtenerRutaActualAsync(carga.Token);
            carga.Token.ThrowIfCancellationRequested();
            AvisoRuta.IsVisible = Reintentar.IsVisible = false;
            if (ruta is null)
            {
                MatriculaLabel.Text = "Tu ruta de hoy";
                _grupos = [];
                CampoBusqueda.IsVisible = SinResultados.IsVisible = false;
                Entregas.ItemsSource = null;
                EstadoLabel.Text = "No tienes una ruta asignada.";
                return;
            }

            MatriculaLabel.Text = $"Vehículo {ruta.Matricula}.";
            var visitas = ruta.Visitas;
            var entregas = ruta.Entregas.Count;
            var recogidas = visitas.Count - entregas;
            _resumen = visitas.Count == 0 ? "Sin tareas pendientes" :
                (entregas == 1 ? "1 entrega" : $"{entregas} entregas") + " · " +
                (recogidas == 1 ? "1 recogida" : $"{recogidas} recogidas");
            if (ruta.AvisoPlan is not null)
            {
                AvisoRuta.Tipo = Controles.TipoAviso.Alerta;
                AvisoRuta.Texto = ruta.AvisoPlan;
                AvisoRuta.IsVisible = true;
            }

            Reintentar.IsVisible = ruta.AvisoPlan is not null;
            var numeros = RutaRepartoDto.NumerarParadas(visitas);
            var tramitados = ruta.PaquetesNoPendientes;
            GrupoPedidos[] grupos =
            [
                new("Entregas y recogidas pendientes",
                    visitas.Select(v => FilaPedido.Crear(v, numeros[v.IdPaquete], ruta.Atrasada))),
                new("Entregados", tramitados.Where(p => p.Estado is "entregado" or "en_punto_recogida")
                    .Select(p => FilaPedido.Crear(p))),
                new("Recogidos", ruta.Devoluciones.Where(d => d.Recogida).Select(FilaPedido.CrearRecogida)),
                new("Cancelados", tramitados.Where(p => p.Estado == "cancelado").Select(p => FilaPedido.Crear(p))),
                new("Otros estados", tramitados.Where(p => p.Estado is not ("entregado" or "en_punto_recogida" or "cancelado"))
                    .Select(p => FilaPedido.Crear(p)))
            ];
            _grupos = grupos.Where(grupo => grupo.Count > 0).ToArray();
            CampoBusqueda.IsVisible = _grupos.Length > 0;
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
                AvisoRuta.Tipo = Controles.TipoAviso.Error;
                AvisoRuta.Texto = RutaRepartoClient.MensajeError(error);
                AvisoRuta.IsVisible = true;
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
    public string? Estado { get; init; }
    public int IdPaquete { get; init; }
    public int? Numero { get; init; }
    public bool PuedeNavegar => Numero.HasValue;
    public string Direccion { get; init; } = "";
    public string Detalle { get; init; } = "";
    public string Tipo { get; init; } = "";
    public string Codigo { get; init; } = "";
    public string Tono { get; init; } = "";   // El estado que da color a la etiqueta
    public Color ColorFranja { get; init; } = Colors.Transparent;

    public static FilaPedido Crear(EntregaDto entrega, int? numero = null, bool atrasado = false) => new()
    {
        Estado = entrega.Estado,
        IdPaquete = entrega.IdPaquete,
        Numero = numero,
        Direccion = string.IsNullOrWhiteSpace(entrega.Direccion) ? "Dirección sin indicar" : entrega.Direccion,
        Codigo = entrega.Numero ?? entrega.Codigo,
        Detalle = (string.IsNullOrEmpty(entrega.CodigoPostal) ? "" : $"CP {entrega.CodigoPostal} · ") +
            (entrega.Tipo == TipoEntrega.Cliente ? "Domicilio" : "Punto de recogida"),
        Tipo = atrasado ? "Atrasado" : TextoEstado(entrega),
        Tono = atrasado ? "atrasado" : entrega.Estado ?? "pendiente",
        // Como en la web: verde lo que falta por hacer, melocotón lo cancelado y apagado lo ya hecho
        ColorFranja = (Color)Application.Current!.Resources[entrega.Estado == "cancelado" ? "Aviso" : numero.HasValue ? "Marca" : "Borde"]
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
