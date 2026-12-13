using AmaSon.Shared;

namespace AmaSonReparto.Pages;

public partial class PerfilPage : ContentPage
{
    public PerfilPage()
    {
        InitializeComponent();
    }

    // Se ejecuta cada vez que la pantalla aparece.
    protected override void OnAppearing()
    {
        base.OnAppearing();
        var nombre = Preferences.Get("nombre", "");
        var rol = Preferences.Get("rol", "");
        NombreLabel.Text = nombre;
        InicialesLabel.Text = Iniciales(nombre);
        RolLabel.Text = rol;
        var email = Preferences.Get("email", "");
        EmailLabel.Text = email == "" ? "—" : email;
        PermisosLabel.Text = rol == Roles.Administrador
            ? "Ver las rutas de todos los repartidores, dar de alta y de baja a repartidores."
            : "Ver tu ruta, navegar hasta cada entrega y confirmarlas.";
    }

    // "Ana López Castro" → "AL"
    public static string Iniciales(string nombre)
    {
        var partes = nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Concat(partes.Take(2).Select(parte => char.ToUpperInvariant(parte[0])));
    }

    private async void OnCerrarSesionClicked(object? sender, EventArgs e)
    {
        // Borrar el token y los datos guardados, y volver al login
        SecureStorage.Remove("token");
        Preferences.Remove("nombre");
        Preferences.Remove("rol");
        Preferences.Remove("email");
        await Shell.Current.GoToAsync("//login");
    }
}
