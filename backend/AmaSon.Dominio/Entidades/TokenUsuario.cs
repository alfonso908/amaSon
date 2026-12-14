using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class TokenUsuario
{
    public int IdTokenUsuario { get; set; }

    public int IdUsuario { get; set; }

    public string Tipo { get; set; } = null!;

    public string TokenHash { get; set; } = null!;

    public DateTime FechaCreacion { get; set; }

    public DateTime FechaCaducidad { get; set; }

    public DateTime? FechaUso { get; set; }

    public bool Revocado { get; set; }

    public string? Ip { get; set; }

    public virtual Usuario IdUsuarioNavigation { get; set; } = null!;
}
