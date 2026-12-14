using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class ManualVersion
{
    public int IdManualVersion { get; set; }

    public int IdIdioma { get; set; }

    public string Version { get; set; } = null!;

    public DateTime FechaPublicacion { get; set; }

    public string? RutaFichero { get; set; }

    public string? Notas { get; set; }

    public int? PublicadoPor { get; set; }

    public virtual Idioma IdIdiomaNavigation { get; set; } = null!;

    public virtual Usuario? PublicadoPorNavigation { get; set; }
}
