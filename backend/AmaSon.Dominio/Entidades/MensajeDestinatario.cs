using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class MensajeDestinatario
{
    public int IdMensajeDestinatario { get; set; }

    public int IdMensaje { get; set; }

    public int? IdUsuario { get; set; }

    public int? IdContactoExterno { get; set; }

    public string? DireccionEnvio { get; set; }

    public bool Leido { get; set; }

    public string Carpeta { get; set; } = null!;

    public virtual ContactoExterno? IdContactoExternoNavigation { get; set; }

    public virtual Mensaje IdMensajeNavigation { get; set; } = null!;

    public virtual Usuario? IdUsuarioNavigation { get; set; }
}
