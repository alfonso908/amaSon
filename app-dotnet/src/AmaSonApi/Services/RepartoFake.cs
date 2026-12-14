using AmaSon.Shared;
using AmaSon.Shared.Dtos;

namespace AmaSonApi.Services;

// Las confirmaciones de demostración se guardan por repartidor y ruta.
public sealed class RepartoFake
{
    private readonly Dictionary<(int Repartidor, int Ruta), List<EntregaHechaDto>> _entregas = [];
    private readonly Dictionary<(int Repartidor, int Ruta), string> _estados = [];
    private readonly Dictionary<(int Repartidor, int Ruta, int Paquete), IncidenciaRutaDto> _incidencias = [];
    private readonly Lock _cerrojo = new();

    public RutaRepartoDto LeerPendientes(int idRepartidor, RutaRepartoDto ruta)
    {
        lock (_cerrojo)
        {
            var clave = (idRepartidor, ruta.Id);
            var realizadas = _entregas.GetValueOrDefault(clave)?.ToArray() ?? [];
            var codigos = realizadas.Select(entrega => entrega.CodigoPedido).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var incidencias = _incidencias.Where(par => par.Key.Repartidor == idRepartidor && par.Key.Ruta == ruta.Id)
                .Select(par => par.Value).ToArray();
            var retornos = incidencias.Where(i => i.Estado != EstadoIncidencia.Reintento)
                .Select(i => i.Paquete.IdPaquete).ToHashSet();
            var estado = _estados.GetValueOrDefault(clave, ruta.Estado);
            return ruta with
            {
                Estado = estado,
                Entregas = ruta.Entregas.Where(p => !codigos.Contains(p.Codigo) && !retornos.Contains(p.IdPaquete))
                    .OrderBy(p => _incidencias.ContainsKey((idRepartidor, ruta.Id, p.IdPaquete))).ToArray(),
                EntregasHechas = realizadas,
                PaquetesEntregados = ruta.Entregas.Where(p => codigos.Contains(p.Codigo)).ToArray(),
                Incidencias = incidencias,
                PermiteConfirmar = estado == "en_curso"
            };
        }
    }

    public string? ActualizarJornada(int idRepartidor, RutaRepartoDto ruta, ActualizarJornadaRequest peticion)
    {
        lock (_cerrojo)
        {
            var actual = LeerPendientes(idRepartidor, ruta);
            if (Jornada.Validar(actual, peticion) is { } error)
                return error;

            var clave = (idRepartidor, ruta.Id);
            switch (peticion.Accion)
            {
                case AccionJornada.Empezar:
                    _estados[clave] = "en_curso";
                    break;
                case AccionJornada.Cerrar:
                    _estados[clave] = "finalizada";
                    break;
                default:
                    var paquete = ruta.Entregas.Single(p => p.IdPaquete == peticion.IdPaquete);
                    var clavePaquete = (idRepartidor, ruta.Id, paquete.IdPaquete);
                    var motivo = peticion.Accion == AccionJornada.ConfirmarEnBase
                        ? _incidencias[clavePaquete].Motivo : peticion.Motivo!.Value;
                    _incidencias[clavePaquete] = new(paquete, motivo, Jornada.EstadoDe(peticion.Accion));
                    break;
            }
            return null;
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

            var actual = LeerPendientes(idRepartidor, ruta);
            if (!actual.PermiteConfirmar)
                return (null, "La ruta debe estar en curso.");

            var pendiente = actual.Entregas.FirstOrDefault(entrega =>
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
            _incidencias.Remove((idRepartidor, ruta.Id, pendiente.IdPaquete));
            return (entrega, null);
        }
    }
}
