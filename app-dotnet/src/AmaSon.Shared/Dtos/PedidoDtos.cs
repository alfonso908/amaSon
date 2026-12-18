namespace AmaSon.Shared.Dtos;

// Pedidos de los clientes, para el ADMINISTRADOR (api/admin/pedidos).
// Sin precios ni importes: logística no los ve, así que la API no los manda.
// Estado: "pendiente", "en_curso", "entregado" o "cancelado" (los mismos textos que la base de datos).

// Una fila de la lista de pedidos.
public sealed record PedidoResumenDto(
    int Id, DateTime Fecha, string Cliente, string Estado,
    int Articulos);   // Unidades en total (2 fundas + 1 cable = 3)

// El pedido completo, con sus productos.
public sealed record PedidoDetalleDto(
    int Id, DateTime Fecha, string Estado, string Canal, string FormaPago,
    ClientePedidoDto Cliente,
    IReadOnlyList<LineaPedidoDto> Lineas,
    IReadOnlyList<PaquetePedidoDto> Paquetes);   // Los paquetes en los que se envía

public sealed record ClientePedidoDto(
    string Nombre, string? Email, string? Telefono, string? Direccion, string? CodigoPostal, string? Ciudad);

// Un producto del pedido.
public sealed record LineaPedidoDto(string Sku, string Producto, string? Categoria, int Cantidad);

public sealed record PaquetePedidoDto(string Codigo, string Estado)
{
    public string? Numero { get; init; }  // Número de seguimiento: el que se lee en la etiqueta
    public bool Atrasado { get; init; }   // Iba en la ruta de un día anterior y sigue sin entregar
}
