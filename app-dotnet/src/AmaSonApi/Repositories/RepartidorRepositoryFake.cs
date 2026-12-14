using AmaSon.Shared;
using AmaSonApi.Models;

namespace AmaSonApi.Repositories;

// Usuarios de PRUEBA mientras no tenemos la base de datos.
// Son los mismos que los del archivo de datos de prueba (amason_datos_prueba.sql),
// solo los que pueden entrar en la app: el administrador y los repartidores.
// Contraseña de los ejemplos originales: amason1234
//
// Además, usuarios cortos para probar rápido (contraseña 1234):
//   repartidor@amason.es → Repartidor      admin@amason.es → Administrador
//   punto@amason.es → Punto de recogida
//
// Las altas y bajas que haga el administrador se guardan en memoria: se pierden al cerrar la API.
public class RepartidorRepositoryFake : IRepartidorRepository
{
    private readonly Lock _cerrojo = new();
    private int _siguienteId = 100;

    private readonly List<Repartidor> _repartidores =
    [
        // Del SQL (id = id_usuario de la tabla usuario)
        Crear(1, "Ernesto Cazzo", "ernesto.cazzo@amason.com", "amason1234", Roles.Administrador),
        Crear(6, "Ana López Castro", "ana.lopez@amason.com", "amason1234", Roles.Repartidor),
        Crear(7, "Luis Sánchez Rey", "luis.sanchez@amason.com", "amason1234", Roles.Repartidor),

        // Para probar rápido
        Crear(98, "Repartidor de prueba", "repartidor@amason.es", "1234", Roles.Repartidor),
        Crear(99, "Administrador de prueba", "admin@amason.es", "1234", Roles.Administrador),
        // Punto de recogida de las rutas de demostración (ver PuntoRecogidaRepositoryDemo)
        Crear(97, "Kiosco Alameda", "punto@amason.es", "1234", Roles.PuntoRecogida),

        // Rutas de prueba en Málaga
        Crear(101, "Repartidor 1", "repartidor1@amason.es", "1234", Roles.Repartidor),
        Crear(102, "Repartidor 2", "repartidor2@amason.es", "1234", Roles.Repartidor),
        Crear(103, "Repartidor 3", "repartidor3@amason.es", "1234", Roles.Repartidor),
        Crear(104, "Repartidor 4", "repartidor4@amason.es", "1234", Roles.Repartidor),
        Crear(105, "Repartidor 5", "repartidor5@amason.es", "1234", Roles.Repartidor)
    ];

    private static Repartidor Crear(int id, string nombre, string email, string password, string rol) => new()
    {
        Id = id,
        Nombre = nombre,
        Email = email,
        PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
        Rol = rol
    };

    // Copia, para que quien la reciba no cambie la lista sin pasar por el cerrojo.
    private static Repartidor Copia(Repartidor r) => new()
    {
        Id = r.Id, Nombre = r.Nombre, Email = r.Email, PasswordHash = r.PasswordHash, Rol = r.Rol, Activo = r.Activo
    };

    public Task<Repartidor?> BuscarPorEmailAsync(string email, CancellationToken cancellationToken)
    {
        // Quita espacios de los lados y busca sin distinguir mayúsculas/minúsculas.
        // Si no existe o está dado de baja, devuelve null.
        email = email.Trim();
        lock (_cerrojo)
        {
            var encontrado = _repartidores.FirstOrDefault(r =>
                r.Activo && r.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
            return Task.FromResult(encontrado is null ? null : Copia(encontrado));
        }
    }

    public Task<IReadOnlyList<Repartidor>> ListarRepartidoresAsync(CancellationToken cancellationToken)
    {
        lock (_cerrojo)
        {
            IReadOnlyList<Repartidor> lista = _repartidores
                .Where(r => r.Rol == Roles.Repartidor)
                .OrderBy(r => r.Nombre)
                .Select(Copia)
                .ToArray();
            return Task.FromResult(lista);
        }
    }

    public Task<Repartidor?> CrearRepartidorAsync(
        string nombre, string apellidos, string email, string passwordHash, CancellationToken cancellationToken)
    {
        var nombreCompleto = string.Join(' ', new[] { nombre, apellidos }.Where(texto => texto != ""));
        return Task.FromResult(CrearCuenta(nombreCompleto, email, passwordHash, Roles.Repartidor));
    }

    // Cuenta nueva con cualquier rol (también la usa el alta de puntos de recogida de prueba).
    // Devuelve null si ya existe una cuenta con ese email.
    public Repartidor? CrearCuenta(string nombre, string email, string passwordHash, string rol)
    {
        lock (_cerrojo)
        {
            if (_repartidores.Any(r => r.Email.Equals(email, StringComparison.OrdinalIgnoreCase)))
                return null;

            var nuevo = new Repartidor
            {
                Id = _siguienteId++,
                Nombre = nombre,
                Email = email,
                PasswordHash = passwordHash,
                Rol = rol
            };
            _repartidores.Add(nuevo);
            return Copia(nuevo);
        }
    }

    public Task<bool> CambiarActivoAsync(int idRepartidor, bool activo, CancellationToken cancellationToken)
    {
        lock (_cerrojo)
        {
            var repartidor = _repartidores.FirstOrDefault(r => r.Id == idRepartidor && r.Rol == Roles.Repartidor);
            if (repartidor is null)
                return Task.FromResult(false);

            repartidor.Activo = activo;
            return Task.FromResult(true);
        }
    }
}
