namespace AmaSon.Dominio.Entidades;

/// <summary>Solicitud de una empresa para vender en la tienda. Aprobada, es su permiso para hacerlo.</summary>
public partial class Vendedor
{
    public int IdCliente { get; set; }

    public string Descripcion { get; set; } = null!;

    public string DireccionAlmacen { get; set; } = null!;

    public string CiudadAlmacen { get; set; } = null!;

    public string CpAlmacen { get; set; } = null!;

    public string Estado { get; set; } = null!;

    public string? MotivoRechazo { get; set; }

    public DateTime FechaSolicitud { get; set; }

    public DateTime? FechaRevision { get; set; }

    public int? RevisadoPor { get; set; }

    public virtual Cliente IdClienteNavigation { get; set; } = null!;

    public virtual Empleado? RevisadoPorNavigation { get; set; }
}
