using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class MensajeRetenido
{
    public int IdMensajeRetenido { get; set; }

    public int IdCuentaCorreo { get; set; }

    public int IdContactoExterno { get; set; }

    public int? IdDestinatario { get; set; }

    public string DireccionPara { get; set; } = null!;

    public string Asunto { get; set; } = null!;

    public string? Cuerpo { get; set; }

    public DateTime FechaRecepcion { get; set; }

    public string? MessageId { get; set; }

    public string Estado { get; set; } = null!;

    public int? IdMensaje { get; set; }

    public virtual ICollection<Adjunto> Adjunto { get; set; } = new List<Adjunto>();

    public virtual ContactoExterno IdContactoExternoNavigation { get; set; } = null!;

    public virtual CuentaCorreo IdCuentaCorreoNavigation { get; set; } = null!;

    public virtual Empleado? IdDestinatarioNavigation { get; set; }

    public virtual Mensaje? IdMensajeNavigation { get; set; }
}
