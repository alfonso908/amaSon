namespace Amason.Api.Auth;

// Límite de peticiones para los formularios que cualquiera puede usar sin iniciar sesión
// (por ahora, la solicitud de alta de puntos de recogida): evita que alguien llene la BD de spam.
public static class LimitesPeticiones
{
    public const string FormularioPublico = "formulario-publico";
}

public class OpcionesFormularioPublico
{
    // Solicitudes por hora desde una misma IP.
    public int SolicitudesPorHora { get; set; } = 5;
}
