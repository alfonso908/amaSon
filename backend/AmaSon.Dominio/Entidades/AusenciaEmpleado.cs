using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class AusenciaEmpleado
{
    public int IdAusenciaEmpleado { get; set; }

    public int IdUsuario { get; set; }

    public string Tipo { get; set; } = null!;

    public DateOnly FechaInicio { get; set; }

    public DateOnly? FechaFin { get; set; }

    public string? Motivo { get; set; }

    public int? RegistradoPor { get; set; }

    public virtual Empleado IdUsuarioNavigation { get; set; } = null!;

    public virtual Empleado? RegistradoPorNavigation { get; set; }
}
