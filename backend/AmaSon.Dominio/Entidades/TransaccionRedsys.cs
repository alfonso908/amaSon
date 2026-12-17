using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class TransaccionRedsys
{
    public int IdTransaccionRedsys { get; set; }

    public int IdPago { get; set; }

    public string DsOrder { get; set; } = null!;

    public string Tipo { get; set; } = null!;

    public decimal Importe { get; set; }

    public string Estado { get; set; } = null!;

    public string? CodigoRespuesta { get; set; }

    public string? CodigoAutorizacion { get; set; }

    public string? DatosRespuesta { get; set; }

    public DateTime Fecha { get; set; }

    public virtual Pago IdPagoNavigation { get; set; } = null!;
}
