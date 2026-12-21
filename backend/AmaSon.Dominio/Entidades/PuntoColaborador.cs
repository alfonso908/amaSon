using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class PuntoColaborador
{
    public int IdUsuario { get; set; }

    public string NombreComercial { get; set; } = null!;

    public string Cif { get; set; } = null!;

    public string Direccion { get; set; } = null!;

    public string Ciudad { get; set; } = null!;

    public string CodigoPostal { get; set; } = null!;

    public decimal? Latitud { get; set; }

    public decimal? Longitud { get; set; }

    public string? Telefono { get; set; }

    public string? Horario { get; set; }

    public bool Propio { get; set; }

    public decimal? PorcentajeComision { get; set; }

    public bool? Activo { get; set; }

    public string Estado { get; set; } = null!;

    public DateTime FechaSolicitud { get; set; }

    public DateTime? FechaAprobacion { get; set; }

    public int? AprobadoPor { get; set; }

    public virtual Empleado? AprobadoPorNavigation { get; set; }

    public virtual ICollection<Comision> Comision { get; set; } = new List<Comision>();

    public virtual ICollection<Devolucion> Devolucion { get; set; } = new List<Devolucion>();

    public virtual Usuario IdUsuarioNavigation { get; set; } = null!;

    public virtual ICollection<Paquete> Paquete { get; set; } = new List<Paquete>();

    /// <summary>Los envíos que se dejan en él (los de <see cref="Paquete"/> son los que se recogen en él).</summary>
    public virtual ICollection<Paquete> PaqueteOrigen { get; set; } = new List<Paquete>();

    public virtual ICollection<Servicio> Servicio { get; set; } = new List<Servicio>();
}
