using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Reclamacion
{
    public int IdReclamacion { get; set; }

    public int IdCliente { get; set; }

    public int? IdPedido { get; set; }

    public int? IdPaquete { get; set; }

    public string Canal { get; set; } = null!;

    public string Descripcion { get; set; } = null!;

    public DateTime Fecha { get; set; }

    public string Estado { get; set; } = null!;

    public int? RegistradoPor { get; set; }

    public int? IdDocumento { get; set; }

    public virtual Cliente IdClienteNavigation { get; set; } = null!;

    public virtual Documento? IdDocumentoNavigation { get; set; }

    public virtual Paquete? IdPaqueteNavigation { get; set; }

    public virtual Pedido? IdPedidoNavigation { get; set; }

    public virtual Empleado? RegistradoPorNavigation { get; set; }
}
