using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Producto
{
    public int IdProducto { get; set; }

    public int IdEmpresa { get; set; }

    public string Sku { get; set; } = null!;

    public string Nombre { get; set; } = null!;

    public string? Descripcion { get; set; }

    public int? IdCategoria { get; set; }

    public string? ImagenUrl { get; set; }

    public decimal? Precio { get; set; }

    public decimal IvaPorcentaje { get; set; }

    public int? Stock { get; set; }

    public int? StockMinimo { get; set; }

    public decimal PesoKg { get; set; }

    public decimal? AltoCm { get; set; }

    public decimal? AnchoCm { get; set; }

    public decimal? LargoCm { get; set; }

    public bool Fragil { get; set; }

    public bool? Activo { get; set; }

    public int? IdProveedor { get; set; }

    /// <summary>En qué almacén está: amason o vendedor. De ahí sale el envío.</summary>
    public string OrigenEnvio { get; set; } = "amason";

    public virtual Categoria? IdCategoriaNavigation { get; set; }

    public virtual Empresa IdEmpresaNavigation { get; set; } = null!;

    public virtual Proveedor? IdProveedorNavigation { get; set; }

    public virtual ICollection<ImagenProducto> ImagenProducto { get; set; } = new List<ImagenProducto>();

    public virtual ICollection<LineaAlbaran> LineaAlbaran { get; set; } = new List<LineaAlbaran>();

    public virtual ICollection<LineaCarrito> LineaCarrito { get; set; } = new List<LineaCarrito>();

    public virtual ICollection<LineaCompra> LineaCompra { get; set; } = new List<LineaCompra>();

    public virtual ICollection<LineaFactura> LineaFactura { get; set; } = new List<LineaFactura>();

    public virtual ICollection<LineaPedido> LineaPedido { get; set; } = new List<LineaPedido>();

    public virtual ICollection<MovimientoStock> MovimientoStock { get; set; } = new List<MovimientoStock>();

    public virtual ICollection<Reclamacion> Reclamacion { get; set; } = new List<Reclamacion>();

    public virtual ICollection<Resena> Resena { get; set; } = new List<Resena>();
}
