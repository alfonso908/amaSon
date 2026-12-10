namespace AmaSonReparto;

public static class Constantes
{
    // Dirección de la API:
    // - Emulador Android: 10.0.2.2 es el "localhost" de tu PC.
    // - Windows (probando en el portátil): la API está en el mismo equipo, así que localhost.
    // - Móvil real: pon aquí la IP de tu PC en la Wi-Fi, por ejemplo "http://192.168.1.50:5164/".
    public static string UrlApi =>
        DeviceInfo.Platform == DevicePlatform.Android
            ? "http://10.0.2.2:5164/"
            : "http://localhost:5164/";
}
