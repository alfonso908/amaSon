using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class RegistroActividad
{
    public long IdRegistro { get; set; }

    public int? IdUsuario { get; set; }

    public string Accion { get; set; } = null!;

    public string? TablaAfectada { get; set; }

    public long? IdAfectado { get; set; }

    public string? Detalle { get; set; }

    public string Resultado { get; set; } = null!;

    public DateTime Fecha { get; set; }

    public virtual Usuario? IdUsuarioNavigation { get; set; }
}
