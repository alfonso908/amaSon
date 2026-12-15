using AmaSon.Shared.Dtos;

namespace AmaSonApi.Repositories;

// Pedidos de PRUEBA en Málaga, mientras no hay base de datos.
// Los pedidos 2 y 3 son los de los paquetes de la ruta de Ana (ver RutaRepartoRepositoryDemo).
internal sealed class PedidoRepositoryDemo : IPedidoRepository
{
    private static readonly PedidoDetalleDto[] Pedidos =
    [
        Crear(1, new(2026, 12, 10, 9, 15, 0), "entregado", "web", "tarjeta",
            new("Lucía Fernández Gil", "lucia.fernandez@example.com", "600111222", "Calle Granada 12, 2º A", "29015", "Málaga"),
            [
                new("CAS-001", "Cafetera de cápsulas", "Hogar", 1, 79.90m),
                new("TAZ-006", "Pack de 6 tazas de cerámica", "Hogar", 1, 18.50m)
            ],
            [new("AMS-PKG-000001", "entregado")]),
        Crear(2, new(2026, 12, 12, 18, 40, 0), "en_curso", "web", "tarjeta",
            new("Marcos Ruiz Peña", "marcos.ruiz@example.com", "611222333", "Calle Carretería 50", "29008", "Málaga"),
            [
                new("AUR-120", "Auriculares inalámbricos", "Electrónica", 1, 59.99m),
                new("FUN-014", "Funda de móvil de silicona", "Electrónica", 2, 12.95m),
                new("CAB-030", "Cable USB-C de 2 m", "Electrónica", 1, 9.90m)
            ],
            [new("AMS-PKG-000002", "en_reparto")]),
        Crear(3, new(2026, 12, 13, 11, 5, 0), "en_curso", "telefono", "efectivo",
            new("Carmen Ortega Vidal", null, "622333444", "Calle Héroe de Sostoa 50, 2º B", "29002", "Málaga"),
            [
                new("LIB-205", "Libro «Cocina mediterránea»", "Libros", 1, 24.00m),
                new("DEL-002", "Delantal de cocina", "Hogar", 1, 14.90m)
            ],
            [new("AMS-PKG-000003", "en_reparto")]),
        Crear(4, new(2026, 12, 13, 20, 30, 0), "pendiente", "web", "fraccionado",
            new("Javier Molina Sanz", "javier.molina@example.com", "633444555", "Avenida de Andalucía 21", "29007", "Málaga"),
            [
                new("ZAP-042", "Zapatillas de running, talla 42", "Deporte", 1, 89.00m),
                new("CAL-300", "Calcetines técnicos (3 pares)", "Deporte", 2, 11.50m),
                new("BOT-075", "Botella de agua de 750 ml", "Deporte", 1, 15.90m),
                new("MOC-020", "Mochila de 20 litros", "Deporte", 1, 34.95m)
            ],
            []),
        Crear(5, new(2026, 12, 14, 8, 50, 0), "pendiente", "web", "tarjeta",
            new("Elena Navarro Gómez", "elena.navarro@example.com", "644555666", "Calle Larios 4", "29005", "Málaga"),
            [new("LAM-010", "Lámpara LED de escritorio", "Hogar", 1, 32.50m)],
            []),
        Crear(6, new(2026, 12, 11, 16, 20, 0), "cancelado", "telefono", "efectivo",
            new("Pablo Herrera León", null, "655666777", "Paseo de Reding 9", "29016", "Málaga"),
            [new("ALT-115", "Altavoz portátil", "Electrónica", 1, 45.00m)],
            []),
        Crear(7, new(2026, 12, 15, 8, 30, 0), "en_curso", "web", "tarjeta",
            new("Marta Romero Díaz", "marta.romero@example.com", null, "Calle Granada 12, 2º A", "29015", "Málaga"),
            [new("CAS-001", "Cafetera de cápsulas", "Hogar", 1, 79.90m)],
            [new("AMS-DEMO-000008", "en_reparto")]),
        Crear(8, new(2026, 12, 15, 9, 0, 0), "en_curso", "web", "tarjeta",
            new("Daniel Martín Ruiz", "daniel.martin@example.com", null, "Calle Carretería 50", "29008", "Málaga"),
            [new("AUR-120", "Auriculares inalámbricos", "Electrónica", 1, 59.99m)],
            [new("AMS-DEMO-000009", "en_reparto")])
    ];

    // Envío gratis a partir de 50 €; el IVA (21 %) va incluido en los precios.
    private static PedidoDetalleDto Crear(
        int id, DateTime fecha, string estado, string canal, string formaPago, ClientePedidoDto cliente,
        LineaPedidoDto[] lineas, PaquetePedidoDto[] paquetes)
    {
        var subtotal = lineas.Sum(linea => linea.Importe);
        var envio = subtotal >= 50 ? 0m : 4.95m;
        var total = subtotal + envio;
        var impuestos = Math.Round(total - total / 1.21m, 2);
        return new PedidoDetalleDto(id, fecha, estado, canal, formaPago, cliente, lineas,
            subtotal, envio, impuestos, total, paquetes);
    }

    public Task<IReadOnlyList<PedidoResumenDto>> ListarAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<PedidoResumenDto> lista = Pedidos
            .OrderByDescending(pedido => pedido.Fecha)
            .Select(pedido => new PedidoResumenDto(pedido.Id, pedido.Fecha, pedido.Cliente.Nombre, pedido.Estado,
                pedido.Total, pedido.Lineas.Sum(linea => linea.Cantidad)))
            .ToArray();
        return Task.FromResult(lista);
    }

    public Task<PedidoDetalleDto?> BuscarAsync(int idPedido, CancellationToken cancellationToken) =>
        Task.FromResult(Pedidos.FirstOrDefault(pedido => pedido.Id == idPedido));
}
