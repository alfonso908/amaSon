using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class UsuarioPermiso
{
    public int IdUsuario { get; set; }

    public int IdPermiso { get; set; }

    public string Nivel { get; set; } = null!;

    public int AsignadoPor { get; set; }

    public DateTime FechaAsignacion { get; set; }

    public virtual Usuario AsignadoPorNavigation { get; set; } = null!;

    public virtual Permiso IdPermisoNavigation { get; set; } = null!;

    public virtual Usuario IdUsuarioNavigation { get; set; } = null!;
}
