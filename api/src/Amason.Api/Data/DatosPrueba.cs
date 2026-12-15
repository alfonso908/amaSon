using Amason.Api.Correo;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Identity;

namespace Amason.Api.Data;

// Datos de los TESTS (juan, laura, ana...). Solo se cargan con DatosPrueba:Conjunto = Tests,
// que pone FabricaApi. Al desarrollar se cargan los de DatosBaseDatos (copia de la BD MySQL).
// Los correos @example.com son ficticios: solo sirven para probar la lógica y con Mailpit.
// Las cuentas @amason.com no son correos reales: son el usuario con el que se entra.
public static class DatosPrueba
{
    // Contraseña de todos los usuarios de prueba. Nunca usarla fuera de desarrollo.
    public const string PasswordPruebas = "Amason123!";

    private static readonly PasswordHasher<Usuario> Hasher = new();

    public static void Sembrar(AmasonDbContext db)
    {
        if (db.Usuarios.Any()) return;

        var ceo = CuentaAmason("Elena Ruiz", "elena@amason.com", Rol.Ceo, "Dirección", puedeEnviarExterno: true);
        var jefaAdmin = CuentaAmason("Laura Gómez", "laura@amason.com", Rol.JefeAdministracion, "Administración", puedeEnviarExterno: true);
        var juan = CuentaAmason("Juan Pérez", "juan@amason.com", Rol.Logistica, "Logística", puedeEnviarExterno: true);
        var ana = CuentaAmason("Ana Martín", "ana@amason.com", Rol.Logistica, "Logística", puedeEnviarExterno: false);
        var pedro = CuentaAmason("Pedro Sanz", "pedro@amason.com", Rol.Repartidor, "Reparto", puedeEnviarExterno: false);

        var nuevo = CuentaAmason("Nuevo Empleado", "nuevo@amason.com", Rol.Logistica, "Logística", puedeEnviarExterno: false);
        nuevo.DebeCambiarPassword = true; // recién dado de alta por el admin

        var antiguo = CuentaAmason("Antiguo Empleado", "antiguo@amason.com", Rol.Logistica, "Logística", puedeEnviarExterno: true);
        antiguo.Activo = false; // dado de baja: su etiqueta "antiguo" queda reservada para siempre

        var puntoNorte = PuntoRecogida("Marta Norte", "punto.norte@example.com", "Punto Recogida Norte", "B11111111");
        var puntoCentro = PuntoRecogida("Carlos Centro", "punto.centro@example.com", "Punto Recogida Centro", "B22222222");
        // ha rellenado el formulario, pero el admin aún no lo ha aceptado
        puntoCentro.Validado = false;
        puntoCentro.Punto!.Estado = EstadoSolicitudPunto.Pendiente;

        db.Usuarios.AddRange(ceo, jefaAdmin, juan, ana, pedro, nuevo, antiguo, puntoNorte, puntoCentro);
        db.SaveChanges();

        puntoNorte.Punto!.ResueltoPorId = jefaAdmin.Id;
        db.SaveChanges();

        var solicitudJuan = Contacto("proveedor@example.com", "Proveedor Nuevo", EstadoContacto.Pendiente, null);
        solicitudJuan.Origen = OrigenContacto.SolicitudEmpleado;
        solicitudJuan.SolicitadoPorId = juan.Id;
        solicitudJuan.Motivo = "Nos va a suministrar las cajas a partir de enero";

        var desconocido = Contacto("desconocido@example.com", "Desconocido", EstadoContacto.Pendiente, null);
        desconocido.Origen = OrigenContacto.CorreoRecibido;

        var cliente = Contacto("cliente.aprobado@example.com", "Cliente Aprobado", EstadoContacto.Aprobado, jefaAdmin.Id);
        db.ContactosExternos.AddRange(
            cliente,
            desconocido,
            Contacto("revocado@example.com", "Cliente Revocado", EstadoContacto.Revocado, jefaAdmin.Id),
            solicitudJuan);

        db.SaveChanges();

        // Correo externo de Juan: el cliente le escribe y Juan le contesta (mismo hilo)
        var hace2h = DateTime.UtcNow.AddHours(-2);
        var pregunta = new Mensaje
        {
            Origen = OrigenMensaje.Entrante, ContactoExternoId = cliente.Id, EmailExterno = cliente.Email,
            Asunto = "¿Dónde está mi pedido?", Cuerpo = "Hola, el pedido 1234 aún no ha llegado.",
            Fecha = hace2h, MessageIdSmtp = "pregunta-1234@example.com",
            Destinatarios = [new MensajeDestinatario { UsuarioId = juan.Id, DireccionEnvio = "amason.empresa+juan@gmail.com", Leido = true }]
        };
        db.Mensajes.Add(pregunta);
        db.SaveChanges();
        db.Mensajes.Add(new Mensaje
        {
            Origen = OrigenMensaje.Saliente, RemitenteId = juan.Id, RespuestaAId = pregunta.Id,
            Asunto = "Re: ¿Dónde está mi pedido?", Cuerpo = "Sale hoy del almacén. ¡Gracias por avisar!",
            Fecha = hace2h.AddMinutes(30), MessageIdSmtp = "respuesta-1234@amason.local",
            Destinatarios = [new MensajeDestinatario { ContactoExternoId = cliente.Id, DireccionEnvio = cliente.Email }]
        });

        // Un remitente sin aprobar también llega a Juan (la lista de confianza solo cuenta para escribir):
        // Juan no podrá contestarle hasta que administración lo apruebe
        db.Mensajes.Add(new Mensaje
        {
            Origen = OrigenMensaje.Entrante, ContactoExternoId = desconocido.Id, EmailExterno = desconocido.Email,
            Asunto = "Presupuesto de transporte", Cuerpo = "¿Nos podéis pasar precios para 200 envíos al mes?",
            Fecha = DateTime.UtcNow.AddHours(-1), MessageIdSmtp = "presupuesto@example.com",
            Destinatarios = [new MensajeDestinatario { UsuarioId = juan.Id, DireccionEnvio = "amason.empresa+juan@gmail.com" }]
        });

        // Retenido: uno sin etiqueta (no se sabe para quién es: lo reparte administración)
        db.MensajesRetenidos.AddRange(
            new MensajeRetenido
            {
                ContactoExternoId = cliente.Id, DireccionPara = "amason.empresa@gmail.com", RemitenteEmail = cliente.Email,
                Asunto = "Factura de noviembre", Cuerpo = "¿A quién le mando la factura?",
                FechaRecepcion = DateTime.UtcNow.AddMinutes(-30), MessageIdSmtp = "factura-noviembre@example.com"
            });
        db.SaveChanges();
    }

