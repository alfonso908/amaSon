using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Cliente
{
    public int IdCliente { get; set; }

    public int? IdUsuario { get; set; }

    public string Tipo { get; set; } = null!;

    public string Nombre { get; set; } = null!;

    public string NifCif { get; set; } = null!;

    public string Email { get; set; } = null!;

    public string? Telefono { get; set; }

    public string? Direccion { get; set; }

    public string? Ciudad { get; set; }

    public string? CodigoPostal { get; set; }

    public string ModalidadPago { get; set; } = null!;

    public sbyte? DiaCobro { get; set; }

    public string? Iban { get; set; }

    public DateOnly? FechaMandato { get; set; }

    public bool Especial { get; set; }

    public bool? Activo { get; set; }

    public DateTime FechaAlta { get; set; }

    public virtual Carrito? Carrito { get; set; }

    public virtual ICollection<ClienteFormaPago> ClienteFormaPago { get; set; } = new List<ClienteFormaPago>();

    public virtual ICollection<ContactoExterno> ContactoExterno { get; set; } = new List<ContactoExterno>();

    public virtual ICollection<Direccion> DireccionNavigation { get; set; } = new List<Direccion>();

    public virtual Empresa? Empresa { get; set; }

    public virtual ICollection<Factura> Factura { get; set; } = new List<Factura>();

    public virtual Usuario? IdUsuarioNavigation { get; set; }

    public virtual Vendedor? Vendedor { get; set; }

    public virtual ICollection<Paquete> Paquete { get; set; } = new List<Paquete>();

    public virtual ICollection<Pedido> Pedido { get; set; } = new List<Pedido>();

    public virtual ICollection<Reclamacion> Reclamacion { get; set; } = new List<Reclamacion>();

    public virtual ICollection<Resena> Resena { get; set; } = new List<Resena>();
}
