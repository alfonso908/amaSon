using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Reclamacion
{
    public int IdReclamacion { get; set; }

    public string Numero { get; set; } = null!;

    public int IdCliente { get; set; }

    public int? IdPedido { get; set; }

    public int? IdPaquete { get; set; }

    public int? IdProducto { get; set; }

    public string Canal { get; set; } = null!;

    public string Motivo { get; set; } = null!;

    public string Asunto { get; set; } = null!;

    public string Descripcion { get; set; } = null!;

    public string Prioridad { get; set; } = null!;

    public string Estado { get; set; } = null!;

    public int IdDepartamento { get; set; }

    public int? AsignadoA { get; set; }

    public DateTime Fecha { get; set; }

    public DateOnly? FechaLimite { get; set; }

    public string? Resolucion { get; set; }

    public string? TipoResolucion { get; set; }

    public decimal? ImporteCompensacion { get; set; }

    public DateTime? FechaResolucion { get; set; }

    public int? RegistradoPor { get; set; }

    public int? IdDocumento { get; set; }

    public virtual ICollection<Alerta> Alerta { get; set; } = new List<Alerta>();

    public virtual Empleado? AsignadoANavigation { get; set; }

    public virtual Cliente IdClienteNavigation { get; set; } = null!;

    public virtual Departamento IdDepartamentoNavigation { get; set; } = null!;

    public virtual Documento? IdDocumentoNavigation { get; set; }

    public virtual Paquete? IdPaqueteNavigation { get; set; }

    public virtual Pedido? IdPedidoNavigation { get; set; }

    public virtual Producto? IdProductoNavigation { get; set; }

    public virtual ICollection<ReclamacionSeguimiento> ReclamacionSeguimiento { get; set; } = new List<ReclamacionSeguimiento>();

    public virtual Empleado? RegistradoPorNavigation { get; set; }
}
