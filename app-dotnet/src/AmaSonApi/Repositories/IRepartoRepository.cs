using AmaSon.Shared.Dtos;

namespace AmaSonApi.Repositories;

// Lo que hace el repartidor durante la jornada. Todo se guarda en MySQL.
public interface IRepartoRepository
{
    // La ruta sale del almacén. Devuelve el motivo si no puede empezar, o null si va bien.
    Task<string?> ComenzarRutaAsync(int idRepartidor, int idRuta, CancellationToken cancellationToken);
    Task<string?> FinalizarRutaAsync(int idRepartidor, int idRuta, bool enDestino, CancellationToken cancellationToken);

    // Escanea la etiqueta de un paquete de su ruta y lo hace avanzar, con las mismas reglas que la web: al cargarlo
    // sale del almacén, con la ruta en marcha pasa a reparto y, si es una devolución, queda recogida.
    Task<(EscaneoDto? Escaneo, string? Error)> EscanearAsync(
        int idRepartidor, string codigo, CancellationToken cancellationToken);

    // La petición ya viene validada, salvo lo que depende del paquete (tipo de entrega, estado y punto).
    // Nueva es false si ya estaba confirmada (petición repetida): así no se avisa dos veces al cliente.
    Task<(EntregaHechaDto? Entrega, string? Error, bool Nueva)> ConfirmarEntregaAsync(
        int idRepartidor, int idRuta, ConfirmarEntregaRequest peticion, CoordenadaDto posicion,
        CancellationToken cancellationToken);

    // El cliente no está: el paquete pasa a entregarse en un punto de recogida. Guarda la incidencia (que avisa a
    // logística) y la alerta del cliente. Nueva es false si ya se había hecho (petición repetida).
    Task<(string? Error, bool Nueva)> DesviarAPuntoAsync(
        int idRepartidor, int idRuta, ClienteAusenteRequest peticion, CancellationToken cancellationToken);

    // Las devoluciones que el cliente ha pedido y nadie va a recoger (sin ruta, o en una ruta ya terminada) pasan a la
    // ruta en curso del repartidor, al final, antes de volver al almacén. Si el paquete lo entregó otro repartidor que
    // también está en la calle, se quedan para él. Devuelve cuántas se le han añadido.
    Task<int> AsignarDevolucionesAsync(int idRepartidor, CancellationToken cancellationToken);

    // Solo guarda la posición si el repartidor tiene una ruta en curso.
    Task GuardarPosicionAsync(int idRepartidor, double latitud, double longitud, bool simulada,
        CancellationToken cancellationToken);

    // Última posición de cada ruta, por id de ruta. Las antiguas no salen.
    Task<IReadOnlyDictionary<int, PosicionRuta>> PosicionesAsync(CancellationToken cancellationToken);
}

public sealed record PosicionRuta(double Latitud, double Longitud, double? Rumbo, DateTimeOffset Hora, bool Simulada = false);
