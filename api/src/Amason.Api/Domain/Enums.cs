namespace Amason.Api.Domain;

public enum Rol
{
    Ceo,
    JefeAdministracion,
    JefeLogistica,
    Logistica,
    Repartidor,
    PuntoRecogida,
    Compras,      // roles que la BD crea aparte (es_de_sistema = FALSE)
    Contabilidad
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

// De dónde salió un contacto de la lista de confianza (como el campo origen de contacto_externo)
public enum OrigenContacto
{
    Manual,             // lo añadió administración
    SolicitudEmpleado,  // lo pidió un empleado
    PuntoRecogida,      // un punto de recogida aceptado
    CorreoRecibido,     // nos escribió alguien que no estaba en la lista (paso 5)
    Cliente
}

// Solicitud de alta de un punto de recogida (como el campo estado de punto_colaborador)
public enum EstadoSolicitudPunto
{
    Pendiente,
    Aprobada,
    Rechazada
}

// Carpetas de quien recibe un mensaje y de quien lo envía (como en la BD)
public enum CarpetaRecibido
{
    Entrada,
    Archivados,
    Papelera
}

public enum CarpetaEnviado
{
    Enviados,
    Archivados,
    Papelera
}

// Correo de fuera que espera a que administración decida (como el estado de mensaje_retenido)
public enum EstadoRetenido
{
    Retenido,
    Entregado,
    Descartado
}

public enum OrigenMensaje
{
    Interno,  // chat interno entre cuentas amaSón, solo en nuestra BD
    Saliente, // enviado a un externo por SMTP (cuenta de empresa + etiqueta)
    Entrante  // recibido de un externo por IMAP
}
