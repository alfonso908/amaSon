using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class CuentaCorreo
{
    public int IdCuentaCorreo { get; set; }

    public int IdUsuario { get; set; }

    public string Email { get; set; } = null!;

    public byte[] PasswordAppCifrada { get; set; } = null!;

    public bool? Activa { get; set; }

    public DateTime? UltimaSincronizacion { get; set; }

    public long? UltimoUidImap { get; set; }

    public virtual Usuario IdUsuarioNavigation { get; set; } = null!;

    public virtual ICollection<MensajeRetenido> MensajeRetenido { get; set; } = new List<MensajeRetenido>();
}
