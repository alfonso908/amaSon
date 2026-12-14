using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class MantenimientoVehiculo
{
    public int IdMantenimientoVehiculo { get; set; }

    public int IdVehiculo { get; set; }

    public DateOnly FechaEntrada { get; set; }

    public DateOnly? FechaSalida { get; set; }

    public string Motivo { get; set; } = null!;

    public int? Kilometros { get; set; }

    public decimal? Coste { get; set; }

    public int? RegistradoPor { get; set; }

    public virtual Vehiculo IdVehiculoNavigation { get; set; } = null!;

    public virtual Empleado? RegistradoPorNavigation { get; set; }
}
