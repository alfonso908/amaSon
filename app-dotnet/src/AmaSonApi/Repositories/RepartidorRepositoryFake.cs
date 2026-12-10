using AmaSonApi.Models;

namespace AmaSonApi.Repositories;

// Repartidores de PRUEBA mientras no tenemos la base de datos.
// Usuario: repartidor@amason.es   Contraseña: 1234
public class RepartidorRepositoryFake : IRepartidorRepository
{
    private readonly List<Repartidor> _repartidores =
    [
        new Repartidor
        {
            Id = 1,
            Nombre = "Repartidor de prueba",
            Email = "repartidor@amason.es",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("1234")
        }
    ];

    public Repartidor? BuscarPorEmail(string email)
    {
        // Busca sin distinguir mayúsculas/minúsculas. Si no existe, devuelve null.
        return _repartidores.FirstOrDefault(r =>
            r.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
    }
}
