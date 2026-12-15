using AmaSon.Shared;
using AmaSonReparto.Pages;

namespace AmaSonReparto;

public partial class AppShell : Shell
{
    private readonly IDispatcherTimer _consulta;
    private CancellationTokenSource? _sesion;
    private bool _consultando;
    private int[]? _pendientes;

    public AppShell()
    {
        InitializeComponent();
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
    }

#if ANDROID
    private sealed class PermisoAvisos : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
            [("android.permission.POST_NOTIFICATIONS", true)];
    }

    private static async Task NotificarAndroidAsync(string mensaje, CancellationToken token)
    {
        const string canal = "recogidas";
        var contexto = Android.App.Application.Context;
        var gestor = AndroidX.Core.App.NotificationManagerCompat.From(contexto);
        if (gestor != null && OperatingSystem.IsAndroidVersionAtLeast(26))
            gestor.CreateNotificationChannel(new Android.App.NotificationChannel(canal, "Recogidas",
                Android.App.NotificationImportance.High));
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
            await Permissions.RequestAsync<PermisoAvisos>();
        token.ThrowIfCancellationRequested();
        if (gestor == null || !gestor.AreNotificationsEnabled())
        {
            Android.Widget.Toast.MakeText(contexto, mensaje + ". Consulta Inicio.",
                Android.Widget.ToastLength.Long)?.Show();
            return;
        }
        var intent = contexto.PackageManager?.GetLaunchIntentForPackage(contexto.PackageName!);
        var aviso = new AndroidX.Core.App.NotificationCompat.Builder(contexto, canal);
        aviso.SetSmallIcon(Android.Resource.Drawable.IcDialogInfo);
        aviso.SetContentTitle(mensaje);
        aviso.SetContentText("Consulta las recogidas pendientes en Inicio.");
        aviso.SetAutoCancel(true);
        if (intent != null)
            aviso.SetContentIntent(Android.App.PendingIntent.GetActivity(contexto, 0, intent,
                Android.App.PendingIntentFlags.Immutable | Android.App.PendingIntentFlags.UpdateCurrent));
        gestor.Notify(901, aviso.Build());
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
                var mensaje = nuevas.Length == 1 ? "Nueva devolución para recoger" : $"{nuevas.Length} nuevas devoluciones";
#if ANDROID
                await NotificarAndroidAsync(mensaje, token);
#else
                await DisplayAlertAsync(mensaje, "Consulta las recogidas en Inicio.", "Entendido");
#endif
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
