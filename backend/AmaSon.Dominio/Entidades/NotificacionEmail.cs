using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class NotificacionEmail
{
    public int IdNotificacionEmail { get; set; }

    public string EmailDestino { get; set; } = null!;

    public int? IdIdioma { get; set; }

    public string? ClaveTexto { get; set; }

    public string? Parametros { get; set; }

    public string Asunto { get; set; } = null!;

    public string Cuerpo { get; set; } = null!;

    public int? IdPaquete { get; set; }

    public string Estado { get; set; } = null!;

    public sbyte Intentos { get; set; }

    public string? Error { get; set; }

    public DateTime FechaCreacion { get; set; }

    public DateTime? FechaEnvio { get; set; }

    public virtual Idioma? IdIdiomaNavigation { get; set; }

    public virtual Paquete? IdPaqueteNavigation { get; set; }
}
