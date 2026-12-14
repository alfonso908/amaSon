using System.Collections.Concurrent;

namespace AmaSonApi.Services;

// Última posición conocida de cada furgoneta, en memoria.
// No se guarda en MySQL: solo interesa dónde está cada una AHORA, y cambia cada pocos segundos.
// (Si la API se reinicia, el mapa se vuelve a llenar en cuanto los móviles manden su siguiente posición.)
public sealed class PosicionesFurgonetas
{
    // Una posición más antigua que esto ya no se enseña: el repartidor ha cerrado la app o no tiene cobertura.
    public static readonly TimeSpan Caducidad = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<int, Posicion> _ultimas = new();

    public void Guardar(int idRepartidor, double latitud, double longitud, double? rumbo) =>
        _ultimas[idRepartidor] = new(latitud, longitud, rumbo, DateTimeOffset.UtcNow);

    public Posicion? Buscar(int idRepartidor) =>
        _ultimas.TryGetValue(idRepartidor, out var posicion) && DateTimeOffset.UtcNow - posicion.Hora < Caducidad
            ? posicion
            : null;

    public sealed record Posicion(double Latitud, double Longitud, double? Rumbo, DateTimeOffset Hora);
}
