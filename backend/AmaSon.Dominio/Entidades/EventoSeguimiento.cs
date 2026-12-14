using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class EventoSeguimiento
{
    public long IdEvento { get; set; }

    public int IdPaquete { get; set; }

    public DateTime Fecha { get; set; }

    public string Estado { get; set; } = null!;

    public string? Ciudad { get; set; }

    public decimal? Latitud { get; set; }

    public decimal? Longitud { get; set; }

    public int? IdUsuario { get; set; }

    public string Origen { get; set; } = null!;

    public virtual Paquete IdPaqueteNavigation { get; set; } = null!;

    public virtual Usuario? IdUsuarioNavigation { get; set; }
}
