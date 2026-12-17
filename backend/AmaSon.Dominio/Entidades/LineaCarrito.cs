using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class LineaCarrito
{
    public int IdCarrito { get; set; }

    public int IdProducto { get; set; }

    public int Cantidad { get; set; }

    public bool? Seleccionado { get; set; }

    public virtual Carrito IdCarritoNavigation { get; set; } = null!;

    public virtual Producto IdProductoNavigation { get; set; } = null!;
}
