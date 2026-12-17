using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class ManualSeccionTraduccion
{
    public int IdManualSeccion { get; set; }

    public int IdIdioma { get; set; }

    public string Titulo { get; set; } = null!;

    public string? Resumen { get; set; }

    public string Contenido { get; set; } = null!;

    public bool Revisado { get; set; }

    public int? ModificadoPor { get; set; }

    public DateTime FechaModificacion { get; set; }

    public virtual Idioma IdIdiomaNavigation { get; set; } = null!;

    public virtual ManualSeccion IdManualSeccionNavigation { get; set; } = null!;

    public virtual Usuario? ModificadoPorNavigation { get; set; }
}
