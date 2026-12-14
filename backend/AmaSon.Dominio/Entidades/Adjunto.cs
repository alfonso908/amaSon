using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Adjunto
{
    public int IdAdjunto { get; set; }

    public int? IdMensaje { get; set; }

    public int? IdMensajeRetenido { get; set; }

    public int? IdSolicitud { get; set; }

    public string NombreFichero { get; set; } = null!;

    public string RutaFichero { get; set; } = null!;

    public string? TipoMime { get; set; }

    public long TamanoBytes { get; set; }

    public virtual Mensaje? IdMensajeNavigation { get; set; }

    public virtual MensajeRetenido? IdMensajeRetenidoNavigation { get; set; }

    public virtual Solicitud? IdSolicitudNavigation { get; set; }
}
