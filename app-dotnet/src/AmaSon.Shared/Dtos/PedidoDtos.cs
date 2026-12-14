namespace AmaSon.Shared.Dtos;

// Pedidos de los clientes, para el ADMINISTRADOR (api/admin/pedidos).
// Estado: "pendiente", "en_curso", "entregado" o "cancelado" (los mismos textos que la base de datos).

// Una fila de la lista de pedidos.
public sealed record PedidoResumenDto(
    int Id, DateTime Fecha, string Cliente, string Estado, decimal Total,
    int Articulos);   // Unidades en total (2 fundas + 1 cable = 3)

// El pedido completo, con sus productos.
public sealed record PedidoDetalleDto(
    int Id, DateTime Fecha, string Estado, string Canal, string FormaPago,
    ClientePedidoDto Cliente,
    IReadOnlyList<LineaPedidoDto> Lineas,
    decimal Subtotal, decimal CosteEnvio, decimal Impuestos, decimal Total,
    IReadOnlyList<PaquetePedidoDto> Paquetes);   // Los paquetes en los que se envía

public sealed record ClientePedidoDto(
    string Nombre, string? Email, string? Telefono, string? Direccion, string? CodigoPostal, string? Ciudad);

// Un producto del pedido. Importe = Cantidad × PrecioUnitario.
public sealed record LineaPedidoDto(
    string Sku, string Producto, string? Categoria, int Cantidad, decimal PrecioUnitario)
{
    public decimal Importe => Cantidad * PrecioUnitario;
}

public sealed record PaquetePedidoDto(string Codigo, string Estado);
