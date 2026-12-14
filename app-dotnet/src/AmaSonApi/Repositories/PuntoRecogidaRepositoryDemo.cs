using AmaSon.Shared;
using AmaSon.Shared.Dtos;

namespace AmaSonApi.Repositories;

// Puntos de recogida de PRUEBA en Málaga, en memoria (los que dé de alta el administrador
// se pierden al cerrar la API).
// Los paquetes del Kiosco Alameda salen de las rutas de prueba: los que tienen que entregarse en un
// punto van "en camino"; cuando el repartidor confirma la entrega (QR del paquete + QR del punto),
// pasan a "en el punto". Los puntos nuevos empiezan sin paquetes.
internal sealed class PuntoRecogidaRepositoryDemo(IRutaRepartoRepository rutas, RepartidorRepositoryFake cuentas)
    : IPuntoRecogidaRepository
{
    public const int IdPunto = 97;              // El usuario punto@amason.es
    public const string CodigoQr = "AMS-PR-0001"; // El código que espera la confirmación de demostración

    private readonly Lock _cerrojo = new();
    private readonly List<PuntoDemo> _puntos =
    [
        new(IdPunto, "punto@amason.es", CodigoQr, new NuevoPuntoRequest
        {
            Nombre = "Kiosco Alameda", Cif = "B29000097", Direccion = "Alameda Principal 20",
            CodigoPostal = "29005", Ciudad = "Málaga", Telefono = "952000097", Horario = "L-S 09:00-21:00"
        })
    ];

    private sealed record PuntoDemo(int Id, string Email, string Qr, NuevoPuntoRequest Datos);

    public async Task<PuntoRecogidaDto?> BuscarAsync(int idUsuario, CancellationToken cancellationToken)
    {
        PuntoDemo? punto;
        lock (_cerrojo)
            punto = _puntos.FirstOrDefault(p => p.Id == idUsuario);
        if (punto is null)
            return null;

        var paquetes = idUsuario == IdPunto ? await PaquetesDeLasRutasAsync(cancellationToken) : [];
        var datos = punto.Datos;
        return new PuntoRecogidaDto(punto.Id, datos.Nombre, datos.Direccion, datos.CodigoPostal,
            Nulo(datos.Horario), Nulo(datos.Telefono), punto.Qr, paquetes);
    }

    public async Task<IReadOnlyList<PuntoAdminDto>> ListarAsync(CancellationToken cancellationToken)
    {
        PuntoDemo[] puntos;
        lock (_cerrojo)
            puntos = [.. _puntos.OrderBy(p => p.Datos.Nombre)];

        var resultado = new List<PuntoAdminDto>();
        foreach (var punto in puntos)
        {
            var paquetes = punto.Id == IdPunto ? await PaquetesDeLasRutasAsync(cancellationToken) : [];
            resultado.Add(ADto(punto,
                paquetes.Count(p => p.Estado == EstadoPaquetePunto.EnCamino),
                paquetes.Count(p => p.Estado == EstadoPaquetePunto.EnElPunto)));
        }
        return resultado;
    }

    public Task<PuntoAdminDto?> CrearAsync(NuevoPuntoRequest datos, string passwordHash, CancellationToken cancellationToken)
    {
        lock (_cerrojo)
        {
            if (_puntos.Any(p => p.Datos.Cif.Equals(datos.Cif, StringComparison.OrdinalIgnoreCase)))
                return Task.FromResult<PuntoAdminDto?>(null);

            // Primero la cuenta (falla si el email ya existe) y luego los datos del punto
            var cuenta = cuentas.CrearCuenta(datos.Nombre, datos.Email, passwordHash, Roles.PuntoRecogida);
            if (cuenta is null)
                return Task.FromResult<PuntoAdminDto?>(null);

            var punto = new PuntoDemo(cuenta.Id, cuenta.Email, PuntoRecogidaRepositoryMySql.CodigoQr(cuenta.Id), datos);
            _puntos.Add(punto);
            return Task.FromResult<PuntoAdminDto?>(ADto(punto, 0, 0));
        }
    }

    private static PuntoAdminDto ADto(PuntoDemo punto, int enCamino, int enElPunto) => new(
        punto.Id, punto.Datos.Nombre, punto.Email, punto.Datos.Direccion, punto.Datos.CodigoPostal,
        punto.Datos.Ciudad, Nulo(punto.Datos.Horario), Nulo(punto.Datos.Telefono), punto.Qr,
        Activo: true, enCamino, enElPunto);

    private static string? Nulo(string texto) => texto == "" ? null : texto;

    private async Task<List<PaquetePuntoDto>> PaquetesDeLasRutasAsync(CancellationToken cancellationToken)
    {
        var paquetes = new List<PaquetePuntoDto>();
        foreach (var asignada in await rutas.ListarActualesAsync(cancellationToken))
        {
            paquetes.AddRange(asignada.Ruta.Entregas
                .Where(entrega => entrega.Tipo == TipoEntrega.PuntoRecogida)
                .Select(entrega => new PaquetePuntoDto(entrega.Codigo, EstadoPaquetePunto.EnCamino)
                {
                    Repartidor = asignada.Repartidor,
                    Matricula = asignada.Ruta.Matricula
                }));
            paquetes.AddRange(asignada.Ruta.EntregasHechas
                .Where(entrega => entrega.Tipo == TipoEntrega.PuntoRecogida)
                .Select(entrega => new PaquetePuntoDto(entrega.CodigoPedido, EstadoPaquetePunto.EnElPunto)
                {
                    Repartidor = asignada.Repartidor,
                    Llegada = entrega.Hora
                }));
        }

        // Uno que ya estaba en el punto desde ayer, para que la lista de prueba tenga de los dos tipos
        paquetes.Add(new PaquetePuntoDto("AMS-DEMO-000009", EstadoPaquetePunto.EnElPunto)
        {
            Llegada = new DateTime(2026, 12, 13, 17, 40, 0, DateTimeKind.Utc)
        });
        return paquetes;
    }
}
