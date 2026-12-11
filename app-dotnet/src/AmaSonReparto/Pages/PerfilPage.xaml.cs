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
        SaludoLabel.Text = $"Hola, {Preferences.Get("nombre", "")}";
        RolLabel.Text = $"Rol: {Preferences.Get("rol", "")}";
    }

    private async void OnCerrarSesionClicked(object? sender, EventArgs e)
    {
        // Borrar el token, el nombre y el rol guardados, y volver al login
        SecureStorage.Remove("token");
        Preferences.Remove("nombre");
        Preferences.Remove("rol");
        await Shell.Current.GoToAsync("//login");
    }
}
