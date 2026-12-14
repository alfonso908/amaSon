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
    Amason,   // cuenta amaSón (usuario@amason.com). Solo es un identificador, no un correo real
    Personal  // correo propio de un punto de recogida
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
    Interno,  // chat interno entre cuentas amaSón, solo en nuestra BD
    Saliente, // enviado a un externo por SMTP (cuenta de empresa + etiqueta)
    Entrante  // recibido de un externo por IMAP
}
