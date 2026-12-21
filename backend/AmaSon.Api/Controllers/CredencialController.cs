using System.Security.Cryptography;
using System.Text;
using AmaSon.Api.Middleware;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Colaboradores;
using AmaSon.Aplicacion.Comun;
using AmaSon.Infraestructura.Datos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Api.Controllers;

[ApiController, Authorize, Route("api/empresa/credencial")]
public sealed class CredencialController(AmasonContext bd, ServicioEmpresa empresa) : ControllerBase
{
    private static string Huella(string clave) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(clave)));

    private IQueryable<int> Empresas() => bd.Cliente.Where(c => c.Tipo == "empresa" && c.Activo == true
        && c.IdUsuario != null && c.IdUsuarioNavigation!.Activo == true).Select(c => c.IdUsuario!.Value);

    [HttpPost, Accion("rotar_credencial", "credencial_api")]
    public async Task<IActionResult> Rotar(CancellationToken ct)
    {
        var yo = User.IdUsuario()!.Value;
        if (!await Empresas().ContainsAsync(yo, ct)) return Forbid();
        var clave = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var huella = Huella(clave);
        await bd.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO credencial_api(id_usuario,huella) VALUES ({yo},{huella}) ON DUPLICATE KEY UPDATE huella={huella}, creada=NOW()", ct);
        Response.Headers.CacheControl = "no-store";
        return Ok(new { clave });
    }

    [HttpDelete, Accion("revocar_credencial", "credencial_api")]
    public async Task<IActionResult> Revocar(CancellationToken ct)
    {
        var yo = User.IdUsuario()!.Value;
        if (!await Empresas().ContainsAsync(yo, ct)) return Forbid();
        await bd.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM credencial_api WHERE id_usuario={yo}", ct);
        return NoContent();
    }

    [AllowAnonymous, HttpGet("novedades"), Accion("consultar_novedades", "credencial_api")]
    public async Task<IActionResult> Leer([FromHeader(Name = "X-Api-Key")] string? clave, [FromQuery] DateTime? desde, CancellationToken ct)
    {
        if (clave?.Length != 64) return Unauthorized();
        var huella = Huella(clave);
        var yo = await bd.Database.SqlQuery<int>($"SELECT id_usuario AS Value FROM credencial_api WHERE huella={huella}").SingleOrDefaultAsync(ct);
        if (yo == 0 || !await Empresas().ContainsAsync(yo, ct)) return Unauthorized();
        HttpContext.Items[ClavesContexto.IdUsuario] = yo;
        Response.Headers.CacheControl = "no-store";
        return Ok(await empresa.NovedadesAsync(yo, desde, ct));
    }
}
