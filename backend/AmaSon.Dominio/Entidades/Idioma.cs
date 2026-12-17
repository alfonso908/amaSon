using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Idioma
{
    public int IdIdioma { get; set; }

    public string Codigo { get; set; } = null!;

    public string Nombre { get; set; } = null!;

    public bool PorDefecto { get; set; }

    public bool? Activo { get; set; }

    public sbyte? DefectoUnico { get; set; }

    public virtual ICollection<ContenidoHistorial> ContenidoHistorial { get; set; } = new List<ContenidoHistorial>();

    public virtual ICollection<ImagenTraduccion> ImagenTraduccion { get; set; } = new List<ImagenTraduccion>();

    public virtual ICollection<ManualSeccionTraduccion> ManualSeccionTraduccion { get; set; } = new List<ManualSeccionTraduccion>();

    public virtual ICollection<ManualVersion> ManualVersion { get; set; } = new List<ManualVersion>();

    public virtual ICollection<NotificacionEmail> NotificacionEmail { get; set; } = new List<NotificacionEmail>();

    public virtual ICollection<TextoTraduccion> TextoTraduccion { get; set; } = new List<TextoTraduccion>();

    public virtual ICollection<Usuario> Usuario { get; set; } = new List<Usuario>();
}
