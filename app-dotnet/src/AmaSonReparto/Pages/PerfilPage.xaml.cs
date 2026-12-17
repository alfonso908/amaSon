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
        SaludoLabel.Text = nombre == "" ? "Mi cuenta" : $"Hola, {nombre.Split(' ')[0]}";
        var email = Preferences.Get("email", "");
        EmailLabel.Text = email == "" ? "—" : email;
        RolLabel.Text = rol == Roles.PuntoRecogida ? "Punto de recogida" : rol;
        PermisosLabel.Text = rol switch
        {
            Roles.Administrador => "Ver las rutas de todos los repartidores, dar de alta y de baja a repartidores.",
            Roles.PuntoRecogida => "Ver los paquetes que llegan a tu punto y enseñar tu QR al repartidor.",
            _ => "Ver tu ruta, navegar hasta cada entrega y confirmarlas."
        };
    }

    private async void OnCerrarSesionClicked(object? sender, EventArgs e) => await Sesion.CerrarAsync();
}
