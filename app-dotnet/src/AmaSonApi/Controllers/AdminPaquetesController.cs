using AmaSon.Shared;
using AmaSon.Shared.Dtos;
using AmaSonApi.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSonApi.Controllers;

// Los paquetes que lleva cada repartidor, con su QR y todos sus datos: solo para el administrador.
// Sirve también para buscar el que dicta un repartidor por teléfono (el número de su etiqueta).
[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.Administrador)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminPaquetesController(IPaqueteAdminRepository paquetes) : ControllerBase
{
    // GET api/admin/rutas/2/paquetes
    [HttpGet("rutas/{idRuta:int}/paquetes")]
    public async Task<ActionResult<IReadOnlyList<PaqueteAdminDto>>> DeRuta(int idRuta, CancellationToken cancellationToken)
    {
        var lista = await paquetes.ListarDeRutaAsync(idRuta, cancellationToken);
        return lista is null ? Problem(statusCode: 404, detail: "No existe esa ruta.") : Ok(lista);
    }

    // GET api/admin/paquetes/11
    [HttpGet("paquetes/{id:int}")]
    public async Task<ActionResult<PaqueteAdminDto>> Detalle(int id, CancellationToken cancellationToken)
    {
        var paquete = await paquetes.BuscarAsync(id, cancellationToken);
        return paquete is null ? Problem(statusCode: 404, detail: "No existe ese paquete.") : Ok(paquete);
    }

    // GET api/admin/paquetes?codigo=AMS000000011   (también el QR, AMS11 o 11)
    [HttpGet("paquetes")]
    public async Task<ActionResult<PaqueteAdminDto>> Buscar(string? codigo, CancellationToken cancellationToken)
    {
        if (!CodigoPaquete.EsValido(codigo))
            return Problem(statusCode: 400, detail: "Escanea el código QR o escribe el número de seguimiento.");

        var paquete = await paquetes.BuscarPorCodigoAsync(codigo!, cancellationToken);
        return paquete is null ? Problem(statusCode: 404, detail: "Ese código no es de ningún paquete.") : Ok(paquete);
    }
}
