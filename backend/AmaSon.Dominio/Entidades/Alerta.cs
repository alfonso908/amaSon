using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Alerta
{
    public int IdAlerta { get; set; }

    public int? IdUsuario { get; set; }

    public int? IdDepartamento { get; set; }

    public string Tipo { get; set; } = null!;

    public int? IdReclamacion { get; set; }

    public string? ClaveTexto { get; set; }

    public string? Parametros { get; set; }

    public string Mensaje { get; set; } = null!;

    public int? IdPaquete { get; set; }

    public DateTime Fecha { get; set; }

    public bool Leida { get; set; }

    public virtual Departamento? IdDepartamentoNavigation { get; set; }

    public virtual Paquete? IdPaqueteNavigation { get; set; }

    public virtual Reclamacion? IdReclamacionNavigation { get; set; }

    public virtual Usuario? IdUsuarioNavigation { get; set; }
}
