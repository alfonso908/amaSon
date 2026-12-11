using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Configuracion
{
    public int IdConfiguracion { get; set; }

    public string Clave { get; set; } = null!;

    public string Valor { get; set; } = null!;

    public string? Descripcion { get; set; }

    public int? ModificadoPor { get; set; }

    public DateTime FechaModificacion { get; set; }

    public virtual Usuario? ModificadoPorNavigation { get; set; }
}
