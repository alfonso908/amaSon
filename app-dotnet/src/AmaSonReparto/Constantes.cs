namespace AmaSonReparto;

public static class Constantes
{
    // Dirección de la API:
    // - Emulador Android: 10.0.2.2 es el "localhost" de tu PC.
    // - Móvil real por cable USB: localhost. El archivo instalar-movil-local.bat hace que el
    //   localhost:5164 del móvil vaya al PC ("adb reverse"), así no hace falta la IP ni la Wi-Fi.
    // - Windows (probando en el portátil): la API está en el mismo equipo, así que localhost.
    // - Servidor (Render): si UrlServidor tiene una dirección, la app usa siempre esa y
    //   no hace falta tener el portátil encendido. Vacía = la API del portátil.
    // - Al compilar con -p:ApiLocal=true (instalar-movil-local.bat) queda vacía.
#if API_LOCAL
    public const string UrlServidor = "";
#else
    public const string UrlServidor = "https://amason-api.onrender.com/";
#endif

    // - Windows con la variable AMASON_API_LOCAL: usa esa dirección (demostración local),
    //   aunque UrlServidor tenga una.
    public static string UrlApi =>
        DeviceInfo.Platform == DevicePlatform.WinUI
            && Environment.GetEnvironmentVariable("AMASON_API_LOCAL") is { Length: > 0 } local
            ? local
            : UrlServidor != ""
                ? UrlServidor
                : DeviceInfo.Platform == DevicePlatform.Android && DeviceInfo.DeviceType == DeviceType.Virtual
                    ? "http://10.0.2.2:5164/"
                    : "http://localhost:5164/";
}
