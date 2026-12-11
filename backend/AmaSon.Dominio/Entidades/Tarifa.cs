using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Tarifa
{
    public int IdTarifa { get; set; }

    public string TipoEnvio { get; set; } = null!;

    public string Tamano { get; set; } = null!;

    public decimal PesoMaxKg { get; set; }

    public decimal Precio { get; set; }

    public bool? Activa { get; set; }

    public virtual ICollection<Paquete> Paquete { get; set; } = new List<Paquete>();
}
