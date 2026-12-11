using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Comision
{
    public int IdComision { get; set; }

    public int IdPunto { get; set; }

    public int IdPaquete { get; set; }

    public decimal Importe { get; set; }

    public DateOnly Fecha { get; set; }

    public bool Pagada { get; set; }

    public virtual Paquete IdPaqueteNavigation { get; set; } = null!;

    public virtual PuntoColaborador IdPuntoNavigation { get; set; } = null!;
}
