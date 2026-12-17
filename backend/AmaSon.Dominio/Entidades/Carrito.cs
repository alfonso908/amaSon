using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Carrito
{
    public int IdCarrito { get; set; }

    public int IdCliente { get; set; }

    public DateTime FechaModificacion { get; set; }

    public virtual Cliente IdClienteNavigation { get; set; } = null!;

    public virtual ICollection<LineaCarrito> LineaCarrito { get; set; } = new List<LineaCarrito>();
}
