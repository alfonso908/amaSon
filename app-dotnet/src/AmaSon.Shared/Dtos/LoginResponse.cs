namespace AmaSon.Shared.Dtos;

// Lo que la API DEVUELVE a la app si el email y la contraseña son correctos.
public class LoginResponse
{
    // "Pase" que la app enviará en las siguientes peticiones para demostrar quién es.
    public string Token { get; set; } = "";
    public int RepartidorId { get; set; }
    public string Nombre { get; set; } = "";

    // "Administrador" o "Repartidor" (ver la clase Roles).
    public string Rol { get; set; } = "";
}
