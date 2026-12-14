using Amason.Api.Correo;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Identity;

namespace Amason.Api.Data;

// Datos de ejemplo para desarrollar sin la BD definitiva. SOLO se cargan en Development.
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

        var puntoNorte = PuntoRecogida("Punto Recogida Norte", "punto.norte@example.com");
        var puntoCentro = PuntoRecogida("Punto Recogida Centro", "punto.centro@example.com");
        puntoCentro.Validado = false; // ha rellenado el formulario, pero el admin aún no lo ha aceptado

        db.Usuarios.AddRange(ceo, jefaAdmin, juan, ana, pedro, nuevo, antiguo, puntoNorte, puntoCentro);
        db.SaveChanges();

        db.ContactosExternos.AddRange(
            Contacto("cliente.aprobado@example.com", "Cliente Aprobado", EstadoContacto.Aprobado, jefaAdmin.Id),
            Contacto("desconocido@example.com", "Desconocido", EstadoContacto.Pendiente, null),
            Contacto("revocado@example.com", "Cliente Revocado", EstadoContacto.Revocado, jefaAdmin.Id));

        db.SaveChanges();
    }

    private static Usuario CuentaAmason(string nombre, string email, Rol rol, string departamento, bool puedeEnviarExterno)
    {
        var usuario = Crear(nombre, email, rol, TipoEmail.Amason, departamento);
        usuario.EtiquetaCorreo = DireccionesEmpresa.EtiquetaDesdeEmail(email);
        usuario.PuedeEnviarExterno = puedeEnviarExterno;
        return usuario;
    }

    private static Usuario PuntoRecogida(string nombre, string emailPersonal) =>
        Crear(nombre, emailPersonal, Rol.PuntoRecogida, TipoEmail.Personal, null);

    // Rellena a mano los campos que normalmente rellena UserManager,
    // para poder sembrar de forma síncrona (y en los tests con BD en memoria).
    private static Usuario Crear(string nombre, string email, Rol rol, TipoEmail tipo, string? departamento)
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
        usuario.PasswordHash = Hasher.HashPassword(usuario, PasswordPruebas);
        return usuario;
    }

    private static ContactoExterno Contacto(string email, string nombre, EstadoContacto estado, int? resueltoPor) => new()
    {
        Email = email,
        EmailNormalizado = NormalizadorEmail.Normalizar(email),
        Nombre = nombre,
        Estado = estado,
        ResueltoPorId = resueltoPor,
        FechaResolucion = resueltoPor is null ? null : DateTime.UtcNow
    };
}
