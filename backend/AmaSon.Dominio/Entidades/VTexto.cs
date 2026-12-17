using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class VTexto
{
    public string Clave { get; set; } = null!;

    public string Idioma { get; set; } = null!;

    public string? Pantalla { get; set; }

    public string Tipo { get; set; } = null!;

    public string Valor { get; set; } = null!;

    public int SinTraducir { get; set; }
}
