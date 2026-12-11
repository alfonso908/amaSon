using AmaSon.Shared;
using AmaSonApi.Models;

namespace AmaSonApi.Repositories;

// Usuarios de PRUEBA mientras no tenemos la base de datos.
// Son los mismos que los del archivo de datos de prueba (amason_datos_prueba.sql),
// solo los que pueden entrar en la app: el administrador y los repartidores.
// Contraseña de todos: amason1234
//
// Además, dos usuarios cortos para probar rápido (contraseña 1234):
//   repartidor@amason.es → Repartidor      admin@amason.es → Administrador
public class RepartidorRepositoryFake : IRepartidorRepository
{
    private readonly List<Repartidor> _repartidores =
    [
        // Del SQL (id = id_usuario de la tabla usuario)
        Crear(1, "Ernesto Cazzo", "ernesto.cazzo@amason.com", "amason1234", Roles.Administrador),
        Crear(6, "Ana López Castro", "ana.lopez@amason.com", "amason1234", Roles.Repartidor),
        Crear(7, "Luis Sánchez Rey", "luis.sanchez@amason.com", "amason1234", Roles.Repartidor),

        // Para probar rápido
        Crear(98, "Repartidor de prueba", "repartidor@amason.es", "1234", Roles.Repartidor),
        Crear(99, "Administrador de prueba", "admin@amason.es", "1234", Roles.Administrador)
    ];

    private static Repartidor Crear(int id, string nombre, string email, string password, string rol) => new()
    {
        Id = id,
        Nombre = nombre,
        Email = email,
        PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
        Rol = rol
    };

    public Task<Repartidor?> BuscarPorEmailAsync(string email, CancellationToken cancellationToken)
    {
        // Quita espacios de los lados y busca sin distinguir mayúsculas/minúsculas.
        // Si no existe, devuelve null.
        email = email.Trim();
        return Task.FromResult(_repartidores.FirstOrDefault(r =>
            r.Email.Equals(email, StringComparison.OrdinalIgnoreCase)));
    }
}
