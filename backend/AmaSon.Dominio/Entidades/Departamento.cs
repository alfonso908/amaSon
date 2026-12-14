using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Departamento
{
    public int IdDepartamento { get; set; }

    public string Nombre { get; set; } = null!;

    public string? Descripcion { get; set; }

    public string? AliasCorreo { get; set; }

    public virtual ICollection<Alerta> Alerta { get; set; } = new List<Alerta>();

    public virtual ICollection<Documento> Documento { get; set; } = new List<Documento>();

    public virtual ICollection<DocumentoPermiso> DocumentoPermiso { get; set; } = new List<DocumentoPermiso>();

    public virtual ICollection<Empleado> Empleado { get; set; } = new List<Empleado>();

    public virtual ICollection<Reclamacion> Reclamacion { get; set; } = new List<Reclamacion>();

    public virtual ICollection<ReclamacionSeguimiento> ReclamacionSeguimiento { get; set; } = new List<ReclamacionSeguimiento>();

    public virtual ICollection<Rol> Rol { get; set; } = new List<Rol>();
}
