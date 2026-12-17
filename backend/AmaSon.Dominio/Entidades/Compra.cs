using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Compra
{
    public int IdCompra { get; set; }

    public string Numero { get; set; } = null!;

    public int IdProveedor { get; set; }

    public DateTime Fecha { get; set; }

    public string Estado { get; set; } = null!;

    public DateOnly? FechaPrevista { get; set; }

    public DateTime? FechaRecepcion { get; set; }

    public decimal Subtotal { get; set; }

    public decimal Impuestos { get; set; }

    public decimal Total { get; set; }

    public string? Observaciones { get; set; }

    public int RegistradoPor { get; set; }

    public virtual Proveedor IdProveedorNavigation { get; set; } = null!;

    public virtual ICollection<LineaCompra> LineaCompra { get; set; } = new List<LineaCompra>();

    public virtual ICollection<MovimientoStock> MovimientoStock { get; set; } = new List<MovimientoStock>();

    public virtual Empleado RegistradoPorNavigation { get; set; } = null!;
}
