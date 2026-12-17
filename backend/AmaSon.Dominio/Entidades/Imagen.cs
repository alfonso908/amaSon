using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Imagen
{
    public int IdImagen { get; set; }

    public string Clave { get; set; } = null!;

    public int? IdPantalla { get; set; }

    public string Tipo { get; set; } = null!;

    public string RutaFichero { get; set; } = null!;

    public string TipoMime { get; set; } = null!;

    public int? AnchoPx { get; set; }

    public int? AltoPx { get; set; }

    public long? TamanoBytes { get; set; }

    public bool? Activa { get; set; }

    public int? SubidoPor { get; set; }

    public DateTime FechaSubida { get; set; }

    public DateTime FechaModificacion { get; set; }

    public virtual ICollection<ContenidoHistorial> ContenidoHistorial { get; set; } = new List<ContenidoHistorial>();

    public virtual Pantalla? IdPantallaNavigation { get; set; }

    public virtual ICollection<ImagenTraduccion> ImagenTraduccion { get; set; } = new List<ImagenTraduccion>();

    public virtual ICollection<ManualSeccionImagen> ManualSeccionImagen { get; set; } = new List<ManualSeccionImagen>();

    public virtual Usuario? SubidoPorNavigation { get; set; }
}
