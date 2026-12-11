using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Permiso
{
    public int IdPermiso { get; set; }

    public string Codigo { get; set; } = null!;

    public string Modulo { get; set; } = null!;

    public string? Descripcion { get; set; }

    public virtual ICollection<RolPermiso> RolPermiso { get; set; } = new List<RolPermiso>();

    public virtual ICollection<UsuarioPermiso> UsuarioPermiso { get; set; } = new List<UsuarioPermiso>();
}
