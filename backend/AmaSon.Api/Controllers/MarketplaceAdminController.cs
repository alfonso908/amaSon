using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Marketplace;
using AmaSon.Aplicacion.Permisos;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

/// <summary>
/// El marketplace entero por API, para amaSón (docs/api-marketplace.md). Las empresas y sus altas van con el permiso de empresas;
/// los productos, con el de productos; las ventas, con el de pedidos.
/// </summary>
[ApiController]
[Route("api/admin/marketplace")]
public sealed class MarketplaceAdminController(ServicioMarketplace marketplace, ServicioVendedores vendedores, ServicioProductosVendedor productos) : ControllerBase
{
    private int Yo => User.IdUsuario()!.Value;

    [HttpGet]
    [Permiso("empresas")]
    public Task<ResumenMarketplace> Resumen(CancellationToken ct) => marketplace.ResumenAsync(ct);

    [HttpGet("productos")]
    [Permiso("productos")]
    public Task<PaginaDe<ProductoMarketplace>> Productos([FromQuery] FiltroMarketplace f, CancellationToken ct) => marketplace.ProductosAsync(f, ct);

    [HttpGet("ventas")]
    [Permiso("pedidos")]
    public Task<PaginaDe<VentaMarketplace>> Ventas([FromQuery] FiltroMarketplace f, CancellationToken ct) => marketplace.VentasAsync(f, ct);

    // Empresas vendedoras: solicitudes, altas y suspensiones -------------------

    [HttpGet("vendedores")]
    [Permiso("empresas")]
    public Task<List<VendedorFicha>> Vendedores([FromQuery] string? estado, CancellationToken ct) => vendedores.ListarAsync(estado, ct);

    [HttpPost("vendedores/{vendedor:int}/aprobar")]
    [Accion("aprobar_vendedor", "vendedor")]
    [Permiso("empresas", NivelPermiso.Editar)]
    public async Task<IActionResult> Aprobar(int vendedor, CancellationToken ct)
    {
        await vendedores.AprobarAsync(vendedor, Yo, ct);
        return NoContent();
    }

    [HttpPost("vendedores/{vendedor:int}/rechazar")]
    [Accion("rechazar_vendedor", "vendedor")]
    [Permiso("empresas", NivelPermiso.Editar)]
    public async Task<IActionResult> Rechazar(int vendedor, PeticionRechazo p, CancellationToken ct)
    {
        await vendedores.RechazarAsync(vendedor, p, Yo, ct);
        return NoContent();
    }

    [HttpPut("vendedores/{vendedor:int}/activo")]
    [Accion("activar_vendedor", "vendedor")]
    [Permiso("empresas", NivelPermiso.Editar)]
    public async Task<IActionResult> ActivarVendedor(int vendedor, PeticionActivo p, CancellationToken ct)
    {
        await marketplace.ActivarVendedorAsync(vendedor, p.Activo, ct);
        return NoContent();
    }

    // Lo mismo que hace cada empresa con sus productos, en su nombre -------------

    [HttpGet("vendedores/{vendedor:int}/productos")]
    [Permiso("productos")]
    public Task<List<ProductoVendedor>> DeVendedor(int vendedor, CancellationToken ct) => productos.ListarAsync(Yo, ct, vendedor);

    [HttpGet("vendedores/{vendedor:int}/productos/{id:int}")]
    [Permiso("productos")]
    public Task<ProductoVendedor> Producto(int vendedor, int id, CancellationToken ct) => productos.UnoAsync(Yo, id, ct, vendedor);

    [HttpPost("vendedores/{vendedor:int}/productos")]
    [Accion("publicar_producto", "producto")]
    [Permiso("productos", NivelPermiso.Editar)]
    public async Task<IActionResult> Crear(int vendedor, DatosProductoVendedor d, CancellationToken ct) =>
        StatusCode(201, new Creado(await productos.CrearAsync(Yo, d, ct, vendedor)));

    [HttpPut("vendedores/{vendedor:int}/productos/{id:int}")]
    [Accion("modificar_producto", "producto")]
    [Permiso("productos", NivelPermiso.Editar)]
    public async Task<IActionResult> Modificar(int vendedor, int id, DatosProductoVendedor d, CancellationToken ct)
    {
        await productos.ModificarAsync(Yo, id, d, ct, vendedor);
        return NoContent();
    }

    [HttpPatch("vendedores/{vendedor:int}/productos/{id:int}")]
    [Accion("modificar_producto", "producto")]
    [Permiso("productos", NivelPermiso.Editar)]
    public async Task<IActionResult> Cambiar(int vendedor, int id, DatosProductoVendedor d, CancellationToken ct)
    {
        await productos.CambiarAsync(Yo, id, d, ct, vendedor);
        return NoContent();
    }

    [HttpPut("vendedores/{vendedor:int}/productos/{id:int}/activo")]
    [Accion("activar_producto", "producto")]
    [Permiso("productos", NivelPermiso.Editar)]
    public async Task<IActionResult> Activar(int vendedor, int id, PeticionActivo p, CancellationToken ct)
    {
        await productos.ActivarAsync(Yo, id, p.Activo, ct, vendedor);
        return NoContent();
    }

    [HttpPost("vendedores/{vendedor:int}/productos/{id:int}/fotos")]
    [Accion("subir_foto", "producto")]
    [Permiso("productos", NivelPermiso.Editar)]
    [RequestSizeLimit(ServicioProductosVendedor.TamanoMaximoFoto + 64 * 1024)]
    public async Task<FotoVendedor> SubirFoto(int vendedor, int id, IFormFile? fichero, [FromQuery] string? vista, CancellationToken ct)
    {
        if (fichero is null) throw new ExcepcionNegocio(400, "Elige una foto de hasta 5 MB.");
        await using var contenido = fichero.OpenReadStream();
        return await productos.SubirFotoAsync(Yo, id, fichero.FileName, fichero.Length, contenido, ct, vista, vendedor);
    }

    [HttpDelete("vendedores/{vendedor:int}/productos/{id:int}/fotos/{idFoto:int}")]
    [Accion("borrar_foto", "producto")]
    [Permiso("productos", NivelPermiso.Editar)]
    public async Task<IActionResult> BorrarFoto(int vendedor, int id, int idFoto, CancellationToken ct)
    {
        await productos.BorrarFotoAsync(Yo, id, idFoto, ct, vendedor);
        return NoContent();
    }

    [HttpGet("vendedores/{vendedor:int}/ventas")]
    [Permiso("pedidos")]
    public Task<PaginaDe<VentaMarketplace>> VentasDe(int vendedor, [FromQuery] FiltroMarketplace f, CancellationToken ct) =>
        marketplace.VentasAsync(f with { Vendedor = vendedor }, ct);
}
