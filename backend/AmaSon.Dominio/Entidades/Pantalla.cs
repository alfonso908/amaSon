using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Pantalla
{
    public int IdPantalla { get; set; }

    public string Codigo { get; set; } = null!;

    public string Nombre { get; set; } = null!;

    public string Area { get; set; } = null!;

    public string Plataforma { get; set; } = null!;

    public string? Ruta { get; set; }

    public string? Descripcion { get; set; }

    public short Orden { get; set; }

    public virtual ICollection<Imagen> Imagen { get; set; } = new List<Imagen>();

    public virtual ICollection<ManualSeccion> ManualSeccion { get; set; } = new List<ManualSeccion>();

    public virtual ICollection<Texto> Texto { get; set; } = new List<Texto>();
}
