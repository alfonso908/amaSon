using Microsoft.AspNetCore.Identity;

namespace Amason.Api.Domain;

// Hereda de IdentityUser<int>: Id, Email, UserName, PasswordHash, bloqueo por intentos, etc.
// los gestiona Identity. Aquí solo van los campos propios de amaSón.
public class Usuario : IdentityUser<int>
{
    public string Nombre { get; set; } = "";
    // Email canónico para comparar (sin puntos ni "+" en Gmail). Ojo: no confundir con
    // NormalizedEmail de Identity, que solo pasa a mayúsculas.
    public string EmailNormalizado { get; set; } = "";
    public TipoEmail TipoEmail { get; set; }
    public Rol Rol { get; set; }
    public string? Departamento { get; set; }
    public bool Activo { get; set; } = true;
    public bool Validado { get; set; } = true; // los puntos de recogida empiezan en false

    // Etiqueta para el correo externo: juan@amason.com -> "juan" -> amason.empresa+juan@gmail.com.
    // Única, no se cambia y no se reutiliza. Null en los puntos de recogida.
    public string? EtiquetaCorreo { get; set; }
    // Lo marca el admin al crear la cuenta: puede escribir a contactos de la lista de confianza.
    public bool PuedeEnviarExterno { get; set; }
    // El admin crea la cuenta con una contraseña inicial: hay que cambiarla en el primer acceso.
    public bool DebeCambiarPassword { get; set; }

    // Solo en los puntos de recogida: los datos de su solicitud de alta.
    public PuntoColaborador? Punto { get; set; }
}

// Datos de un punto de recogida (tabla punto_colaborador de la BD). Se crean con el formulario
// público de solicitud y el admin los acepta o rechaza. El Id es el del usuario.
public class PuntoColaborador
{
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public string NombreComercial { get; set; } = "";
    public string Cif { get; set; } = "";
    public string Direccion { get; set; } = "";
    public string Ciudad { get; set; } = "";
    public string CodigoPostal { get; set; } = "";
    public string? Telefono { get; set; }
    public string? Horario { get; set; }
    public EstadoSolicitudPunto Estado { get; set; } = EstadoSolicitudPunto.Pendiente;
    public DateTime FechaSolicitud { get; set; } = DateTime.UtcNow;
    public DateTime? FechaResolucion { get; set; }
    public int? ResueltoPorId { get; set; }
    public Usuario? ResueltoPor { get; set; }
}

// Lista de confianza: externos con los que se puede hablar.
public class ContactoExterno
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string EmailNormalizado { get; set; } = "";
    public string? Nombre { get; set; }
    public EstadoContacto Estado { get; set; } = EstadoContacto.Pendiente;
    public OrigenContacto Origen { get; set; } = OrigenContacto.Manual;
    // Empleado que pidió añadirlo (Origen = SolicitudEmpleado) y por qué
    public int? SolicitadoPorId { get; set; }
    public Usuario? SolicitadoPor { get; set; }
    public int? ResueltoPorId { get; set; }
    public Usuario? ResueltoPor { get; set; }
    public DateTime FechaSolicitud { get; set; } = DateTime.UtcNow;
    public DateTime? FechaResolucion { get; set; }
    public string? Motivo { get; set; }
}

public class Mensaje
{
    public int Id { get; set; }
    public int? RemitenteId { get; set; }      // empleado que lo escribe (Interno y Saliente)
    public Usuario? Remitente { get; set; }
    // Remitente de fuera (Entrante): su contacto de la lista de confianza y la dirección exacta que usó
    public int? ContactoExternoId { get; set; }
    public ContactoExterno? ContactoExterno { get; set; }
    public string? EmailExterno { get; set; }
    public string Asunto { get; set; } = "";
    public string Cuerpo { get; set; } = "";
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public OrigenMensaje Origen { get; set; }
    public string? MessageIdSmtp { get; set; }
    public int? RespuestaAId { get; set; }     // mensaje al que responde (hilos)
    public Mensaje? RespuestaA { get; set; }
    // Dónde lo ve quien lo escribió (campo carpeta_remitente de la BD)
    public CarpetaEnviado CarpetaRemitente { get; set; } = CarpetaEnviado.Enviados;
    public List<MensajeDestinatario> Destinatarios { get; set; } = new();
}

public class MensajeDestinatario
{
    public int Id { get; set; }
    public int MensajeId { get; set; }
    public Mensaje? Mensaje { get; set; }
    // Cada destinatario es un empleado O un contacto externo, nunca los dos:
    //   Interno: un empleado    Saliente: un contacto aprobado    Entrante: un empleado
    public int? UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public int? ContactoExternoId { get; set; }
    public ContactoExterno? ContactoExterno { get; set; }
    // Dirección usada (campo direccion_envio de la BD): la cuenta amaSón, el correo del contacto
    // o, en un Entrante, la dirección con etiqueta a la que llegó (amason.empresa+juan@gmail.com)
    public string? DireccionEnvio { get; set; }
    public bool Leido { get; set; }
    // Dónde lo ve cada destinatario (campo carpeta de la BD). Un mensaje no se borra nunca de
    // verdad: lo comparten remitente y destinatarios, y cada uno lo mueve en sus carpetas.
    public CarpetaRecibido Carpeta { get; set; } = CarpetaRecibido.Entrada;
}

// Correos recibidos que esperan a que el admin decida: remitente no aprobado, o una
// dirección sin etiqueta / con etiqueta desconocida (entonces DestinatarioId es null).
public class MensajeRetenido
{
    public int Id { get; set; }
    public int ContactoExternoId { get; set; }
    public ContactoExterno? ContactoExterno { get; set; }
    public int? DestinatarioId { get; set; }
    public Usuario? Destinatario { get; set; }
    public string DireccionPara { get; set; } = ""; // a qué dirección escribió (p. ej. amason.empresa+juan@gmail.com)
    public string RemitenteEmail { get; set; } = "";
    public string Asunto { get; set; } = "";
    public string Cuerpo { get; set; } = "";
    public DateTime FechaRecepcion { get; set; } = DateTime.UtcNow;
    public string? MessageIdSmtp { get; set; }
    public EstadoRetenido Estado { get; set; } = EstadoRetenido.Retenido;
    // El mensaje que se creó al entregarlo
    public int? MensajeId { get; set; }
    public Mensaje? Mensaje { get; set; }
}
