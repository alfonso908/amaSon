namespace AmaSon.Shared.Dtos;

// Lo que ve el ADMINISTRADOR de un paquete: sus códigos (el QR de la etiqueta y el número de seguimiento),
// a quién va, en qué ruta y con qué repartidor, y por qué estados ha pasado.
//   GET api/admin/rutas/{id}/paquetes   los paquetes de una ruta, por orden de parada
//   GET api/admin/paquetes/{id}         uno, con su historial
//   GET api/admin/paquetes?codigo=...   buscarlo por el QR, el número o el id que dicta el repartidor
public sealed record PaqueteAdminDto(
    int IdPaquete, string Numero, string CodigoQr, string Estado,
    string Destinatario, string Direccion, string CodigoPostal)
{
    public int? IdPedido { get; init; }

    // La ruta en la que va (si ya tiene) y su parada
    public int? IdRuta { get; init; }
    public DateOnly? FechaRuta { get; init; }
    public int? Orden { get; init; }
    public string? Repartidor { get; init; }
    public string? Matricula { get; init; }

    public string? Punto { get; init; }   // Punto de recogida donde se deja, si no va a domicilio
    public string? CodigoPunto { get; init; }   // El código del QR de ese punto (AMS-PR-0021)
    public string? Telefono { get; init; }
    public string? Email { get; init; }
    public decimal PesoKg { get; init; }
    public string? CodigoRecogida { get; init; }   // Las 4 cifras que da el cliente al recogerlo en el punto
    public string? Remitente { get; init; }
    public string? Origen { get; init; }   // Desde dónde sale; vacío: del almacén de amaSón

    public DateTime? FechaEstimada { get; init; }
    public DateTime? FechaEntrega { get; init; }
    public string? EntregadoEn { get; init; }   // "domicilio" o "punto_recogida"
    public string? DniReceptor { get; init; }

    // Del más antiguo al más reciente (solo en GET api/admin/paquetes/{id} y en la búsqueda)
    public IReadOnlyList<EventoPaqueteDto> Eventos { get; init; } = [];
}

public sealed record EventoPaqueteDto(DateTime Fecha, string Estado, string? Ciudad);
