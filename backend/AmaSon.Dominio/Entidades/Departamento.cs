using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Departamento
{
    public int IdDepartamento { get; set; }

    public string Nombre { get; set; } = null!;

    public string? Descripcion { get; set; }

    public string? AliasCorreo { get; set; }

    public virtual ICollection<Documento> Documento { get; set; } = new List<Documento>();

    public virtual ICollection<Empleado> Empleado { get; set; } = new List<Empleado>();

    public virtual ICollection<Rol> Rol { get; set; } = new List<Rol>();
}
