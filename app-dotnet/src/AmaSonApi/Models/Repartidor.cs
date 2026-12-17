namespace AmaSonApi.Models;

// Representa una fila de la tabla "repartidores".
// Cuando tengamos la BD real, los nombres deberán coincidir con sus columnas.
public class Repartidor
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string Email { get; set; } = "";

    // Nunca se guarda la contraseña tal cual: solo su hash (BCrypt o ASP.NET Identity, el de la web).
    public string PasswordHash { get; set; } = "";

    // "Administrador" o "Repartidor" (ver AmaSon.Shared.Roles).
    public string Rol { get; set; } = "";

    // false = dado de baja por el administrador: no puede iniciar sesión.
    public bool Activo { get; set; } = true;

    // Solo para puntos de recogida: false si su solicitud no está aprobada o el punto está de baja.
    public bool PuntoAprobado { get; set; } = true;
}
