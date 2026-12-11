using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Empleado
{
    public int IdUsuario { get; set; }

    public int IdDepartamento { get; set; }

    public string? Puesto { get; set; }

    public int? IdResponsable { get; set; }

    public DateOnly? FechaContratacion { get; set; }

    public string? Disponibilidad { get; set; }

    public virtual ICollection<ContactoExterno> ContactoExterno { get; set; } = new List<ContactoExterno>();

    public virtual ICollection<Devolucion> Devolucion { get; set; } = new List<Devolucion>();

    public virtual Departamento IdDepartamentoNavigation { get; set; } = null!;

    public virtual Empleado? IdResponsableNavigation { get; set; }

    public virtual Usuario IdUsuarioNavigation { get; set; } = null!;

    public virtual ICollection<Empleado> InverseIdResponsableNavigation { get; set; } = new List<Empleado>();

    public virtual ICollection<Pedido> PedidoRegistradoPorNavigation { get; set; } = new List<Pedido>();

    public virtual ICollection<Pedido> PedidoRevisadoPorNavigation { get; set; } = new List<Pedido>();

    public virtual ICollection<PuntoColaborador> PuntoColaborador { get; set; } = new List<PuntoColaborador>();

    public virtual ICollection<Reclamacion> Reclamacion { get; set; } = new List<Reclamacion>();

    public virtual ICollection<Ruta> RutaIdRepartidorNavigation { get; set; } = new List<Ruta>();

    public virtual ICollection<Ruta> RutaRevisadaPorNavigation { get; set; } = new List<Ruta>();

    public virtual ICollection<Solicitud> Solicitud { get; set; } = new List<Solicitud>();
}
