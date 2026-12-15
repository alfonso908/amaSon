using Amason.Api.Correo;
using Amason.Api.Domain;

namespace Amason.Api.Data;

// Copia de los datos de prueba de la BD MySQL (1DAM_alumno03, esquema v11), para desarrollar con las
// mismas cuentas, contactos y correos que el resto del equipo. SOLO se cargan en Development.
// Las fechas de la BD están en hora de Madrid; aquí se guardan en UTC, como todo en la API.
//
// Lo que NO se copia, porque esta API no lo usa: clientes (no entran en el correo), borradores
// y adjuntos. Los correos que en la BD subida siguen retenidos se cargan con la regla de recepción
// nueva (14/12/2026): con etiqueta de un empleado se entregan aunque el remitente esté pendiente.
public static class DatosBaseDatos
{
    // La misma contraseña que las cuentas de prueba de la BD. Nunca usarla fuera de desarrollo.
    public const string PasswordPruebas = "Amason2026!";

    private static readonly TimeZoneInfo Madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

    private const string Buzon = "amason.empresa@gmail.com";

    public static void Sembrar(AmasonDbContext db)
    {
        if (db.Usuarios.Any()) return;

        // 1 · Empleados (cuentas amaSón). Solo Laura, Carlos y Elena han cambiado ya la contraseña provisional.
        var laura = Empleado("Laura Martín Vega", "laura.martin@amason.com", Rol.JefeAdministracion, "Administración", externo: true, yaCambio: true);
        var carlos = Empleado("Carlos Ruiz Herrero", "carlos.ruiz@amason.com", Rol.Ceo, "Dirección", externo: true, yaCambio: true);
        var elena = Empleado("Elena Gómez Prieto", "elena.gomez@amason.com", Rol.JefeLogistica, "Logística", externo: true, yaCambio: true);
        var pablo = Empleado("Pablo Sánchez Molina", "pablo.sanchez@amason.com", Rol.Logistica, "Logística", externo: false, yaCambio: false);
        pablo.AccessFailedCount = 2; // dos intentos fallidos seguidos
        var javier = Empleado("Javier López Castro", "javier.lopez@amason.com", Rol.Repartidor, "Reparto", externo: false, yaCambio: false);
        var marta = Empleado("Marta Díaz Romero", "marta.diaz@amason.com", Rol.Repartidor, "Reparto", externo: false, yaCambio: false);
        var sergio = Empleado("Sergio Navarro Gil", "sergio.navarro@amason.com", Rol.Repartidor, "Reparto", externo: false, yaCambio: false);
        var ana = Empleado("Ana Torres Blanco", "ana.torres@amason.com", Rol.Compras, "Compras", externo: true, yaCambio: false);
        var raul = Empleado("Raúl Moreno Iglesias", "raul.moreno@amason.com", Rol.Contabilidad, "Contabilidad", externo: false, yaCambio: false);
        var david = Empleado("David Ortiz Ramos", "david.ortiz@amason.com", Rol.Logistica, "Logística", externo: false, yaCambio: false);
        david.Activo = false; // dado de baja: su etiqueta "david.ortiz" queda reservada para siempre

        // 2 · Puntos de recogida (correo personal). Papelería Sol y Kiosco Luna, aceptados; Estanco Pérez, pendiente.
        var aceptado = Hora("2026-10-08 12:00");
        var papeleria = Punto("Rosario Sol Medina", "papeleriasol@gmail.com", "Papelería Sol", "45678901G",
            "Calle de Toledo 88", "28005", "912500001", "L-V 9:30-14:00 y 17:00-20:30; S 10:00-14:00", Hora("2026-10-05 10:00"));
        var kiosco = Punto("Tomás Luna Herrera", "kioscoluna.mad@gmail.com", "Kiosco Luna", "B78901230",
            "Paseo de las Delicias 40", "28045", "912500002", "L-D 8:00-21:00", Hora("2026-10-06 10:00"));
        var estanco = Punto("Julián Pérez Campos", "estancoperez@hotmail.com", "Estanco Pérez", "56789012B",
            "Calle Arturo Soria 150", "28043", "912500003", "L-S 9:00-21:00", Hora("2026-12-12 17:00"));

        db.Usuarios.AddRange(laura, carlos, elena, pablo, javier, marta, sergio, ana, raul, david, papeleria, kiosco, estanco);
        db.SaveChanges();

        foreach (var punto in new[] { papeleria, kiosco })
        {
            punto.Validado = true;
            punto.Punto!.Estado = EstadoSolicitudPunto.Aprobada;
            punto.Punto.FechaResolucion = aceptado;
            punto.Punto.ResueltoPorId = laura.Id;
        }

        // 3 · Lista de confianza
        var iberia = Contacto("ventas@distribucionesiberia.es", "Distribuciones Iberia (ventas)", EstadoContacto.Aprobado,
            OrigenContacto.Manual, Hora("2026-09-20 10:00"), laura, "Proveedor habitual");
        var lucia = Contacto("lucia.fernandez@gmail.com", "Lucía Fernández Ortega", EstadoContacto.Aprobado,
            OrigenContacto.Cliente, Hora("2026-10-03 18:30"), laura);
        var transportes = Contacto("soporte@transportesrapidos.es", "Transportes Rápidos (soporte)", EstadoContacto.Pendiente,
            OrigenContacto.SolicitudEmpleado, Hora("2026-12-13 16:00"), null, "Subcontrata para rutas de Toledo");
        transportes.SolicitadoPorId = elena.Id;
        var publicidad = Contacto("info@publicidadmasiva.com", null, EstadoContacto.Rechazado,
            OrigenContacto.CorreoRecibido, Hora("2026-12-10 03:12"), laura, "Correo publicitario");
        var gestoria = Contacto("consultas@gestoriavalle.es", "Gestoría Valle", EstadoContacto.Aprobado,
            OrigenContacto.CorreoRecibido, Hora("2026-12-11 09:00"), laura);
        var proveedorViejo = Contacto("pedidos@proveedorviejo.es", "Proveedor Viejo SL", EstadoContacto.Revocado,
            OrigenContacto.Manual, Hora("2026-09-20 10:00"), laura, "Ya no es proveedor");
        // Al aceptar un punto se propone su correo: Papelería Sol ya está aprobada, Kiosco Luna sigue pendiente
        var contactoPapeleria = Contacto("papeleriasol@gmail.com", "Papelería Sol", EstadoContacto.Aprobado,
            OrigenContacto.PuntoRecogida, aceptado, laura);
        var contactoKiosco = Contacto("kioscoluna.mad@gmail.com", "Kiosco Luna", EstadoContacto.Pendiente,
            OrigenContacto.PuntoRecogida, aceptado, null);

        db.ContactosExternos.AddRange(iberia, lucia, transportes, publicidad, gestoria, proveedorViejo, contactoPapeleria, contactoKiosco);
        db.SaveChanges();

        // 4 · Correo interno
        var rutas = Interno(carlos, "Rutas de la semana",
            "Elena, Pablo: revisad las rutas de esta semana, el camión sigue en el taller.", Hora("2026-12-10 09:00"),
            Para(elena, leido: true), Para(pablo, leido: true, CarpetaRecibido.Archivados));
        db.Mensajes.Add(rutas);
        db.SaveChanges();
        db.Mensajes.Add(Interno(elena, "Re: Rutas de la semana",
            "Recibido. Repartimos la carga entre las dos furgonetas.", Hora("2026-12-10 09:40"),
            Para(carlos, leido: true)));
        var paquete = Interno(pablo, "Paquete AMS2026000006",
            "Marta, el pedido 5 se ha cancelado; no entregues el 006.", Hora("2026-12-14 08:52"),
            Para(marta, leido: false));
        paquete.CarpetaRemitente = CarpetaEnviado.Archivados;
        db.Mensajes.Add(paquete);

        // 5 · Correo externo
        // Ana pide material a Distribuciones Iberia y le contestan (mismo hilo)
        var pedido = Saliente(ana, iberia, "Pedido de mochilas y lámparas",
            "Buenos días, adjuntamos la compra COM-2026-0002. Un saludo.", Hora("2026-12-09 11:30"), "CAAmS0004.ana@mail.gmail.com");
        db.Mensajes.Add(pedido);
        db.SaveChanges();
        db.Mensajes.Add(Entrante(iberia, ana, "Re: Pedido de mochilas y lámparas",
            "Confirmamos el pedido. Entrega prevista el 20 de diciembre.", Hora("2026-12-09 16:02"),
            "IB-55821@distribucionesiberia.es", leido: true, respuestaA: pedido));

        // Lucía pide su factura a Laura y Laura le contesta
        var factura = Entrante(lucia, laura, "Factura de mi pedido",
            "Hola, ¿podéis enviarme la factura del pedido del día 9? Gracias.", Hora("2026-12-12 20:10"),
            "CAL-lucia-001@mail.gmail.com", leido: true);
        db.Mensajes.Add(factura);
        db.SaveChanges();
        var respuesta = Saliente(laura, lucia, "Re: Factura de mi pedido",
            "Hola Lucía, ya la tienes disponible en tu área de cliente. Un saludo.", Hora("2026-12-13 09:15"), "CAAmS0007.laura@mail.gmail.com");
        respuesta.RespuestaAId = factura.Id;
        db.Mensajes.Add(respuesta);

        // Llegaron con la etiqueta de un empleado: se entregan aunque el remitente estuviera sin aprobar
        db.Mensajes.Add(Entrante(gestoria, ana, "Documentación trimestral",
            "Adjuntamos los modelos del trimestre.", Hora("2026-12-11 09:00"), "GV-2026-118@gestoriavalle.es", leido: false));
        db.Mensajes.Add(Entrante(transportes, elena, "Propuesta de colaboración",
            "Os enviamos nuestras tarifas para rutas en Toledo.", Hora("2026-12-13 17:20"), "TR-4471@transportesrapidos.es", leido: false));

        // 6 · Retenidos
        // La publicidad iba a Carlos, pero el remitente está rechazado: descartado
        db.MensajesRetenidos.Add(new MensajeRetenido
        {
            ContactoExternoId = publicidad.Id, DestinatarioId = carlos.Id, RemitenteEmail = publicidad.Email,
            DireccionPara = DireccionesEmpresa.DireccionConEtiqueta(Buzon, carlos.EtiquetaCorreo!),
            Asunto = "¡Duplica tus ventas YA!", Cuerpo = "Oferta exclusiva de publicidad...",
            FechaRecepcion = Hora("2026-12-10 03:12"), MessageIdSmtp = "promo-99812@publicidadmasiva.com",
            Estado = EstadoRetenido.Descartado
        });

        // Lucía escribió a una etiqueta que no existe (+atencioncliente): administración se lo entregó a Laura
        var cambio = Entrante(lucia, laura, "Cambio de dirección",
            "Quiero cambiar la dirección de entrega de mis pedidos.", Hora("2026-12-13 19:45"), "CAL-lucia-002@mail.gmail.com",
            leido: false, direccion: "amason.empresa+atencioncliente@gmail.com");
        db.MensajesRetenidos.Add(new MensajeRetenido
        {
            ContactoExternoId = lucia.Id, DestinatarioId = laura.Id, RemitenteEmail = lucia.Email,
            DireccionPara = "amason.empresa+atencioncliente@gmail.com",
            Asunto = cambio.Asunto, Cuerpo = cambio.Cuerpo, FechaRecepcion = cambio.Fecha, MessageIdSmtp = cambio.MessageIdSmtp,
            Estado = EstadoRetenido.Entregado, Mensaje = cambio
        });
        db.SaveChanges();
    }

