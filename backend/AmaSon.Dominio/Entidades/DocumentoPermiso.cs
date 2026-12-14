using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class DocumentoPermiso
{
    public int IdDocumentoPermiso { get; set; }

    public int IdDocumento { get; set; }

    public int? IdDepartamento { get; set; }

    public int? IdUsuario { get; set; }

    public string Nivel { get; set; } = null!;

    public int AsignadoPor { get; set; }

    public DateTime Fecha { get; set; }

    public virtual Usuario AsignadoPorNavigation { get; set; } = null!;

    public virtual Departamento? IdDepartamentoNavigation { get; set; }

    public virtual Documento IdDocumentoNavigation { get; set; } = null!;

    public virtual Usuario? IdUsuarioNavigation { get; set; }
}
