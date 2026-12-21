using System.Globalization;
using AmaSon.Shared.Dtos;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace AmaSonReparto.Pages;

public partial class PuntoAdminPage : ContentPage
{
    private static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-ES");

    public PuntoAdminPage(PuntoAdminDto punto)
    {
        InitializeComponent();
        Title = NombreLabel.Text = punto.Nombre;
        DireccionLabel.Text = $"{punto.Direccion}, {punto.CodigoPostal} {punto.Ciudad}";

        (EstadoPunto.Estado, EstadoPunto.Texto) = !punto.Aprobado ? ("pendiente", "Sin aprobar")
            : punto.Activo ? ("activo", "Activo") : ("baja", "De baja");

        // El mismo QR que el punto tiene en «Mi QR»
        ContenedorQr.Content = new BarcodeGeneratorView
        {
            Format = BarcodeFormat.QrCode,
            Value = punto.CodigoQr,
            ForegroundColor = Color.FromArgb("#0F3D2E"),
            BackgroundColor = Colors.White,
            BarcodeMargin = 0,
            WidthRequest = 220,
            HeightRequest = 220
        };
        CodigoLabel.Text = punto.CodigoQr;

        BindableLayout.SetItemsSource(Datos, new (string Nombre, string? Valor)[]
            {
                ("Id", punto.Id.ToString(Espanol)),
                ("Dirección", punto.Direccion),
                ("Código postal", punto.CodigoPostal),
                ("Ciudad", punto.Ciudad),
                ("Horario", punto.Horario),
                ("Teléfono", punto.Telefono),
                ("Email", punto.Email),
                ("En el punto", Paquetes(punto.EnElPunto)),
                ("En camino", Paquetes(punto.EnCamino)),
                ("Ubicación", punto.Latitud is double lat && punto.Longitud is double lon
                    ? $"{lat.ToString("0.#####", CultureInfo.InvariantCulture)}, {lon.ToString("0.#####", CultureInfo.InvariantCulture)}"
                    : "Sin localizar")
            }
            .Where(dato => !string.IsNullOrWhiteSpace(dato.Valor))
            .Select(dato => new DatoPaquete(dato.Nombre, dato.Valor!))
            .ToList());
    }

    private static string Paquetes(int numero) => numero == 1 ? "1 paquete" : $"{numero} paquetes";
}
