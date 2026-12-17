using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Direccion
{
    public int IdDireccion { get; set; }

    public int IdCliente { get; set; }

    public string Direccion1 { get; set; } = null!;

    public string Ciudad { get; set; } = null!;

    public string CodigoPostal { get; set; } = null!;

    public string? Provincia { get; set; }

    public bool Principal { get; set; }

    public virtual Cliente IdClienteNavigation { get; set; } = null!;
}
