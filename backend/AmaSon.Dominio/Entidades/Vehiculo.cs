using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Vehiculo
{
    public int IdVehiculo { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.Column("id_almacen")]
    public int? IdAlmacen { get; set; }

    public string Matricula { get; set; } = null!;

    public string Tipo { get; set; } = null!;

    public decimal CapacidadKg { get; set; }

    public int Kilometros { get; set; }

    public string Estado { get; set; } = null!;

    public virtual ICollection<MantenimientoVehiculo> MantenimientoVehiculo { get; set; } = new List<MantenimientoVehiculo>();

    public virtual ICollection<PosicionVehiculo> PosicionVehiculo { get; set; } = new List<PosicionVehiculo>();

    public virtual ICollection<Ruta> Ruta { get; set; } = new List<Ruta>();
}
