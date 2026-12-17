using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Albaran
{
    public int IdAlbaran { get; set; }

    public string Numero { get; set; } = null!;

    public int IdPedido { get; set; }

    public DateOnly Fecha { get; set; }

    public string? Observaciones { get; set; }

    public virtual Factura? Factura { get; set; }

    public virtual Pedido IdPedidoNavigation { get; set; } = null!;

    public virtual ICollection<LineaAlbaran> LineaAlbaran { get; set; } = new List<LineaAlbaran>();
}
