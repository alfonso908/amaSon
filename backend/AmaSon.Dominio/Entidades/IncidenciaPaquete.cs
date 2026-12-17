using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class IncidenciaPaquete
{
    public int IdIncidenciaPaquete { get; set; }

    public int IdPaquete { get; set; }

    public string Tipo { get; set; } = null!;

    public string? Descripcion { get; set; }

    public string? FotoUrl { get; set; }

    public DateTime Fecha { get; set; }

    public decimal? Latitud { get; set; }

    public decimal? Longitud { get; set; }

    public int? IdUsuario { get; set; }

    public bool Resuelta { get; set; }

    public virtual Paquete IdPaqueteNavigation { get; set; } = null!;

    public virtual Usuario? IdUsuarioNavigation { get; set; }
}
