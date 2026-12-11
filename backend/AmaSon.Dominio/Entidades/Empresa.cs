using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Empresa
{
    public int IdEmpresa { get; set; }

    public string Nombre { get; set; } = null!;

    public string Cif { get; set; } = null!;

    public string Tipo { get; set; } = null!;

    public string? EmailContacto { get; set; }

    public string? Telefono { get; set; }

    public bool? Activa { get; set; }

    public int? IdCliente { get; set; }

    public virtual Cliente? IdClienteNavigation { get; set; }

    public virtual ICollection<Paquete> Paquete { get; set; } = new List<Paquete>();

    public virtual ICollection<Producto> Producto { get; set; } = new List<Producto>();
}
