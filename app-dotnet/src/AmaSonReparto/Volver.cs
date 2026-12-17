namespace AmaSonReparto;

// "Volver atrás" en toda la app.
// - Una pantalla abierta encima de otra (el detalle de un pedido, una entrega, un formulario de alta)
//   se cierra y se vuelve a la de debajo.
// - En las pestañas se vuelve a la pestaña en la que se estaba antes. Para eso se apunta aquí cada
//   pestaña que se visita (AppShell avisa con cada navegación).
// Lo usan el botón ← de cada pantalla (Controles/BotonVolver) y el botón "atrás" de Android.
public static class Volver
{
    private const int MaximoHistorial = 30;

    private static readonly List<string> Historial = [];   // Rutas de pestaña: "rutas", "pedidos-admin"...
    private static string? _barra;                         // La barra de pestañas actual (según el rol)
    private static string? _actual;
    private static bool _volviendo;

    public static event Action? Cambio;   // Para que los botones ← se enseñen u oculten

    // AppShell lo llama tras cada navegación
    public static void Registrar(Shell shell)
    {
        var barra = shell.CurrentItem?.Route;
        var pestaña = shell.CurrentItem?.CurrentItem?.CurrentItem?.Route;

        // Al cerrar sesión o entrar con otro rol (otra barra), el historial empieza de cero
        if (barra != _barra)
        {
            Historial.Clear();
            _barra = barra;
            _actual = null;
        }

        if (pestaña is not null && pestaña != _actual)
        {
            if (_actual is not null && !_volviendo)
            {
                Historial.Add(_actual);
                if (Historial.Count > MaximoHistorial)
                    Historial.RemoveAt(0);
            }
            _actual = pestaña;
        }
        _volviendo = false;
        Cambio?.Invoke();
    }

    public static bool PuedeVolver(Page? pagina) =>
        pagina is not null && (EsModal(pagina) || EsApilada(pagina) || Historial.Count > 0);

    public static async Task<bool> VolverAsync(Page? pagina)
    {
        if (pagina is null)
            return false;

        if (EsModal(pagina))
        {
            await pagina.Navigation.PopModalAsync();
            return true;
        }
        if (EsApilada(pagina))
        {
            await pagina.Navigation.PopAsync();
            return true;
        }
        if (Historial.Count > 0)
        {
            var anterior = Historial[^1];
            Historial.RemoveAt(Historial.Count - 1);
            _volviendo = true;
            await Shell.Current.GoToAsync("//" + anterior);
            return true;
        }
        return false;
    }

    private static bool EsModal(Page pagina) => pagina.Navigation.ModalStack.Contains(pagina);

    // Abierta con PushAsync encima de una pestaña (no es la primera de su pila)
    private static bool EsApilada(Page pagina)
    {
        var pila = pagina.Navigation.NavigationStack;
        return pila.Count > 1 && ReferenceEquals(pila[^1], pagina);
    }
}
