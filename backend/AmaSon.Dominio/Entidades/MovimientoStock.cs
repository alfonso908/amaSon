using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class MovimientoStock
{
    public long IdMovimientoStock { get; set; }

    public int IdProducto { get; set; }

    public string Tipo { get; set; } = null!;

    public int Cantidad { get; set; }

    public string? Motivo { get; set; }

    public int? IdCompra { get; set; }

    public int? IdPedido { get; set; }

    public int? IdUsuario { get; set; }

    public DateTime Fecha { get; set; }

    public virtual Compra? IdCompraNavigation { get; set; }

    public virtual Pedido? IdPedidoNavigation { get; set; }

    public virtual Producto IdProductoNavigation { get; set; } = null!;

    public virtual Usuario? IdUsuarioNavigation { get; set; }
}
