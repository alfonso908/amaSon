using AmaSon.Shared;
using AmaSonApi.Models;

namespace AmaSonApi.Repositories;

// Usuarios de PRUEBA mientras no tenemos la base de datos.
//   repartidor@amason.es / 1234  → Repartidor
//   admin@amason.es      / 1234  → Administrador
public class RepartidorRepositoryFake : IRepartidorRepository
{
    private readonly List<Repartidor> _repartidores =
    [
        new Repartidor
        {
            Id = 1,
            Nombre = "Repartidor de prueba",
            Email = "repartidor@amason.es",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("1234"),
            Rol = Roles.Repartidor
        },
        new Repartidor
        {
            Id = 2,
            Nombre = "Administrador de prueba",
            Email = "admin@amason.es",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("1234"),
            Rol = Roles.Administrador
        }
    ];

    public Repartidor? BuscarPorEmail(string email)
    {
        // Busca sin distinguir mayúsculas/minúsculas. Si no existe, devuelve null.
        return _repartidores.FirstOrDefault(r =>
            r.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
    }
}
