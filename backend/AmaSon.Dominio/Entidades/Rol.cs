using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Rol
{
    public int IdRol { get; set; }

    public string Nombre { get; set; } = null!;

    public string? Descripcion { get; set; }

    public int? IdDepartamento { get; set; }

    public bool EsDeSistema { get; set; }

    public virtual Departamento? IdDepartamentoNavigation { get; set; }

    public virtual ICollection<RolPermiso> RolPermiso { get; set; } = new List<RolPermiso>();

    public virtual ICollection<Usuario> Usuario { get; set; } = new List<Usuario>();
}
