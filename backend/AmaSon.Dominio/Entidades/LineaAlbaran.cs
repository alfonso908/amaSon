using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class LineaAlbaran
{
    public int IdAlbaran { get; set; }

    public int IdProducto { get; set; }

    public int Cantidad { get; set; }

    public virtual Albaran IdAlbaranNavigation { get; set; } = null!;

    public virtual Producto IdProductoNavigation { get; set; } = null!;
}
