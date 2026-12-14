using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Solicitud
{
    public int IdSolicitud { get; set; }

    public int IdUsuario { get; set; }

    public string Etiqueta { get; set; } = null!;

    public string Asunto { get; set; } = null!;

    public string Mensaje { get; set; } = null!;

    public DateTime Fecha { get; set; }

    public string Estado { get; set; } = null!;

    public string? Respuesta { get; set; }

    public int? RespondidoPor { get; set; }

    public DateTime? FechaRespuesta { get; set; }

    public virtual ICollection<Adjunto> Adjunto { get; set; } = new List<Adjunto>();

    public virtual Usuario IdUsuarioNavigation { get; set; } = null!;

    public virtual Empleado? RespondidoPorNavigation { get; set; }
}
