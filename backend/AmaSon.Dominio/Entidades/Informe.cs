using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Informe
{
    public int IdInforme { get; set; }

    public string Tipo { get; set; } = null!;

    public DateOnly FechaInicio { get; set; }

    public DateOnly FechaFin { get; set; }

    public int NumeroPedidos { get; set; }

    public decimal TotalVentas { get; set; }

    public string? Contenido { get; set; }

    public int GeneradoPor { get; set; }

    public DateTime FechaGeneracion { get; set; }

    public virtual Usuario GeneradoPorNavigation { get; set; } = null!;
}
