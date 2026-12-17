using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Texto
{
    public int IdTexto { get; set; }

    public string Clave { get; set; } = null!;

    public int? IdPantalla { get; set; }

    public string Tipo { get; set; } = null!;

    public string? Descripcion { get; set; }

    public short? LongitudMaxima { get; set; }

    public bool? Editable { get; set; }

    public bool? Activo { get; set; }

    public virtual ICollection<ContenidoHistorial> ContenidoHistorial { get; set; } = new List<ContenidoHistorial>();

    public virtual Pantalla? IdPantallaNavigation { get; set; }

    public virtual ICollection<TextoTraduccion> TextoTraduccion { get; set; } = new List<TextoTraduccion>();
}