    private static Usuario CuentaAmason(string nombre, string email, Rol rol, string departamento, bool puedeEnviarExterno)
    {
        var usuario = Crear(nombre, email, rol, TipoEmail.Amason, departamento);
        usuario.EtiquetaCorreo = DireccionesEmpresa.EtiquetaDesdeEmail(email);
        usuario.PuedeEnviarExterno = puedeEnviarExterno;
        return usuario;
    }

    private static Usuario PuntoRecogida(string nombre, string emailPersonal, string nombreComercial, string cif)
    {
        var usuario = Crear(nombre, emailPersonal, Rol.PuntoRecogida, TipoEmail.Personal, null);
        usuario.Punto = new PuntoColaborador
        {
            NombreComercial = nombreComercial,
            Cif = cif,
            Direccion = "Calle Mayor 1",
            Ciudad = "Madrid",
            CodigoPostal = "28001",
            Estado = EstadoSolicitudPunto.Aprobada,
            FechaResolucion = DateTime.UtcNow
        };
        return usuario;
    }

    // Rellena a mano los campos que normalmente rellena UserManager,
    // para poder sembrar de forma síncrona (y en los tests con BD en memoria).
    internal static Usuario Crear(string nombre, string email, Rol rol, TipoEmail tipo, string? departamento,
        string password = PasswordPruebas)
    {
        var usuario = new Usuario
        {
            Nombre = nombre,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            EmailNormalizado = NormalizadorEmail.Normalizar(email),
            TipoEmail = tipo,
            Rol = rol,
            Departamento = departamento,
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            LockoutEnabled = true
        };
        usuario.PasswordHash = Hasher.HashPassword(usuario, password);
        return usuario;
    }

    internal static ContactoExterno Contacto(string email, string nombre, EstadoContacto estado, int? resueltoPor) => new()
    {
        Email = email,
        EmailNormalizado = NormalizadorEmail.Normalizar(email),
        Nombre = nombre,
        Estado = estado,
        ResueltoPorId = resueltoPor,
        FechaResolucion = resueltoPor is null ? null : DateTime.UtcNow
    };
}
