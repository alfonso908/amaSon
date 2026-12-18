using AmaSon.Shared;
using AmaSon.Shared.Dtos;
using AmaSonReparto.Pages;

namespace AmaSonReparto;

public partial class AppShell : Shell
{
    private readonly IDispatcherTimer _consulta;
    private CancellationTokenSource? _sesion;
    private bool _consultando;
    private int[]? _pendientes;

    // Administrador: cada cuánto se mira si alguna furgoneta se ha salido de su ruta, esté en la pestaña que esté
    private static readonly TimeSpan EsperaEntreDesvios = TimeSpan.FromSeconds(10);
    private readonly IDispatcherTimer _vigilancia;
    private readonly HashSet<int> _desviadosAvisados = [];
    private CancellationTokenSource? _sesionAdmin;
    private bool _vigilando;

    public AppShell()
    {
        InitializeComponent();
#if ANDROID
        // Hora y batería en claro sobre la cabecera verde, y en oscuro sobre la blanca del acceso
        Navigated += (_, _) =>
        {
            if (Platform.CurrentActivity?.Window is { } ventana)
                AndroidX.Core.View.WindowCompat.GetInsetsController(ventana, ventana.DecorView)!
                    .AppearanceLightStatusBars = CurrentItem?.CurrentItem?.CurrentItem?.Route == "login";
        };
#endif
        // Se apunta cada pestaña visitada, para poder volver a la anterior (ver Volver)
        Navigated += (_, _) => Volver.Registrar(this);
        _consulta = Dispatcher.CreateTimer();
        _consulta.Interval = TimeSpan.FromSeconds(30);
        _consulta.Tick += async (_, _) => await ConsultarAsync();
        Navigated += async (_, _) =>
        {
            if (CurrentItem?.Route != "principal" || Preferences.Get("rol", "") != Roles.Repartidor)
            {
                _consulta.Stop();
                _sesion?.Cancel();
                _sesion?.Dispose();
                _sesion = null;
                _pendientes = null;
                return;
            }
            if (_sesion != null) return;
            _sesion = new();
            _consulta.Start();
            await ConsultarAsync();
        };

        _vigilancia = Dispatcher.CreateTimer();
        _vigilancia.Interval = EsperaEntreDesvios;
        _vigilancia.Tick += async (_, _) => await VigilarDesviosAsync();
        Navigated += async (_, _) =>
        {
            if (CurrentItem?.Route != "admin" || Preferences.Get("rol", "") != Roles.Administrador)
            {
                _vigilancia.Stop();
                _sesionAdmin?.Cancel();
                _sesionAdmin?.Dispose();
                _sesionAdmin = null;
                _desviadosAvisados.Clear();
                return;
            }
            if (_sesionAdmin != null) return;
            _sesionAdmin = new();
            _vigilancia.Start();
            await VigilarDesviosAsync();
        };
    }

    // Avisa una vez por cada desvío: si la furgoneta vuelve a su ruta y se sale otra vez, avisa de nuevo
    private async Task VigilarDesviosAsync()
    {
        if (_sesionAdmin == null || _vigilando) return;
        var token = _sesionAdmin.Token;
        _vigilando = true;
        try
        {
            var posiciones = await AdminClient.ObtenerPosicionesAsync(token);
            token.ThrowIfCancellationRequested();
            var desviadas = posiciones.Where(posicion => posicion.DesviadoDesde is not null).ToArray();
            _desviadosAvisados.IntersectWith(desviadas.Select(posicion => posicion.IdRepartidor));
            foreach (var desviada in desviadas.Where(posicion => _desviadosAvisados.Add(posicion.IdRepartidor)))
            {
                var titulo = $"{desviada.Repartidor} se ha salido de su ruta";
                var detalle = $"{AdminMapaPage.TextoDesvio(desviada)} · Furgoneta {desviada.Matricula}";
#if ANDROID
                await NotificarAndroidAsync("desvios", "Desvíos de ruta", 1000 + desviada.IdRepartidor, titulo, detalle, token);
#else
                await DisplayAlertAsync(titulo, detalle, "Entendido");
#endif
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException)
        {
            // Si no hay conexión, reintentar en la siguiente consulta.
        }
        finally { _vigilando = false; }
    }

    // Botón "atrás" de Android: hace lo mismo que el botón ← de la pantalla.
    // Si no hay adónde volver, se deja que Android haga lo de siempre (salir de la app).
    protected override bool OnBackButtonPressed()
    {
        var pagina = CurrentPage;
        if (pagina is null || pagina.Navigation.ModalStack.Count > 0 || pagina.Navigation.NavigationStack.Count > 1)
            return base.OnBackButtonPressed();

        if (!Volver.PuedeVolver(pagina))
            return base.OnBackButtonPressed();

        Dispatcher.Dispatch(async () => await Volver.VolverAsync(pagina));
        return true;
    }

#if ANDROID
    private sealed class PermisoAvisos : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
            [("android.permission.POST_NOTIFICATIONS", true)];
    }

