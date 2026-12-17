using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class LineaPedido
{
    public int IdPedido { get; set; }

    public int IdProducto { get; set; }

    public int Cantidad { get; set; }

    public decimal PrecioUnitario { get; set; }

    public int? IdPaquete { get; set; }

    public virtual Paquete? IdPaqueteNavigation { get; set; }

    public virtual Pedido IdPedidoNavigation { get; set; } = null!;

    public virtual Producto IdProductoNavigation { get; set; } = null!;
}
