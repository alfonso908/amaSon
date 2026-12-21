using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Almacen
{
    public int IdAlmacen { get; set; }

    public string Nombre { get; set; } = null!;

    public string Direccion { get; set; } = null!;

    public string Ciudad { get; set; } = null!;

    public string CodigoPostal { get; set; } = null!;

    public decimal? Latitud { get; set; }

    public decimal? Longitud { get; set; }

    public bool? Activo { get; set; }

    public virtual ICollection<Ruta> Ruta { get; set; } = new List<Ruta>();

    public virtual ICollection<Vehiculo> Vehiculo { get; set; } = new List<Vehiculo>();
}
