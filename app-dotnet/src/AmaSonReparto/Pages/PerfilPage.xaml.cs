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
        AjustesMapa.IsVisible = rol == Roles.Repartidor;
        MarcarTemaMapa();
    }

    // El orden de los botones es el valor que se guarda: 0 automático, 1 día, 2 noche
    private void OnTemaMapaClicked(object? sender, EventArgs e)
    {
        Preferences.Set("mapa.tema", TemasMapa.Children.IndexOf((Button)sender!));
        MarcarTemaMapa();
    }

    private void MarcarTemaMapa()
    {
        var elegido = Preferences.Get("mapa.tema", 0);
        for (var i = 0; i < TemasMapa.Children.Count; i++)
        {
            var boton = (Button)TemasMapa.Children[i];
            boton.Style = (Style)Application.Current!.Resources[i == elegido ? "BotonFiltroElegido" : "BotonFiltro"];
            SemanticProperties.SetHint(boton, i == elegido ? "Elegido" : "");
        }
    }

    private async void OnCerrarSesionClicked(object? sender, EventArgs e) => await Sesion.CerrarAsync();
}
