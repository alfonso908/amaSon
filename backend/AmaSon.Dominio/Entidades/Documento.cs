using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Documento
{
    public int IdDocumento { get; set; }

    public string Nombre { get; set; } = null!;

    public string Tipo { get; set; } = null!;

    public string RutaFichero { get; set; } = null!;

    public int IdDepartamento { get; set; }

    public int SubidoPor { get; set; }

    public DateTime FechaSubida { get; set; }

    public int Version { get; set; }

    public bool Eliminado { get; set; }

    public virtual ICollection<DocumentoPermiso> DocumentoPermiso { get; set; } = new List<DocumentoPermiso>();

    public virtual ICollection<DocumentoVersion> DocumentoVersion { get; set; } = new List<DocumentoVersion>();

    public virtual Departamento IdDepartamentoNavigation { get; set; } = null!;

    public virtual ICollection<Reclamacion> Reclamacion { get; set; } = new List<Reclamacion>();

    public virtual Usuario SubidoPorNavigation { get; set; } = null!;
}
