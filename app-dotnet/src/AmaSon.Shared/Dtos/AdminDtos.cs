namespace AmaSon.Shared.Dtos;

// Lo que ve el ADMINISTRADOR. La API solo lo entrega a quien tenga el rol Administrador.

// Una ruta de un repartidor, con su recorrido para pintarla en el mapa: el planificado o,
// si ya ha terminado, el que pasa por las entregas hechas.
// Ruta.Entregas son las que le faltan; Entregadas, las que ya ha hecho.
public sealed record RutaAdminDto(int IdRepartidor, string Repartidor, RutaRepartoDto Ruta, int Entregadas)
{
    // Finalizada en la base de datos, o sin nada pendiente aunque nadie la haya cerrado.
    // Una ruta de un día anterior está siempre terminada o atrasada (Ruta.Atrasada)
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Terminada => Ruta.Estado == "finalizada"
        || Ruta.Entregas.Count == 0 && !Ruta.Atrasada
            && (Entregadas > 0 || Ruta.Fecha < DateOnly.FromDateTime(DateTime.Today));
}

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
    double Latitud, double Longitud, double? Rumbo, DateTimeOffset Hora)
{
    public int IdRuta { get; init; }

    public bool Simulada { get; init; }

    // Metros hasta el recorrido planificado (null si no se conoce, por ejemplo sin clave de OpenRouteService)
    public double? DistanciaRuta { get; init; }

    // Desde cuándo va fuera de su ruta (en UTC); null si va por ella
    public DateTimeOffset? DesviadoDesde { get; init; }
}

// Lo que manda el móvil del repartidor cada pocos segundos mientras sigue su ruta.
public sealed record EnviarPosicionRequest(double Latitud, double Longitud, bool Simulada = false);

// Un punto de recogida de la lista del administrador, con cuántos paquetes tiene.
public sealed record PuntoAdminDto(
    int Id, string Nombre, string Email, string Direccion, string CodigoPostal, string Ciudad,
    string? Horario, string? Telefono, string CodigoQr, bool Activo, int EnCamino, int EnElPunto)
{
    // Dónde está, si se conoce
    public double? Latitud { get; init; }
    public double? Longitud { get; init; }

    public bool Aprobado { get; init; }   // Falso si su solicitud está pendiente o rechazada
}

// Alta de un punto de recogida (una tienda o kiosco colaborador) desde la app.
// Con el email y la contraseña, el punto entra en la app para ver sus paquetes y su QR.
public sealed class NuevoPuntoRequest
{
    public string Nombre { get; set; } = "";        // Nombre comercial: "Kiosco Alameda"
    public string Cif { get; set; } = "";
    public string Direccion { get; set; } = "";
    public string CodigoPostal { get; set; } = "";
    public string Ciudad { get; set; } = "";
    public string Telefono { get; set; } = "";
    public string Horario { get; set; } = "";       // "L-S 09:00-21:00"
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
}
