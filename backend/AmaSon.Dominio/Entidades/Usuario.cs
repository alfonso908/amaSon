using System;
using System.Collections.Generic;

namespace AmaSon.Dominio.Entidades;

public partial class Usuario
{
    public int IdUsuario { get; set; }

    public string? NombreUsuario { get; set; }

    public string? Email { get; set; }

    public string? TipoEmail { get; set; }

    public string PasswordHash { get; set; } = null!;

    public string Nombre { get; set; } = null!;

    public string? Apellidos { get; set; }

    public string? Dni { get; set; }

    public string? Telefono { get; set; }

    public int IdRol { get; set; }

    public bool? Activo { get; set; }

    public bool Validado { get; set; }

    public DateTime FechaAlta { get; set; }

    public DateTime? UltimoAcceso { get; set; }

    public sbyte IntentosFallidos { get; set; }

    public DateTime? BloqueadoHasta { get; set; }

    public DateTime? FechaAceptacionPrivacidad { get; set; }

    public int? IdIdioma { get; set; }

    public bool DebeCambiarPassword { get; set; }

    public string? SelloSeguridad { get; set; }

    public string? EtiquetaCorreo { get; set; }

    public string? EmailBase { get; set; }

    public virtual ICollection<Alerta> Alerta { get; set; } = new List<Alerta>();

    public virtual Cliente? Cliente { get; set; }

    public virtual ICollection<ClienteFormaPago> ClienteFormaPago { get; set; } = new List<ClienteFormaPago>();

    public virtual ICollection<Configuracion> Configuracion { get; set; } = new List<Configuracion>();

    public virtual ICollection<ContactoExterno> ContactoExterno { get; set; } = new List<ContactoExterno>();

    public virtual ICollection<ContenidoHistorial> ContenidoHistorial { get; set; } = new List<ContenidoHistorial>();

    public virtual ICollection<Documento> Documento { get; set; } = new List<Documento>();

    public virtual ICollection<DocumentoPermiso> DocumentoPermisoAsignadoPorNavigation { get; set; } = new List<DocumentoPermiso>();

    public virtual ICollection<DocumentoPermiso> DocumentoPermisoIdUsuarioNavigation { get; set; } = new List<DocumentoPermiso>();

    public virtual ICollection<DocumentoVersion> DocumentoVersion { get; set; } = new List<DocumentoVersion>();

    public virtual Empleado? Empleado { get; set; }

    public virtual ICollection<EventoSeguimiento> EventoSeguimiento { get; set; } = new List<EventoSeguimiento>();

    public virtual Idioma? IdIdiomaNavigation { get; set; }

    public virtual Rol IdRolNavigation { get; set; } = null!;

    public virtual ICollection<Imagen> Imagen { get; set; } = new List<Imagen>();

    public virtual ICollection<ImagenTraduccion> ImagenTraduccion { get; set; } = new List<ImagenTraduccion>();

    public virtual ICollection<IncidenciaPaquete> IncidenciaPaquete { get; set; } = new List<IncidenciaPaquete>();

    public virtual ICollection<Informe> Informe { get; set; } = new List<Informe>();

    public virtual ICollection<ManualSeccionTraduccion> ManualSeccionTraduccion { get; set; } = new List<ManualSeccionTraduccion>();

    public virtual ICollection<ManualVersion> ManualVersion { get; set; } = new List<ManualVersion>();

    public virtual ICollection<Mensaje> Mensaje { get; set; } = new List<Mensaje>();

    public virtual ICollection<MensajeDestinatario> MensajeDestinatario { get; set; } = new List<MensajeDestinatario>();

    public virtual ICollection<MovimientoStock> MovimientoStock { get; set; } = new List<MovimientoStock>();

    public virtual PuntoColaborador? PuntoColaborador { get; set; }

    public virtual ICollection<ReclamacionSeguimiento> ReclamacionSeguimiento { get; set; } = new List<ReclamacionSeguimiento>();

    public virtual ICollection<RegistroActividad> RegistroActividad { get; set; } = new List<RegistroActividad>();

    public virtual ICollection<Solicitud> Solicitud { get; set; } = new List<Solicitud>();

    public virtual ICollection<TextoTraduccion> TextoTraduccion { get; set; } = new List<TextoTraduccion>();

    public virtual ICollection<TokenUsuario> TokenUsuario { get; set; } = new List<TokenUsuario>();

    public virtual ICollection<UsuarioPermiso> UsuarioPermisoAsignadoPorNavigation { get; set; } = new List<UsuarioPermiso>();

    public virtual ICollection<UsuarioPermiso> UsuarioPermisoIdUsuarioNavigation { get; set; } = new List<UsuarioPermiso>();
}
