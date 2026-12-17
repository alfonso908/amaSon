using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class VContenidoPendiente
{
    public string Tipo { get; set; } = null!;

    public string Elemento { get; set; } = null!;

    public string Idioma { get; set; } = null!;

    public string Situacion { get; set; } = null!;
}
