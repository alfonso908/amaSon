using Amason.Api.Correo;
using Amason.Api.Domain;

namespace Amason.Api.Data;

// Datos de ejemplo para desarrollar sin la BD definitiva.
// Los correos @example.com son ficticios: solo sirven para probar la lógica y con Mailpit.
public static class DatosPrueba
{
    public static void Sembrar(AmasonDbContext db)
    {
        if (db.Usuarios.Any()) return;

        var ceo = Empleado("CEO amaSón", "amason.empresa@gmail.com", Rol.Ceo, "Dirección");
        var jefaAdmin = Empleado("Laura Gómez", "laura.amason@gmail.com", Rol.JefeAdministracion, "Administración");
        var juan = Empleado("Juan Pérez", "juan.amason@gmail.com", Rol.Logistica, "Logística");
        var antiguo = Empleado("Antiguo Empleado", "antiguo.amason@gmail.com", Rol.Logistica, "Logística");
        antiguo.Activo = false;

        var punto = new Usuario
        {
            Nombre = "Punto Recogida Centro",
            Email = "punto.centro@example.com",
            EmailNormalizado = NormalizadorEmail.Normalizar("punto.centro@example.com"),
            TipoEmail = TipoEmail.Personal,
            Rol = Rol.PuntoRecogida,
            Validado = false
        };

        db.Usuarios.AddRange(ceo, jefaAdmin, juan, antiguo, punto);
        db.SaveChanges();

        // Sin contraseña: con Mailpit no hace falta autenticarse.
        // Las reales se guardarán cifradas desde el panel de administración.
        db.CuentasCorreo.AddRange(
            new CuentaCorreo { UsuarioId = ceo.Id, Email = ceo.Email },
            new CuentaCorreo { UsuarioId = jefaAdmin.Id, Email = jefaAdmin.Email },
            new CuentaCorreo { UsuarioId = juan.Id, Email = juan.Email });

        db.ContactosExternos.AddRange(
            Contacto("cliente.aprobado@example.com", "Cliente Aprobado", EstadoContacto.Aprobado, jefaAdmin.Id),
            Contacto("desconocido@example.com", "Desconocido", EstadoContacto.Pendiente, null),
            Contacto("revocado@example.com", "Cliente Revocado", EstadoContacto.Revocado, jefaAdmin.Id));

        db.SaveChanges();
    }

    private static Usuario Empleado(string nombre, string email, Rol rol, string departamento) => new()
    {
        Nombre = nombre,
        Email = email,
        EmailNormalizado = NormalizadorEmail.Normalizar(email),
        TipoEmail = TipoEmail.Corporativo,
        Rol = rol,
        Departamento = departamento
    };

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
