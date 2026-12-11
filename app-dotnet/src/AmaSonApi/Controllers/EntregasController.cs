using AmaSon.Shared.Dtos;
using AmaSonApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSonApi.Controllers;

[ApiController]
[Route("api/entregas")]
[Authorize]
public class EntregasController : ControllerBase
{
    private readonly RepartoFake _reparto;

    public EntregasController(RepartoFake reparto)
    {
        _reparto = reparto;
    }

    // POST api/entregas
    // Confirma la entrega del pedido actual. Cliente: QR del paquete + DNI.
    // Punto de recogida: QR del paquete + QR del punto.
    [HttpPost]
    public ActionResult<EntregaHechaDto> Confirmar(ConfirmarEntregaRequest peticion)
    {
        var error = _reparto.Confirmar(peticion);
        if (error != null) return Problem(statusCode: 400, detail: error);
        return _reparto.Entregas()[^1];
    }
}
