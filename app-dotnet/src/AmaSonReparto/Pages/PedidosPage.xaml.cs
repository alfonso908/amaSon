using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class PedidosPage : ContentPage, IQueryAttributable
{
    private CancellationTokenSource? _carga;
    private RutaRepartoDto? _ruta;
    private bool _gestionando;
    private static readonly string[] Filtros = ["Por repartir", "Entregados", "Incidencias abiertas", "Devoluciones"];
    private static readonly string[] Motivos = ["Destinatario ausente", "Dirección incorrecta", "Paquete dañado", "Otro motivo"];

    public PedidosPage()
    {
        InitializeComponent();
        Filtro.ItemsSource = Filtros;
        Filtro.SelectedIndex = (int)FiltroPedidos.Pendientes;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("filtro", out var filtro) && filtro is FiltroPedidos seleccion)
            Filtro.SelectedIndex = (int)seleccion;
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

    private async void OnEntregaSeleccionada(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not FilaPedido fila)
            return;

        Entregas.SelectedItem = null;
        if (!fila.Navegable || _gestionando)
            return;
        await Shell.Current.GoToAsync("//mapa", new ShellNavigationQueryParameters
        {
            ["paquete"] = fila.IdPaquete
        });
    }

    private void OnFiltroCambiado(object? sender, EventArgs e) => MostrarPedidos();

    private void MostrarPedidos()
    {
        if (_ruta is not { } ruta || Filtro.SelectedIndex < 0)
            return;

        var filtro = (FiltroPedidos)Filtro.SelectedIndex;
        var enCurso = ruta.Estado == "en_curso";
        var incidencias = ruta.Incidencias.ToDictionary(i => i.Paquete.IdPaquete);
        IEnumerable<FilaPedido> filas = filtro switch
        {
            FiltroPedidos.Pendientes => ruta.Entregas.Select((p, i) => FilaPedido.Crear(p,
                $"Parada {i + 1}", true, enCurso ? "Registrar incidencia" : null, incidencias.GetValueOrDefault(p.IdPaquete))),
            FiltroPedidos.Entregados => ruta.PaquetesEntregados.Select(p => FilaPedido.Crear(p, "Entregado")),
            FiltroPedidos.Incidencias => ruta.Incidencias.Where(i => i.Estado == EstadoIncidencia.Reintento)
                .Select(i => FilaPedido.Crear(i.Paquete, "Reintento pendiente", true, enCurso ? "Gestionar" : null, i)),
            _ => ruta.Incidencias.Where(i => i.Estado is EstadoIncidencia.PorDevolver or EstadoIncidencia.Devuelto)
                .OrderBy(i => i.Estado)
                .Select(i => FilaPedido.Crear(i.Paquete,
                    i.Estado == EstadoIncidencia.PorDevolver ? "Por devolver" : "Devuelto",
                    accion: enCurso && i.Estado == EstadoIncidencia.PorDevolver ? "Confirmar en base" : null, incidencia: i))
        };
        var lista = filas.ToList();
        SeccionLabel.Text = lista.Count == 0 ? filtro switch
        {
            FiltroPedidos.Pendientes => "Sin entregas pendientes",
            FiltroPedidos.Entregados => "Todavía no hay paquetes entregados",
            FiltroPedidos.Incidencias => "Sin incidencias abiertas",
            _ => "Sin devoluciones"
        } : Filtros[Filtro.SelectedIndex];
        SeccionLabel.IsVisible = true;
        Entregas.ItemsSource = lista;
    }

    private async void OnGestionarClicked(object? sender, EventArgs e)
    {
        if (_gestionando || _ruta is not { } ruta || sender is not Button { CommandParameter: FilaPedido fila })
            return;

        _gestionando = true;
        try
        {
            ActualizarJornadaRequest cambio;
            if (fila.Incidencia?.Estado == EstadoIncidencia.PorDevolver)
            {
                if (!await DisplayAlertAsync("Confirmar en base",
                    $"¿Has dejado el paquete {fila.Codigo} en la base?", "Confirmar", "Volver"))
                    return;
                cambio = new(AccionJornada.ConfirmarEnBase, fila.IdPaquete);
            }
            else
            {
                var motivo = await DisplayActionSheetAsync("Motivo de la incidencia", "Cancelar", null, Motivos);
                var indice = Array.IndexOf(Motivos, motivo);
                if (indice < 0)
                    return;
                const string reintentar = "Reintentar al final";
                const string llevarABase = "Llevar de vuelta a base";
                var accion = await DisplayActionSheetAsync("¿Qué harás con el paquete?", "Cancelar", null,
                    reintentar, llevarABase);
                if (accion is not (reintentar or llevarABase))
                    return;
                cambio = new(accion == reintentar ? AccionJornada.Reintentar : AccionJornada.LlevarABase,
                    fila.IdPaquete, (MotivoIncidencia)indice);
            }
            var error = await RutaRepartoClient.ActualizarJornadaAsync(ruta.Id, cambio);
            if (error is not null)
                await DisplayAlertAsync("Gestionar paquete", error, "Aceptar");
            await CargarAsync();
        }
        finally
        {
            _gestionando = false;
        }
    }

    private async Task CargarAsync()
    {
        _carga?.Cancel();
        using var carga = new CancellationTokenSource();
        _carga = carga;
        _ruta = null;
        MatriculaLabel.Text = "Tu ruta de hoy";
        EstadoLabel.Text = "Cargando tus entregas…";
        Reintentar.IsVisible = false;
        AvisoBorder.IsVisible = false;
        SeccionLabel.IsVisible = false;
        Filtro.IsVisible = false;
        Entregas.ItemsSource = null;

        try
        {
            var ruta = await RutaRepartoClient.ObtenerRutaActualAsync(carga.Token);
            carga.Token.ThrowIfCancellationRequested();
            if (ruta is null)
            {
                EstadoLabel.Text = "No tienes una ruta asignada.";
                return;
            }

            MatriculaLabel.Text = $"Furgoneta {ruta.Matricula}";
            EstadoLabel.Text = ruta.Estado switch
            {
                "planificada" => "Ruta planificada",
                "finalizada" => "Jornada cerrada",
                _ => "Ruta en curso"
            };
            if (ruta.AvisoPlan is not null)
            {
                AvisoLabel.Text = ruta.AvisoPlan;
                AvisoBorder.IsVisible = true;
            }

            Reintentar.IsVisible = ruta.AvisoPlan is not null;
            _ruta = ruta;
            Filtro.IsVisible = true;
            MostrarPedidos();
        }
        catch (OperationCanceledException) when (carga.IsCancellationRequested)
        {
        }
        catch (Exception error)
        {
            if (!carga.IsCancellationRequested)
            {
                EstadoLabel.Text = "No se pudo cargar la ruta";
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

    internal static string TextoMotivo(MotivoIncidencia motivo) => Motivos[(int)motivo];
}

internal enum FiltroPedidos { Pendientes, Entregados, Incidencias, Devoluciones }

public sealed class FilaPedido
{
    public int IdPaquete { get; init; }
    public string Codigo { get; init; } = "";
    public string Direccion { get; init; } = "";
    public string Detalle { get; init; } = "";
    public string Tipo { get; init; } = "";
    public Color ColorTipo { get; init; } = Colors.Transparent;
    public bool Navegable { get; init; }
    public string? Accion { get; init; }
    public bool TieneAccion => Accion is not null;
    public IncidenciaRutaDto? Incidencia { get; init; }

    public static FilaPedido Crear(EntregaDto entrega, string estado, bool navega = false,
        string? accion = null, IncidenciaRutaDto? incidencia = null) => new()
    {
        IdPaquete = entrega.IdPaquete,
        Codigo = entrega.Codigo,
        Direccion = entrega.Direccion,
        Detalle = $"{estado} · {entrega.Codigo}" + (incidencia is null ? ""
            : $"\n{PedidosPage.TextoMotivo(incidencia.Motivo)}"),
        Tipo = entrega.NombrePunto ?? (entrega.Tipo == TipoEntrega.Cliente ? "Domicilio" : "Punto de recogida"),
        ColorTipo = Color.FromArgb(entrega.Tipo == TipoEntrega.Cliente ? "#F3F6EF" : "#C8F04B"),
        Navegable = navega,
        Accion = accion,
        Incidencia = incidencia
    };
}