    // "2026-12-10 09:00" en hora de Madrid -> UTC
    private static DateTime Hora(string local) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.Parse(local, System.Globalization.CultureInfo.InvariantCulture), Madrid);

    private static Usuario Empleado(string nombre, string email, Rol rol, string departamento, bool externo, bool yaCambio)
    {
        var usuario = DatosPrueba.Crear(nombre, email, rol, TipoEmail.Amason, departamento, PasswordPruebas);
        usuario.EtiquetaCorreo = DireccionesEmpresa.EtiquetaDesdeEmail(email);
        usuario.PuedeEnviarExterno = externo;
        usuario.DebeCambiarPassword = !yaCambio; // el trigger de la BD la pone provisional al dar de alta
        return usuario;
    }

    private static Usuario Punto(string nombre, string email, string nombreComercial, string cif, string direccion,
        string codigoPostal, string telefono, string horario, DateTime fechaSolicitud)
    {
        var usuario = DatosPrueba.Crear(nombre, email, Rol.PuntoRecogida, TipoEmail.Personal, null, PasswordPruebas);
        usuario.Validado = false; // hasta que administración lo acepte
        usuario.Punto = new PuntoColaborador
        {
            NombreComercial = nombreComercial, Cif = cif, Direccion = direccion, Ciudad = "Madrid",
            CodigoPostal = codigoPostal, Telefono = telefono, Horario = horario,
            Estado = EstadoSolicitudPunto.Pendiente, FechaSolicitud = fechaSolicitud
        };
        return usuario;
    }

    private static ContactoExterno Contacto(string email, string? nombre, EstadoContacto estado, OrigenContacto origen,
        DateTime fecha, Usuario? resueltoPor, string? motivo = null)
    {
        var contacto = DatosPrueba.Contacto(email, nombre!, estado, resueltoPor?.Id);
        contacto.Origen = origen;
        contacto.FechaSolicitud = fecha;
        contacto.FechaResolucion = resueltoPor is null ? null : fecha;
        contacto.Motivo = motivo;
        return contacto;
    }

    private static MensajeDestinatario Para(Usuario usuario, bool leido, CarpetaRecibido carpeta = CarpetaRecibido.Entrada) =>
        new() { UsuarioId = usuario.Id, Leido = leido, Carpeta = carpeta };

    private static Mensaje Interno(Usuario remitente, string asunto, string cuerpo, DateTime fecha, params MensajeDestinatario[] para) => new()
    {
        Origen = OrigenMensaje.Interno, RemitenteId = remitente.Id, Asunto = asunto, Cuerpo = cuerpo, Fecha = fecha,
        Destinatarios = [.. para]
    };

    private static Mensaje Saliente(Usuario remitente, ContactoExterno contacto, string asunto, string cuerpo, DateTime fecha,
        string messageId) => new()
    {
        Origen = OrigenMensaje.Saliente, RemitenteId = remitente.Id, Asunto = asunto, Cuerpo = cuerpo, Fecha = fecha,
        MessageIdSmtp = messageId,
        Destinatarios = [new MensajeDestinatario { ContactoExternoId = contacto.Id, DireccionEnvio = contacto.Email }]
    };

    private static Mensaje Entrante(ContactoExterno remitente, Usuario destinatario, string asunto, string cuerpo, DateTime fecha,
        string messageId, bool leido, Mensaje? respuestaA = null, string? direccion = null) => new()
    {
        Origen = OrigenMensaje.Entrante, ContactoExternoId = remitente.Id, EmailExterno = remitente.Email,
        Asunto = asunto, Cuerpo = cuerpo, Fecha = fecha, MessageIdSmtp = messageId, RespuestaAId = respuestaA?.Id,
        Destinatarios =
        [
            new MensajeDestinatario
            {
                UsuarioId = destinatario.Id, Leido = leido,
                DireccionEnvio = direccion ?? DireccionesEmpresa.DireccionConEtiqueta(Buzon, destinatario.EtiquetaCorreo!)
            }
        ]
    };
}
