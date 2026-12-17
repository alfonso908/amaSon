using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class ImagenTraduccion
{
    public int IdImagen { get; set; }

    public int IdIdioma { get; set; }

    public string TextoAlternativo { get; set; } = null!;

    public string? Pie { get; set; }

    public string? RutaFichero { get; set; }

    public int? ModificadoPor { get; set; }

    public DateTime FechaModificacion { get; set; }

    public virtual Idioma IdIdiomaNavigation { get; set; } = null!;

    public virtual Imagen IdImagenNavigation { get; set; } = null!;

    public virtual Usuario? ModificadoPorNavigation { get; set; }
}
