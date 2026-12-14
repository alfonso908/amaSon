using AmaSon.Shared;
using AmaSon.Shared.Dtos;

namespace AmaSonApi.Services;

// Las confirmaciones de demostración se guardan por repartidor y ruta.
public sealed class RepartoFake
{
    private readonly Dictionary<(int Repartidor, int Ruta), List<EntregaHechaDto>> _entregas = [];
    private readonly Lock _cerrojo = new();

    public RutaRepartoDto LeerPendientes(int idRepartidor, RutaRepartoDto ruta)
    {
        lock (_cerrojo)
        {
            var realizadas = _entregas.GetValueOrDefault((idRepartidor, ruta.Id))?.ToArray() ?? [];
            var codigos = realizadas.Select(entrega => entrega.CodigoPedido).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return ruta with
            {
                Entregas = ruta.Entregas.Where(pedido => !codigos.Contains(pedido.Codigo)).ToArray(),
                EntregasHechas = realizadas,
                PermiteConfirmar = true
            };
        }
    }

    public (EntregaHechaDto? Entrega, string? Error) Confirmar(
        int idRepartidor, RutaRepartoDto ruta, ConfirmarEntregaRequest peticion, CoordenadaDto posicion)
    {
        var codigo = peticion.CodigoPedido.Trim();
        lock (_cerrojo)
        {
            var clave = (idRepartidor, ruta.Id);
            var entregas = _entregas.GetValueOrDefault(clave);
            var confirmada = entregas?.Find(entrega =>
                string.Equals(codigo, entrega.CodigoPedido, StringComparison.OrdinalIgnoreCase));
            if (confirmada is not null)
                return (confirmada, null);

            var pendiente = ruta.Entregas.FirstOrDefault(entrega =>
                string.Equals(codigo, entrega.Codigo, StringComparison.OrdinalIgnoreCase));
            if (pendiente is null)
                return (null, "El paquete no está pendiente en tu ruta.");

            // La app ya lo comprueba, pero la API no se fía: vuelve a validar el DNI/NIE
            if (pendiente.Tipo == TipoEntrega.Cliente && ValidadorDni.Error(peticion.Dni) is { } errorDni)
                return (null, errorDni);

            // Es el código del único punto de recogida de los datos de demostración.
            if (pendiente.Tipo == TipoEntrega.PuntoRecogida
                && !string.Equals(peticion.CodigoPunto?.Trim(), Repositories.PuntoRecogidaRepositoryDemo.CodigoQr,
                    StringComparison.OrdinalIgnoreCase))
                return (null, "Ese QR no es el del punto de recogida.");

            var entrega = new EntregaHechaDto
            {
                CodigoPedido = pendiente.Codigo,
                Destino = pendiente.Direccion,
                Tipo = pendiente.Tipo,
                Lat = posicion.Latitud,
                Lon = posicion.Longitud,
                Hora = DateTime.UtcNow
            };
            if (entregas is null)
                _entregas.Add(clave, entregas = []);

            entregas.Add(entrega);
            return (entrega, null);
        }
    }
}
