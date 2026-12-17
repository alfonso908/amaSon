using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class ReclamacionSeguimiento
{
    public int IdReclamacionSeguimiento { get; set; }

    public int IdReclamacion { get; set; }

    public DateTime Fecha { get; set; }

    public int? IdUsuario { get; set; }

    public string Tipo { get; set; } = null!;

    public string? EstadoAnterior { get; set; }

    public string? EstadoNuevo { get; set; }

    public int? IdDepartamento { get; set; }

    public int? AsignadoA { get; set; }

    public string? Comentario { get; set; }

    public bool VisibleCliente { get; set; }

    public virtual Empleado? AsignadoANavigation { get; set; }

    public virtual Departamento? IdDepartamentoNavigation { get; set; }

    public virtual Reclamacion IdReclamacionNavigation { get; set; } = null!;

    public virtual Usuario? IdUsuarioNavigation { get; set; }
}
