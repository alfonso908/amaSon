namespace Amason.Api.Domain;

// Cuando añadáis ASP.NET Core Identity, Usuario pasará a heredar de IdentityUser<int>
// y Email/contraseña los gestionará Identity.
public class Usuario
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string Email { get; set; } = "";
    public string EmailNormalizado { get; set; } = "";
    public TipoEmail TipoEmail { get; set; }
    public Rol Rol { get; set; }
    public string? Departamento { get; set; }
    public bool Activo { get; set; } = true;
    public bool Validado { get; set; } = true; // los puntos de recogida empiezan en false
}

// Credenciales de la cuenta de Gmail de un empleado. El empleado NUNCA las conoce.
public class CuentaCorreo
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }
    public string Email { get; set; } = "";
    public string AppPasswordCifrada { get; set; } = ""; // cifrada con ProtectorCredenciales
}

// Lista de confianza: externos con los que se puede hablar.
public class ContactoExterno
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string EmailNormalizado { get; set; } = "";
    public string? Nombre { get; set; }
    public EstadoContacto Estado { get; set; } = EstadoContacto.Pendiente;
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
    public int? RemitenteId { get; set; }      // null si viene de fuera
    public Usuario? Remitente { get; set; }
    public string? EmailExterno { get; set; }  // remitente externo (Entrante)
    public string Asunto { get; set; } = "";
    public string Cuerpo { get; set; } = "";
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public OrigenMensaje Origen { get; set; }
    public string? MessageIdSmtp { get; set; }
    public int? RespuestaAId { get; set; }
    public Mensaje? RespuestaA { get; set; }
    public List<MensajeDestinatario> Destinatarios { get; set; } = new();
}

public class MensajeDestinatario
{
    public int Id { get; set; }
    public int MensajeId { get; set; }
    public Mensaje? Mensaje { get; set; }
    public int? UsuarioId { get; set; }        // destinatario interno
    public Usuario? Usuario { get; set; }
    public string? EmailExterno { get; set; }  // destinatario externo (Saliente)
    public bool Leido { get; set; }
    public bool Eliminado { get; set; }
}

// Correos recibidos de remitentes pendientes, a la espera de que el admin decida.
public class MensajeRetenido
{
    public int Id { get; set; }
    public int ContactoExternoId { get; set; }
    public ContactoExterno? ContactoExterno { get; set; }
    public int DestinatarioId { get; set; }
    public Usuario? Destinatario { get; set; }
    public string RemitenteEmail { get; set; } = "";
    public string Asunto { get; set; } = "";
    public string Cuerpo { get; set; } = "";
    public DateTime FechaRecepcion { get; set; } = DateTime.UtcNow;
    public string? MessageIdSmtp { get; set; }
}
