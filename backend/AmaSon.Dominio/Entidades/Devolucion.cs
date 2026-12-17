using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Devolucion
{
    public int IdDevolucion { get; set; }

    public int IdPaquete { get; set; }

    public int? IdPunto { get; set; }

    public DateTime FechaSolicitud { get; set; }

    public string? Motivo { get; set; }

    public string Estado { get; set; } = null!;

    public decimal? Importe { get; set; }

    public decimal? ImporteReembolso { get; set; }

    public DateTime? FechaReembolso { get; set; }

    public int? ReembolsadoPor { get; set; }

    public int? IdRuta { get; set; }

    public short? OrdenRuta { get; set; }

    public virtual Paquete IdPaqueteNavigation { get; set; } = null!;

    public virtual PuntoColaborador? IdPuntoNavigation { get; set; }

    public virtual Ruta? IdRutaNavigation { get; set; }

    public virtual ICollection<Pago> Pago { get; set; } = new List<Pago>();

    public virtual Empleado? ReembolsadoPorNavigation { get; set; }
}
