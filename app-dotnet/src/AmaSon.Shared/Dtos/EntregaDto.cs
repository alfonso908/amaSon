namespace AmaSon.Shared.Dtos;

// Adónde va el pedido: a casa del cliente o a un punto de recogida (tienda, taquilla...)
public enum TipoEntrega
{
    Cliente = 0,       // Se escanea el QR del paquete y se piden el DNI y la firma de quien lo recoge
    PuntoRecogida = 1  // Se escanea el QR del paquete y el QR del punto de recogida
}

// Lo que manda la app al confirmar una entrega (POST api/entregas)
public class ConfirmarEntregaRequest
{
    public string CodigoPedido { get; set; } = ""; // Leído del QR del paquete
    public string? Dni { get; set; }               // Solo si es un cliente
    public string? Firma { get; set; }             // Solo si es un cliente (ver FirmaCompacta)
    public string? CodigoPunto { get; set; }       // Solo si es un punto de recogida (QR del punto)

    // Dónde estaba el repartidor al entregar: es la marca que se ve en la ruta
    public double? Lat { get; set; }
    public double? Lon { get; set; }
}

// El punto de recogida más cercano a una entrega (GET api/entregas/punto-cercano)
public sealed record PuntoCercanoDto(
    int Id, string Nombre, string Direccion, string CodigoPostal, string? Horario, double Metros);   // En línea recta

// El cliente no está: su paquete pasa a ese punto de recogida (POST api/entregas/ausente)
public sealed record ClienteAusenteRequest(string CodigoPedido, int IdPunto, double Lat, double Lon, string? Foto = null);

// Un pedido ya entregado: la marca en el mapa
public class EntregaHechaDto
{
    public string CodigoPedido { get; set; } = "";
    public string Destino { get; set; } = "";
    public TipoEntrega Tipo { get; set; }
    public double Lat { get; set; }
    public double Lon { get; set; }
    public DateTime Hora { get; set; }

    // Solo para el administrador (al repartidor le llegan vacíos)
    public int? IdPedido { get; set; }
    public string? Destinatario { get; set; }
    public string? CodigoPostal { get; set; }
    public bool Aproximada { get; set; }   // No se guardó dónde se entregó: está puesta en la dirección de destino
}
