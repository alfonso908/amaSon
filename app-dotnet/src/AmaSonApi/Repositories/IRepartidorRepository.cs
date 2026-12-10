using AmaSonApi.Models;

namespace AmaSonApi.Repositories;

// "Contrato": qué se puede pedir sobre repartidores, sin decir de dónde salen los datos.
// Hoy lo cumple RepartidorRepositoryFake (lista en memoria).
// Mañana lo cumplirá una clase que lea de MySQL, y el resto del código no cambiará.
public interface IRepartidorRepository
{
    Repartidor? BuscarPorEmail(string email);
}
