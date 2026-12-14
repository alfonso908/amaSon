using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class DocumentoVersion
{
    public int IdDocumentoVersion { get; set; }

    public int IdDocumento { get; set; }

    public int Version { get; set; }

    public string RutaFichero { get; set; } = null!;

    public int SubidoPor { get; set; }

    public DateTime FechaSubida { get; set; }

    public string? Comentario { get; set; }

    public virtual Documento IdDocumentoNavigation { get; set; } = null!;

    public virtual Usuario SubidoPorNavigation { get; set; } = null!;
}
