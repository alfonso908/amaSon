using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Factura
{
    public int IdFactura { get; set; }

    public string Numero { get; set; } = null!;

    public int IdAlbaran { get; set; }

    public int IdCliente { get; set; }

    public DateOnly FechaEmision { get; set; }

    public decimal BaseImponible { get; set; }

    public decimal Iva { get; set; }

    public decimal Total { get; set; }

    public string FormaPago { get; set; } = null!;

    public DateOnly? FechaVencimiento { get; set; }

    public string Estado { get; set; } = null!;

    public virtual Albaran IdAlbaranNavigation { get; set; } = null!;

    public virtual Cliente IdClienteNavigation { get; set; } = null!;

    public virtual ICollection<LineaFactura> LineaFactura { get; set; } = new List<LineaFactura>();

    public virtual ICollection<Pago> Pago { get; set; } = new List<Pago>();
}
