using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class ClienteFormaPago
{
    public int IdCliente { get; set; }

    public string FormaPago { get; set; } = null!;

    public int AutorizadoPor { get; set; }

    public DateTime FechaAutorizacion { get; set; }

    public virtual Usuario AutorizadoPorNavigation { get; set; } = null!;

    public virtual Cliente IdClienteNavigation { get; set; } = null!;
}
