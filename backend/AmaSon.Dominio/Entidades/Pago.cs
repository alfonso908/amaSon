using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Pago
{
    public int IdPago { get; set; }

    public int? IdFactura { get; set; }

    public int? IdPedido { get; set; }

    public int? IdDevolucion { get; set; }

    public DateTime Fecha { get; set; }

    public decimal Importe { get; set; }

    public string Metodo { get; set; } = null!;

    public string Estado { get; set; } = null!;

    public string? ReferenciaRedsys { get; set; }

    public sbyte? NumeroPlazo { get; set; }

    public DateOnly? FechaPrevista { get; set; }

    public virtual Devolucion? IdDevolucionNavigation { get; set; }

    public virtual Factura? IdFacturaNavigation { get; set; }

    public virtual Pedido? IdPedidoNavigation { get; set; }

    public virtual ICollection<TransaccionRedsys> TransaccionRedsys { get; set; } = new List<TransaccionRedsys>();
}
