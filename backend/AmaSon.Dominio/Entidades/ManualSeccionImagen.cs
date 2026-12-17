using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class ManualSeccionImagen
{
    public int IdManualSeccion { get; set; }

    public int IdImagen { get; set; }

    public short Orden { get; set; }

    public virtual Imagen IdImagenNavigation { get; set; } = null!;

    public virtual ManualSeccion IdManualSeccionNavigation { get; set; } = null!;
}
