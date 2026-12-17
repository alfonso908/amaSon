using Microsoft.Extensions.Logging;
using SkiaSharp.Views.Maui.Controls.Hosting;
using ZXing.Net.Maui.Controls;

namespace AmaSonReparto;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			// El mapa (Mapsui) se dibuja con SkiaSharp: hay que activarlo aquí.
			.UseSkiaSharp()
			// Lector de QR con la cámara (para confirmar las entregas)
			.UseBarcodeReader()
			.ConfigureFonts(fonts =>
			{
				// La misma fuente que la web (Red Hat Display, licencia OFL en Licencias/).
				// El segundo texto es el nombre que usamos en XAML: FontFamily="RedHatBold"
				fonts.AddFont("RedHatDisplay-Regular.ttf", "RedHatRegular");
				fonts.AddFont("RedHatDisplay-Medium.ttf", "RedHatMedium");
				fonts.AddFont("RedHatDisplay-Bold.ttf", "RedHatBold");
			});

#if DEBUG
		builder.Logging.AddDebug();
#endif

		// Android dibuja una línea debajo de cada Entry; la quitamos para que
		// los campos se vean como cajas redondeadas, como en el diseño.
		Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("SinLinea", (handler, view) =>
		{
#if ANDROID
			handler.PlatformView.BackgroundTintList =
				Android.Content.Res.ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
#elif WINDOWS
			// En Windows (solo para probar en el PC) quitamos el borde del cuadro de texto.
			handler.PlatformView.BorderThickness = new Microsoft.UI.Xaml.Thickness(0);
			handler.PlatformView.Background = null;
#endif
		});

		return builder.Build();
	}
}
