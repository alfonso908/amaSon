using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class RolPermiso
{
    public int IdRol { get; set; }

    public int IdPermiso { get; set; }

    public string Nivel { get; set; } = null!;

    public virtual Permiso IdPermisoNavigation { get; set; } = null!;

    public virtual Rol IdRolNavigation { get; set; } = null!;
}
