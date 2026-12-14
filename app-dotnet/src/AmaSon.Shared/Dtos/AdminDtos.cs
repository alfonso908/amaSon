namespace AmaSon.Shared.Dtos;

// Lo que ve el ADMINISTRADOR. La API solo lo entrega a quien tenga el rol Administrador.

// Una ruta actual de un repartidor, con su recorrido planificado para pintarla en el mapa.
// Ruta.Entregas son las que le faltan; Entregadas, las que ya ha hecho.
public sealed record RutaAdminDto(int IdRepartidor, string Repartidor, RutaRepartoDto Ruta, int Entregadas);

// Un repartidor de la lista, con un resumen de su ruta actual (si tiene).
public sealed record RepartidorDto(int Id, string Nombre, string Email, bool Activo)
{
    public string? Matricula { get; init; }
    public string? EstadoRuta { get; init; }   // "planificada" o "en_curso"
    public int Pendientes { get; init; }
    public int Entregadas { get; init; }
}

// Alta de un repartidor nuevo desde la app.
public sealed class NuevoRepartidorRequest
{
    public string Nombre { get; set; } = "";
    public string Apellidos { get; set; } = "";
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
}

// Dar de baja (Activo = false) o volver a dar de alta (Activo = true).
public sealed record CambiarActivoRequest(bool Activo);

// Dónde está ahora la furgoneta de un repartidor (la última posición que ha mandado su móvil).
// Rumbo en grados (0 = norte), si se conoce. Hora: cuándo se tomó, en UTC.
public sealed record PosicionFurgonetaDto(
    int IdRepartidor, string Repartidor, string Matricula,
    double Latitud, double Longitud, double? Rumbo, DateTimeOffset Hora);

// Lo que manda el móvil del repartidor cada pocos segundos mientras sigue su ruta.
public sealed record EnviarPosicionRequest(double Latitud, double Longitud, double? Rumbo);
