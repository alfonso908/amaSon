using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace AmaSonReparto.Controles;

internal static class VistaQr
{
    public static BarcodeGeneratorView Crear(string codigo) => new()
    {
        Format = BarcodeFormat.QrCode,
        Value = codigo,
        ForegroundColor = Colors.Black,
        BackgroundColor = Colors.White,
        BarcodeMargin = 4,
        WidthRequest = 220,
        HeightRequest = 220
    };
}
