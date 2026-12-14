using System.Globalization;
using AmaSon.Shared.Dtos;

namespace AmaSonReparto.Pages;

public partial class InicioPage : ContentPage
{
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-ES");
    private CancellationTokenSource? _carga;
    private RutaRepartoDto? _ruta;
    private bool _actuando;

    public InicioPage() => InitializeComponent();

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

    private async void OnActualizar(object? sender, EventArgs e)
    {
        if (_actuando)
            Actualizar.IsRefreshing = false;
        else
            await CargarAsync();
    }

    private async Task CargarAsync()
    {
        _carga?.Cancel();
        using var carga = new CancellationTokenSource();
        _carga = carga;
        Accion.IsEnabled = false;
        Aviso.IsVisible = false;
        try
        {
            var ruta = await RutaRepartoClient.ObtenerRutaActualAsync(carga.Token);
            carga.Token.ThrowIfCancellationRequested();
            Mostrar(ruta);
        }
        catch (Exception error)
        {
            if (!carga.IsCancellationRequested)
            {
                Mostrar(null);
                AccionTitulo.Text = "No se pudo cargar tu ruta";
                Aviso.Text = RutaRepartoClient.MensajeError(error);
                Aviso.IsVisible = true;
            }
        }
        finally
        {
            if (_carga == carga)
            {
                _carga = null;
                Actualizar.IsRefreshing = false;
                Accion.IsEnabled = !_actuando;
            }
        }
    }

    private void Mostrar(RutaRepartoDto? ruta)
    {
        _ruta = ruta;
        Fecha.Text = (ruta?.Fecha ?? DateOnly.FromDateTime(DateTime.Today)).ToString("dddd d 'de' MMMM", Cultura);
        Resumen.IsVisible = ruta is not null;
        if (ruta is null)
        {
            Tarjeta("RUTA DE REPARTO", "Aún no tienes ruta asignada", null, "Actualizar");
            return;
        }

        var pendientes = ruta.Entregas.Count;
        var entregados = Math.Max(ruta.PaquetesEntregados.Count, ruta.EntregasHechas.Count);
        var retornos = ruta.Incidencias.Count(i => i.Estado == EstadoIncidencia.PorDevolver);
        var devueltos = ruta.Incidencias.Count(i => i.Estado == EstadoIncidencia.Devuelto);
        var resueltas = entregados + retornos + devueltos;
        var total = resueltas + pendientes;

        ProgresoTexto.Text = total == 0 ? "Sin paradas asignadas"
            : $"{resueltas} de {total} paradas resueltas";
        SemanticProperties.SetDescription(Progreso, ProgresoTexto.Text);
        Progreso.Progress = total == 0 ? 0 : (double)resueltas / total;
        Entregados.Text = Cantidad(entregados, "entregado", "entregados");
        Pendientes.Text = $"{pendientes} por repartir";
        Incidencias.Text = Cantidad(ruta.Incidencias.Count(i => i.Estado == EstadoIncidencia.Reintento),
            "incidencia", "incidencias");
        Devoluciones.Text = $"{retornos} por devolver";
        if (retornos > 0)
            Devoluciones.BackgroundColor = (Color)Application.Current!.Resources["Aviso"];
        else
            Devoluciones.BackgroundColor = (Color)Application.Current!.Resources["FondoSuave"];

        var furgoneta = $"Furgoneta {ruta.Matricula}";
        var siguiente = ruta.Entregas.FirstOrDefault();
        if (ruta.Estado == "planificada")
        {
            var resumen = $"{furgoneta} · {Cantidad(pendientes, "paquete", "paquetes")}";
            Tarjeta("RUTA PLANIFICADA", "Prepara la salida", siguiente is null ? resumen
                : $"{resumen}\nPrimera parada · {siguiente.Direccion}", "Empezar ruta", siguiente?.Codigo);
        }
        else if (ruta.Estado == "finalizada")
        {
            Tarjeta("JORNADA CERRADA", "Ruta finalizada", furgoneta, "Actualizar");
        }
        else if (siguiente is not null)
        {
            var destino = siguiente.NombrePunto ?? (siguiente.Tipo == TipoEntrega.Cliente ? "Domicilio" : "Punto de recogida");
            Tarjeta($"SIGUIENTE PARADA · {resueltas + 1} DE {total}", siguiente.Direccion,
                $"{destino} · {siguiente.CodigoPostal}", "Ir a la parada", siguiente.Codigo);
            Aviso.Text = ruta.AvisoPlan;
            Aviso.IsVisible = !string.IsNullOrEmpty(ruta.AvisoPlan);
        }
        else if (retornos > 0)
        {
            Tarjeta("REGRESO A BASE", $"Vuelve a base con {Cantidad(retornos, "paquete", "paquetes")}",
                $"{furgoneta} · Confirma cada devolución al llegar.", "Ver devoluciones");
        }
        else
        {
            Tarjeta("FIN DEL REPARTO", "Todo listo para cerrar", furgoneta, "Cerrar jornada");
        }
    }

    private void Tarjeta(string estado, string titulo, string? detalle, string accion, string? codigo = null)
    {
        Estado.Text = estado;
        AccionTitulo.Text = titulo;
        Detalle.Text = detalle;
        Detalle.IsVisible = detalle is not null;
        Codigo.Text = codigo;
        Codigo.IsVisible = codigo is not null;
        Accion.Text = accion;
        Accion.IsVisible = true;
    }

    private async void OnAccion(object? sender, EventArgs e)
    {
        if (_actuando)
            return;

        _actuando = true;
        Accion.IsEnabled = false;
        try
        {
            if (_ruta is not { } ruta || ruta.Estado == "finalizada")
                await CargarAsync();
            else if (ruta.Estado == "planificada")
                await CambiarJornadaAsync(ruta.Id, AccionJornada.Empezar);
            else if (ruta.Entregas.FirstOrDefault() is { } siguiente)
                await Shell.Current.GoToAsync("//mapa", new ShellNavigationQueryParameters { ["paquete"] = siguiente.IdPaquete });
            else if (ruta.Incidencias.Any(i => i.Estado == EstadoIncidencia.PorDevolver))
                await AbrirPedidosAsync(FiltroPedidos.Devoluciones);
            else if (await DisplayAlertAsync("Cerrar jornada", "¿Quieres dar por terminada esta ruta?", "Cerrar jornada", "Volver"))
                await CambiarJornadaAsync(ruta.Id, AccionJornada.Cerrar);
        }
        finally
        {
            _actuando = false;
            Accion.IsEnabled = true;
        }
    }

    private async Task CambiarJornadaAsync(int idRuta, AccionJornada accion)
    {
        var error = await RutaRepartoClient.ActualizarJornadaAsync(idRuta, new(accion));
        if (error is not null)
            await DisplayAlertAsync("Tu jornada", error, "Aceptar");
        await CargarAsync();
    }

    private async void OnPedidos(object? sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: string parametro }
            && Enum.TryParse<FiltroPedidos>(parametro, out var filtro))
            await AbrirPedidosAsync(filtro);
    }

    private static Task AbrirPedidosAsync(FiltroPedidos filtro) => Shell.Current.GoToAsync("//pedidos",
        new ShellNavigationQueryParameters { ["filtro"] = filtro });

    private static string Cantidad(int numero, string singular, string plural) =>
        $"{numero} {(numero == 1 ? singular : plural)}";
}
