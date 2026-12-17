using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Mensaje
{
    public int IdMensaje { get; set; }

    public string Sentido { get; set; } = null!;

    public int? IdRemitente { get; set; }

    public int? IdContactoExterno { get; set; }

    public string Asunto { get; set; } = null!;

    public string? Cuerpo { get; set; }

    public DateTime Fecha { get; set; }

    public bool Borrador { get; set; }

    public string? MessageId { get; set; }

    public int? IdRespuestaA { get; set; }

    public string CarpetaRemitente { get; set; } = null!;

    public virtual ICollection<Adjunto> Adjunto { get; set; } = new List<Adjunto>();

    public virtual ContactoExterno? IdContactoExternoNavigation { get; set; }

    public virtual Usuario? IdRemitenteNavigation { get; set; }

    public virtual Mensaje? IdRespuestaANavigation { get; set; }

    public virtual ICollection<Mensaje> InverseIdRespuestaANavigation { get; set; } = new List<Mensaje>();

    public virtual ICollection<MensajeDestinatario> MensajeDestinatario { get; set; } = new List<MensajeDestinatario>();

    public virtual ICollection<MensajeRetenido> MensajeRetenido { get; set; } = new List<MensajeRetenido>();
}
