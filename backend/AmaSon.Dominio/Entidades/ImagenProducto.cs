using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class ImagenProducto
{
    public int IdImagenProducto { get; set; }

    public int IdProducto { get; set; }

    public string Url { get; set; } = null!;

    public short Orden { get; set; }

    public string? TextoAlternativo { get; set; }

    public virtual Producto IdProductoNavigation { get; set; } = null!;
}