    private static async Task NotificarAndroidAsync(
        string canal, string nombreCanal, int id, string titulo, string detalle, CancellationToken token)
    {
        var contexto = Android.App.Application.Context;
        var gestor = AndroidX.Core.App.NotificationManagerCompat.From(contexto);
        if (gestor != null && OperatingSystem.IsAndroidVersionAtLeast(26))
            gestor.CreateNotificationChannel(new Android.App.NotificationChannel(canal, nombreCanal,
                Android.App.NotificationImportance.High));
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
            await Permissions.RequestAsync<PermisoAvisos>();
        token.ThrowIfCancellationRequested();
        if (gestor == null || !gestor.AreNotificationsEnabled())
        {
            Android.Widget.Toast.MakeText(contexto, $"{titulo}. {detalle}",
                Android.Widget.ToastLength.Long)?.Show();
            return;
        }
        var intent = contexto.PackageManager?.GetLaunchIntentForPackage(contexto.PackageName!);
        var aviso = new AndroidX.Core.App.NotificationCompat.Builder(contexto, canal);
        aviso.SetSmallIcon(Android.Resource.Drawable.IcDialogInfo);
        aviso.SetContentTitle(titulo);
        aviso.SetContentText(detalle);
        aviso.SetAutoCancel(true);
        if (intent != null)
            aviso.SetContentIntent(Android.App.PendingIntent.GetActivity(contexto, 0, intent,
                Android.App.PendingIntentFlags.Immutable | Android.App.PendingIntentFlags.UpdateCurrent));
        gestor.Notify(id, aviso.Build());
    }
#endif

    private async Task ConsultarAsync()
    {
        if (_sesion == null || _consultando) return;
        var token = _sesion.Token;
        _consultando = true;
        try
        {
            var email = Preferences.Get("email", "");
            var devoluciones = await RutaRepartoClient.DevolucionesAsync(token) ?? [];
            token.ThrowIfCancellationRequested();
            string Clave(int id) => $"devolucion-avisada-{email}-{id}";
            var nuevas = devoluciones.Where(d => !d.Recogida && !Preferences.Get(Clave(d.Id), false)).ToArray();
            if (nuevas.Length > 0)
            {
                var mensaje = nuevas.Length == 1 ? "Nueva devolución para recoger" : $"{nuevas.Length} nuevas devoluciones para recoger";
                var donde = string.Join("\n", nuevas.Select(d => $"• {d.Direccion}, {d.CodigoPostal}"
                    + (d.Tipo == TipoEntrega.PuntoRecogida ? " (punto de recogida)" : "")));
#if ANDROID
                await NotificarAndroidAsync("recogidas", "Recogidas", 901, mensaje,
                    "Recógela antes de volver al almacén. Está en tu ruta.", token);
#endif
                // También dentro de la app, para que no pase desapercibida: se ha añadido al final de la ruta
                await DisplayAlertAsync(mensaje,
                    $"{donde}\n\nSe ha añadido a tu ruta: recógela antes de volver al almacén (escanea la etiqueta del paquete).",
                    "Entendido");
                token.ThrowIfCancellationRequested();
                foreach (var d in nuevas) Preferences.Set(Clave(d.Id), true);
            }
            var pendientes = devoluciones.Where(d => !d.Recogida).Select(d => d.Id).ToArray();
            if (CurrentPage is PedidosPage pedidos && (_pendientes == null || !_pendientes.SequenceEqual(pendientes)))
                await pedidos.CargarAsync(silenciosa: true);
            _pendientes = pendientes;
            if (CurrentPage is InicioPage inicio)
                await inicio.RefrescarRutaAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException
            or System.Text.Json.JsonException)
        {
            // Si no hay conexión, reintentar en la siguiente consulta.
        }
        finally { _consultando = false; }
    }
}
