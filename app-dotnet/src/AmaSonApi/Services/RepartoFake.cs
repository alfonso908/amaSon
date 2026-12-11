using AmaSon.Shared.Dtos;

namespace AmaSonApi.Services;

// Pedidos del día del repartidor, en memoria (se pierden al reiniciar la API).
// ---- DATOS DE EJEMPLO ----
// Cuando tengamos la BD, saldrán de las tablas ruta, paquete y punto_recogida,
// y las entregas se guardarán en su propia tabla.
public class RepartoFake
{
    public record Pedido(
        string Codigo, TipoEntrega Tipo, string Destino, string Direccion, string Busqueda,
        double Lat, double Lon, string? CodigoPunto = null);

    private readonly List<Pedido> _pedidos =
    [
        new("AMS-PKG-000003", TipoEntrega.Cliente, "Lucía Romero Vega", "Avenida de América 40, 1ºA",
            "Avenida de América 40, 28028 Madrid", 40.438700, -3.675300),
        new("AMS-PKG-000004", TipoEntrega.PuntoRecogida, "Punto amaSón · Estanco Goya", "Calle de Goya 20",
            "Calle de Goya 20, 28001 Madrid", 40.424900, -3.680300, CodigoPunto: "AMS-PR-0001"),
        new("AMS-PKG-000005", TipoEntrega.Cliente, "Carlos Ruiz Martín", "Calle de Serrano 90, 3ºB",
            "Calle de Serrano 90, 28006 Madrid", 40.436800, -3.686900),
    ];

    private readonly List<EntregaHechaDto> _entregas = [];
    private readonly Lock _cerrojo = new();

    // El siguiente pedido sin entregar (null si ya están todos)
    public Pedido? Siguiente()
    {
        lock (_cerrojo) return _pedidos.FirstOrDefault(p => _entregas.All(e => e.CodigoPedido != p.Codigo));
    }

    public int Restantes()
    {
        lock (_cerrojo) return _pedidos.Count - _entregas.Count;
    }

    public List<EntregaHechaDto> Entregas()
    {
        lock (_cerrojo) return [.. _entregas];
    }

    // Comprueba los datos escaneados y, si están bien, da el pedido por entregado.
    // Devuelve el error para el repartidor, o null si todo ha ido bien.
    public string? Confirmar(ConfirmarEntregaRequest r)
    {
        lock (_cerrojo)
        {
            var pedido = Siguiente();
            if (pedido == null) return "No quedan pedidos por entregar.";

            if (!string.Equals(r.CodigoPedido.Trim(), pedido.Codigo, StringComparison.OrdinalIgnoreCase))
                return $"Ese QR no es el de este pedido (se esperaba {pedido.Codigo}).";

            if (pedido.Tipo == TipoEntrega.Cliente && !DniValido(r.Dni))
                return "El DNI no es válido: 8 números y la letra (o NIE: X, Y o Z, 7 números y la letra).";

            if (pedido.Tipo == TipoEntrega.PuntoRecogida &&
                !string.Equals(r.CodigoPunto?.Trim(), pedido.CodigoPunto, StringComparison.OrdinalIgnoreCase))
                return "Ese QR no es el de este punto de recogida.";

            _entregas.Add(new EntregaHechaDto
            {
                CodigoPedido = pedido.Codigo,
                Destino = pedido.Destino,
                Tipo = pedido.Tipo,
                Lat = r.Lat,
                Lon = r.Lon,
                Hora = DateTime.Now
            });
            return null;
        }
    }

    // DNI (12345678Z) o NIE (X1234567L): la letra de control tiene que cuadrar
    public static bool DniValido(string? dni)
    {
        dni = dni?.Trim().ToUpperInvariant().Replace("-", "").Replace(" ", "");
        if (dni is not { Length: 9 }) return false;

        var numero = dni[0] switch { 'X' => "0", 'Y' => "1", 'Z' => "2", _ => dni[0].ToString() } + dni[1..8];
        if (!int.TryParse(numero, out var n)) return false;
        return "TRWAGMYFPDXBNJZSQVHLCKE"[n % 23] == dni[8];
    }
}
