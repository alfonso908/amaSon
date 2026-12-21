using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Paquete
{
    public int IdPaquete { get; set; }

    public string NumeroSeguimiento { get; set; } = null!;

    public string CodigoQr { get; set; } = null!;

    public string CodigoRecogida { get; set; } = null!;

    public int IdEmpresa { get; set; }

    public int? IdCliente { get; set; }

    public int? IdPedido { get; set; }

    public int IdTarifa { get; set; }

    public int? IdRuta { get; set; }

    public short? OrdenRuta { get; set; }

    public TimeOnly? HoraEstimada { get; set; }

    public string TipoEntrega { get; set; } = null!;

    public int? IdPunto { get; set; }

    public string NombreDestinatario { get; set; } = null!;

    public string? DniDestinatario { get; set; }

    public string DireccionDestino { get; set; } = null!;

    public string CpDestino { get; set; } = null!;

    public string? TelefonoDestino { get; set; }

    public string? EmailDestinatario { get; set; }

    public decimal PesoKg { get; set; }

    public string Estado { get; set; } = null!;

    public DateTime? FechaEstimada { get; set; }

    public DateTime? FechaEntrega { get; set; }

    public string? EntregadoEn { get; set; }

    public string? DniReceptor { get; set; }

    public string? FirmaUrl { get; set; }

    /// <summary>Desde dónde se envía: el almacén de un vendedor o la casa de un cliente. Vacío: sale del almacén de amaSón.</summary>
    public string? DireccionOrigen { get; set; }

    public string? CpOrigen { get; set; }

    public short? OrdenRecogida { get; set; }

    /// <summary>carta, regalo u otro, en los envíos que contrata un cliente. Null en el resto.</summary>
    public string? Contenido { get; set; }

    public string? NombreOrigen { get; set; }

    public string? TelefonoOrigen { get; set; }

    /// <summary>Día de la recogida a domicilio. Null en un envío: el cliente lo lleva al almacén.</summary>
    public DateOnly? FechaRecogida { get; set; }

    /// <summary>manana o tarde.</summary>
    public string? FranjaRecogida { get; set; }

    public virtual ICollection<Alerta> Alerta { get; set; } = new List<Alerta>();

    public virtual ICollection<Comision> Comision { get; set; } = new List<Comision>();

    public virtual ICollection<Devolucion> Devolucion { get; set; } = new List<Devolucion>();

    public virtual ICollection<EventoSeguimiento> EventoSeguimiento { get; set; } = new List<EventoSeguimiento>();

    public virtual Cliente? IdClienteNavigation { get; set; }

    public virtual Empresa IdEmpresaNavigation { get; set; } = null!;

    public virtual Pedido? IdPedidoNavigation { get; set; }

    public virtual PuntoColaborador? IdPuntoNavigation { get; set; }

    public int? IdPuntoOrigen { get; set; }

    public virtual PuntoColaborador? IdPuntoOrigenNavigation { get; set; }

    public virtual Ruta? IdRutaNavigation { get; set; }

    public virtual Tarifa IdTarifaNavigation { get; set; } = null!;

    public virtual ICollection<IncidenciaPaquete> IncidenciaPaquete { get; set; } = new List<IncidenciaPaquete>();

    public virtual ICollection<LineaPedido> LineaPedido { get; set; } = new List<LineaPedido>();

    public virtual ICollection<NotificacionEmail> NotificacionEmail { get; set; } = new List<NotificacionEmail>();

    public virtual ICollection<Reclamacion> Reclamacion { get; set; } = new List<Reclamacion>();
}
