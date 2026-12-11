using Amason.Api.Correo;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Identity;

namespace Amason.Api.Data;

// Datos de ejemplo para desarrollar sin la BD definitiva. SOLO se cargan en Development.
// Los correos @example.com son ficticios: solo sirven para probar la lógica y con Mailpit.
public static class DatosPrueba
{
    // Contraseña de todos los usuarios de prueba. Nunca usarla fuera de desarrollo.
    public const string PasswordPruebas = "Amason123!";

    private static readonly PasswordHasher<Usuario> Hasher = new();

    public static void Sembrar(AmasonDbContext db)
    {
        if (db.Usuarios.Any()) return;

        var ceo = Crear("CEO amaSón", "amason.empresa@gmail.com", Rol.Ceo, TipoEmail.Corporativo, "Dirección");
        var jefaAdmin = Crear("Laura Gómez", "laura.amason@gmail.com", Rol.JefeAdministracion, TipoEmail.Corporativo, "Administración");
        var juan = Crear("Juan Pérez", "juan.amason@gmail.com", Rol.Logistica, TipoEmail.Corporativo, "Logística");
        var antiguo = Crear("Antiguo Empleado", "antiguo.amason@gmail.com", Rol.Logistica, TipoEmail.Corporativo, "Logística");
        antiguo.Activo = false;

        var punto = Crear("Punto Recogida Centro", "punto.centro@example.com", Rol.PuntoRecogida, TipoEmail.Personal, null);
        punto.Validado = false;

        db.Usuarios.AddRange(ceo, jefaAdmin, juan, antiguo, punto);
        db.SaveChanges();

        // Sin contraseña de aplicación: con Mailpit no hace falta autenticarse.
        // Las reales se guardarán cifradas desde el panel de administración.
        db.CuentasCorreo.AddRange(
            new CuentaCorreo { UsuarioId = ceo.Id, Email = ceo.Email! },
            new CuentaCorreo { UsuarioId = jefaAdmin.Id, Email = jefaAdmin.Email! },
            new CuentaCorreo { UsuarioId = juan.Id, Email = juan.Email! });

        db.ContactosExternos.AddRange(
            Contacto("cliente.aprobado@example.com", "Cliente Aprobado", EstadoContacto.Aprobado, jefaAdmin.Id),
            Contacto("desconocido@example.com", "Desconocido", EstadoContacto.Pendiente, null),
            Contacto("revocado@example.com", "Cliente Revocado", EstadoContacto.Revocado, jefaAdmin.Id));

        db.SaveChanges();
    }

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
