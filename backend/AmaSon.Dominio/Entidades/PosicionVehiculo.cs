using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class PosicionVehiculo
{
    public long IdPosicion { get; set; }

    public int IdVehiculo { get; set; }

    public int? IdRuta { get; set; }

    public DateTime FechaHora { get; set; }

    public decimal Latitud { get; set; }

    public decimal Longitud { get; set; }

    public bool Simulada { get; set; }

    public virtual Ruta? IdRutaNavigation { get; set; }

    public virtual Vehiculo IdVehiculoNavigation { get; set; } = null!;
}
