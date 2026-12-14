namespace AmaSon.Shared.Dtos;

// Lo que ve un PUNTO DE RECOGIDA (tienda colaboradora) al entrar en la app.
// La API solo lo entrega a quien tenga el rol PuntoRecogida, y solo los datos de su propio punto.

public sealed record PuntoRecogidaDto(
    int Id, string Nombre, string Direccion, string CodigoPostal, string? Horario, string? Telefono,
    string CodigoQr,                       // Lo que lleva el QR del punto: lo escanea el repartidor al dejarle un paquete
    IReadOnlyList<PaquetePuntoDto> Paquetes);

public enum EstadoPaquetePunto
{
    EnCamino = 0,   // Va en una furgoneta hacia el punto
    EnElPunto = 1   // El repartidor ya lo ha dejado: espera a que el cliente venga a por él
}

public sealed record PaquetePuntoDto(string Codigo, EstadoPaquetePunto Estado)
{
    public string? Repartidor { get; init; }   // Quién lo trae (si va en camino)
    public string? Matricula { get; init; }
    public DateTime? Llegada { get; init; }    // Cuándo lo dejó el repartidor (si ya está en el punto)
}
