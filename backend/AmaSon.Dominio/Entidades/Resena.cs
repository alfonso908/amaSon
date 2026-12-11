using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Resena
{
    public int IdResena { get; set; }

    public int IdCliente { get; set; }

    public int IdProducto { get; set; }

    public sbyte Puntuacion { get; set; }

    public string? Comentario { get; set; }

    public DateTime Fecha { get; set; }

    public virtual Cliente IdClienteNavigation { get; set; } = null!;

    public virtual Producto IdProductoNavigation { get; set; } = null!;
}
