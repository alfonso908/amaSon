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
    }

    private async void OnCerrarSesionClicked(object? sender, EventArgs e)
    {
        // Borrar el token y el nombre guardados, y volver al login
        SecureStorage.Remove("token");
        Preferences.Remove("nombre");
        await Shell.Current.GoToAsync("//login");
    }
}
