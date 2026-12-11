using AmaSonApi.Models;

namespace AmaSonApi.Repositories;

// "Contrato": qué se puede pedir sobre repartidores, sin decir de dónde salen los datos.
public interface IRepartidorRepository
{
    Task<Repartidor?> BuscarPorEmailAsync(string email, CancellationToken cancellationToken);
}
