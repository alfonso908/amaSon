namespace Amason.Api.Domain;

public enum Rol
{
    Ceo,
    JefeAdministracion,
    JefeLogistica,
    Logistica,
    Repartidor,
    PuntoRecogida
}

public enum TipoEmail
{
    Corporativo, // cuenta creada y controlada por la empresa (nombre.amason@gmail.com)
    Personal     // correo propio, p. ej. de un punto de recogida
}

public enum EstadoContacto
{
    Pendiente,
    Aprobado,
    Rechazado,
    Revocado
}

public enum OrigenMensaje
{
    Interno,  // entre empleados, solo en nuestra BD
    Saliente, // enviado a un externo por SMTP
    Entrante  // recibido de un externo por IMAP
}
