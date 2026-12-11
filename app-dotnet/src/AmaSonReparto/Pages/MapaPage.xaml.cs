using Mapsui;
using Mapsui.Projections;
using Mapsui.Tiling;

namespace AmaSonReparto.Pages;

public partial class MapaPage : ContentPage
{
    // Almacén central de Madrid (Puerta del Sol), donde empiezan las rutas.
    private const double Longitud = -3.7038;
    private const double Latitud = 40.4168;

    public MapaPage()
    {
        InitializeComponent();

        // 1. Capa de fondo: las imágenes ("teselas") del mapa de OpenStreetMap.
        //    OpenStreetMap pide que cada app se identifique con un nombre propio.
        Mapa.Map.Layers.Add(OpenStreetMap.CreateTileLayer("amaSon-Reparto"));

        // 2. Centrar en Madrid, pero cuando el mapa ya sabe su tamaño en pantalla
        //    (si se hace antes, la orden se pierde y sale en mitad del mar).
        Mapa.Map.ViewportInitialized += (_, _) => CentrarEnMadrid();
    }

    private void CentrarEnMadrid()
    {
        // Los mapas web no usan latitud/longitud directamente, sino metros
        // ("SphericalMercator"), así que primero convertimos el punto.
        var (x, y) = SphericalMercator.FromLonLat(Longitud, Latitud);

        // Resolutions[13] es un nivel de zoom en el que se ven las calles.
        var navegador = Mapa.Map.Navigator;
        navegador.CenterOnAndZoomTo(new MPoint(x, y), navegador.Resolutions[13]);
    }
}
