using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class ContactoExterno
{
    public int IdContactoExterno { get; set; }

    public string Email { get; set; } = null!;

    public string? EmailBase { get; set; }

    public string? Nombre { get; set; }

    public string Origen { get; set; } = null!;

    public int? IdUsuario { get; set; }

    public int? IdCliente { get; set; }

    public int? SolicitadoPor { get; set; }

    public string? Motivo { get; set; }

    public string Estado { get; set; } = null!;

    public DateTime FechaAlta { get; set; }

    public int? RevisadoPor { get; set; }

    public DateTime? FechaRevision { get; set; }

    public virtual Cliente? IdClienteNavigation { get; set; }

    public virtual Usuario? IdUsuarioNavigation { get; set; }

    public virtual ICollection<Mensaje> Mensaje { get; set; } = new List<Mensaje>();

    public virtual ICollection<MensajeDestinatario> MensajeDestinatario { get; set; } = new List<MensajeDestinatario>();

    public virtual ICollection<MensajeRetenido> MensajeRetenido { get; set; } = new List<MensajeRetenido>();

    public virtual Empleado? RevisadoPorNavigation { get; set; }

    public virtual Empleado? SolicitadoPorNavigation { get; set; }
}
