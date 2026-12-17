using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class LineaFactura
{
    public int IdLineaFactura { get; set; }

    public int IdFactura { get; set; }

    public int? IdProducto { get; set; }

    public string Concepto { get; set; } = null!;

    public decimal Cantidad { get; set; }

    public decimal PrecioUnitario { get; set; }

    public decimal IvaPorcentaje { get; set; }

    public decimal Importe { get; set; }

    public virtual Factura IdFacturaNavigation { get; set; } = null!;

    public virtual Producto? IdProductoNavigation { get; set; }
}
