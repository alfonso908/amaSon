using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class CuentaCorreo
{
    public int IdCuentaCorreo { get; set; }

    public string Email { get; set; } = null!;

    public string? EmailBase { get; set; }

    public bool? Activa { get; set; }

    public sbyte? ActivaUnica { get; set; }

    public DateTime? UltimaSincronizacion { get; set; }

    public long? UltimoUidImap { get; set; }

    public long? UidValidityImap { get; set; }

    public virtual ICollection<MensajeRetenido> MensajeRetenido { get; set; } = new List<MensajeRetenido>();
}
