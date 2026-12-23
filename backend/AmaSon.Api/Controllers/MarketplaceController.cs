using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Marketplace;
using AmaSon.Aplicacion.Permisos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

/// <summary>Panel de la empresa vendedora. El servicio comprueba que está aprobada y que cada producto es suyo.</summary>
[ApiController]
[Route("api/vendedor")]
[Authorize]
public sealed class VendedorController(ServicioVendedores vendedores, ServicioProductosVendedor productos) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet("solicitud")]
    public Task<MiSolicitudVenta> Solicitud(CancellationToken ct) => vendedores.MiaAsync(Yo, ct);

    [HttpPost("solicitud")]
    [Accion("solicitar_venta", "vendedor")]
    public async Task<IActionResult> Solicitar(PeticionVenta p, CancellationToken ct)
    {
        await vendedores.SolicitarAsync(Yo, p, ct);
        return NoContent();
    }

    [HttpGet("productos")]
    public Task<List<ProductoVendedor>> Productos(CancellationToken ct) => productos.ListarAsync(Yo, ct);

    [HttpGet("productos/{id:int}")]
    public Task<ProductoVendedor> Producto(int id, CancellationToken ct) => productos.UnoAsync(Yo, id, ct);

    [HttpPost("productos")]
    [Accion("publicar_producto", "producto")]
    public async Task<IActionResult> Crear(DatosProductoVendedor d, CancellationToken ct) =>
        StatusCode(201, new { id = await productos.CrearAsync(Yo, d, ct) });

    [HttpPut("productos/{id:int}")]
    [Accion("modificar_producto", "producto")]
    public async Task<IActionResult> Modificar(int id, DatosProductoVendedor d, CancellationToken ct)
    {
        await productos.ModificarAsync(Yo, id, d, ct);
        return NoContent();
    }

    /// <summary>Solo lo que cambia: el precio, el stock…</summary>
    [HttpPatch("productos/{id:int}")]
    [Accion("modificar_producto", "producto")]
    public async Task<IActionResult> Cambiar(int id, DatosProductoVendedor d, CancellationToken ct)
    {
        await productos.CambiarAsync(Yo, id, d, ct);
        return NoContent();
    }

    [HttpPut("productos/{id:int}/activo")]
    [Accion("activar_producto", "producto")]
    public async Task<IActionResult> Activar(int id, AmaSon.Aplicacion.Administracion.PeticionActivo p, CancellationToken ct)
    {
        await productos.ActivarAsync(Yo, id, p.Activo, ct);
        return NoContent();
    }

    [HttpPost("productos/{id:int}/fotos")]
    [Accion("subir_foto", "producto")]
    [RequestSizeLimit(ServicioProductosVendedor.TamanoMaximoFoto + 64 * 1024)]
    public async Task<FotoVendedor> SubirFoto(int id, IFormFile? fichero, [FromQuery] string? vista, CancellationToken ct)
    {
        if (fichero is null) throw new ExcepcionNegocio(400, "Elige una foto de hasta 5 MB.");
        await using var contenido = fichero.OpenReadStream();
        return await productos.SubirFotoAsync(Yo, id, fichero.FileName, fichero.Length, contenido, ct, vista);
    }

    [HttpDelete("productos/{id:int}/fotos/{idFoto:int}")]
    [Accion("borrar_foto", "producto")]
    public async Task<IActionResult> BorrarFoto(int id, int idFoto, CancellationToken ct)
    {
        await productos.BorrarFotoAsync(Yo, id, idFoto, ct);
        return NoContent();
    }

    [HttpGet("pedidos")]
    public Task<List<LineaPedidoVendedor>> Pedidos(CancellationToken ct) => productos.PedidosAsync(Yo, ct);

    /// <summary>Pedidos nuevos y pasos de sus envíos desde una fecha, para el programa de la empresa (docs/api-empresas.md).</summary>
    [HttpGet("novedades")]
    public Task<AmaSon.Aplicacion.Colaboradores.Novedades> Novedades([FromQuery] DateTime? desde, CancellationToken ct) =>
        productos.NovedadesAsync(Yo, desde, ct);

    /// <summary>Foto de un producto, para la tienda. Nunca cambia (cada una tiene su nombre), así que el navegador la guarda.</summary>
    [HttpGet("/api/tienda/fotos/{nombre}")]
    [AllowAnonymous]
    [SinCajaNegra]
    public async Task<IActionResult> Foto(string nombre, CancellationToken ct)
    {
        var (contenido, tipo) = await productos.FotoAsync(nombre, ct);
        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(contenido, tipo);
    }
}

/// <summary>Solicitudes para vender en la tienda, desde la oficina (permiso de empresas).</summary>
[ApiController]
[Route("api/admin/vendedores")]
public sealed class VendedoresController(ServicioVendedores vendedores) : ControllerBase
{
    [HttpGet]
    [Permiso("empresas", NivelPermiso.Leer)]
    public Task<List<VendedorFicha>> Listar([FromQuery] string? estado, CancellationToken ct) => vendedores.ListarAsync(estado, ct);

    [HttpPost("{id:int}/aprobar")]
    [Accion("aprobar_vendedor", "vendedor")]
    [Permiso("empresas", NivelPermiso.Editar)]
    public async Task<IActionResult> Aprobar(int id, CancellationToken ct)
    {
        await vendedores.AprobarAsync(id, User.IdUsuario()!.Value, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/rechazar")]
    [Accion("rechazar_vendedor", "vendedor")]
    [Permiso("empresas", NivelPermiso.Editar)]
    public async Task<IActionResult> Rechazar(int id, PeticionRechazo p, CancellationToken ct)
    {
        await vendedores.RechazarAsync(id, p, User.IdUsuario()!.Value, ct);
        return NoContent();
    }
}
