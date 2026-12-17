using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Ruta
{
    public int IdRuta { get; set; }

    public int? IdAlmacen { get; set; }

    public int IdRepartidor { get; set; }

    public int IdVehiculo { get; set; }

    public DateOnly Fecha { get; set; }

    public string Estado { get; set; } = null!;

    public TimeOnly? HoraInicio { get; set; }

    public TimeOnly? HoraFin { get; set; }

    public decimal? DistanciaKm { get; set; }

    public string? RecorridoPrevisto { get; set; }

    public int? RevisadaPor { get; set; }

    public virtual ICollection<Devolucion> Devolucion { get; set; } = new List<Devolucion>();

    public virtual Almacen? IdAlmacenNavigation { get; set; }

    public virtual Empleado IdRepartidorNavigation { get; set; } = null!;

    public virtual Vehiculo IdVehiculoNavigation { get; set; } = null!;

    public virtual ICollection<Paquete> Paquete { get; set; } = new List<Paquete>();

    public virtual ICollection<PosicionVehiculo> PosicionVehiculo { get; set; } = new List<PosicionVehiculo>();

    public virtual Empleado? RevisadaPorNavigation { get; set; }
}
