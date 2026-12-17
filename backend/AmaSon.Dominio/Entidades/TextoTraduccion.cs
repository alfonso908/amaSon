using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class TextoTraduccion
{
    public int IdTexto { get; set; }

    public int IdIdioma { get; set; }

    public string Valor { get; set; } = null!;

    public bool Revisado { get; set; }

    public int? ModificadoPor { get; set; }

    public DateTime FechaModificacion { get; set; }

    public virtual Idioma IdIdiomaNavigation { get; set; } = null!;

    public virtual Texto IdTextoNavigation { get; set; } = null!;

    public virtual Usuario? ModificadoPorNavigation { get; set; }
}
