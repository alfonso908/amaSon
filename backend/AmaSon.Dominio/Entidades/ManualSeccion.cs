using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class ManualSeccion
{
    public int IdManualSeccion { get; set; }

    public int? IdSeccionPadre { get; set; }

    public string Codigo { get; set; } = null!;

    public short Orden { get; set; }

    public string Area { get; set; } = null!;

    public string Plataforma { get; set; } = null!;

    public int? IdPantalla { get; set; }

    public bool Publicada { get; set; }

    public DateTime FechaModificacion { get; set; }

    public virtual Pantalla? IdPantallaNavigation { get; set; }

    public virtual ManualSeccion? IdSeccionPadreNavigation { get; set; }

    public virtual ICollection<ManualSeccion> InverseIdSeccionPadreNavigation { get; set; } = new List<ManualSeccion>();

    public virtual ICollection<ManualSeccionImagen> ManualSeccionImagen { get; set; } = new List<ManualSeccionImagen>();

    public virtual ICollection<ManualSeccionTraduccion> ManualSeccionTraduccion { get; set; } = new List<ManualSeccionTraduccion>();
}
