using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Pedido
{
    public int IdPedido { get; set; }

    public int IdCliente { get; set; }

    public string Tipo { get; set; } = null!;

    public DateTime Fecha { get; set; }

    public string Canal { get; set; } = null!;

    public string Estado { get; set; } = null!;

    public string FormaPago { get; set; } = null!;

    public decimal Subtotal { get; set; }

    public decimal CosteEnvio { get; set; }

    public decimal Impuestos { get; set; }

    public decimal Total { get; set; }

    public int? RegistradoPor { get; set; }

    public int? RevisadoPor { get; set; }

    public virtual ICollection<Albaran> Albaran { get; set; } = new List<Albaran>();

    public virtual Cliente IdClienteNavigation { get; set; } = null!;

    public virtual ICollection<LineaPedido> LineaPedido { get; set; } = new List<LineaPedido>();

    public virtual ICollection<MovimientoStock> MovimientoStock { get; set; } = new List<MovimientoStock>();

    public virtual ICollection<Pago> Pago { get; set; } = new List<Pago>();

    public virtual ICollection<Paquete> Paquete { get; set; } = new List<Paquete>();

    public virtual ICollection<Reclamacion> Reclamacion { get; set; } = new List<Reclamacion>();

    public virtual Empleado? RegistradoPorNavigation { get; set; }

    public virtual Empleado? RevisadoPorNavigation { get; set; }
}
