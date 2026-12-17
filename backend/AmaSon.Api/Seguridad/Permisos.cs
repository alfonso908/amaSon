using System.Security.Claims;
using AmaSon.Api.Middleware;
using AmaSon.Aplicacion.Permisos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.Extensions.Options;

namespace AmaSon.Api.Seguridad;

/// <summary>Exige el permiso de usuario_permiso con, al menos, ese nivel. Se comprueba siempre contra la base de datos.</summary>
public sealed class PermisoAttribute : AuthorizeAttribute
{
    public const string Prefijo = "permiso:";

    public PermisoAttribute(string codigo, NivelPermiso nivel = NivelPermiso.Leer) =>
        Policy = $"{Prefijo}{codigo}:{NivelesPermiso.Texto(nivel)}";
}

public sealed record RequisitoPermiso(string Codigo, NivelPermiso Nivel) : IAuthorizationRequirement;

/// <summary>Crea al vuelo la política "permiso:codigo:nivel" de cada [Permiso].</summary>
public sealed class ProveedorPoliticasPermiso(IOptions<AuthorizationOptions> opciones) : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _base = new(opciones);

    public Task<AuthorizationPolicy?> GetPolicyAsync(string nombre)
    {
        if (!nombre.StartsWith(PermisoAttribute.Prefijo, StringComparison.Ordinal))
            return _base.GetPolicyAsync(nombre);

        var partes = nombre[PermisoAttribute.Prefijo.Length..].Split(':');
        var politica = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new RequisitoPermiso(partes[0], NivelesPermiso.Desde(partes[1])))
            .Build();
        return Task.FromResult<AuthorizationPolicy?>(politica);
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _base.GetDefaultPolicyAsync();
    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _base.GetFallbackPolicyAsync();
}

public sealed class ManejadorPermiso(ServicioPermisos permisos) : AuthorizationHandler<RequisitoPermiso>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext contexto, RequisitoPermiso requisito)
    {
        if (contexto.User.IdUsuario() is { } id && await permisos.TieneAsync(id, requisito.Codigo, requisito.Nivel))
            contexto.Succeed(requisito);
    }
}

/// <summary>Responde 401 y 403 con un mensaje en español, igual que el resto de errores.</summary>
public sealed class ResultadoAutorizacion : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _base = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext contexto, AuthorizationPolicy politica, PolicyAuthorizationResult resultado)
    {
        if (resultado.Challenged)
            await Respuestas.ErrorAsync(contexto, 401, "Tienes que iniciar sesión.");
        else if (resultado.Forbidden)
            await Respuestas.ErrorAsync(contexto, 403, "No tienes permiso para hacer esto.");
        else
            await _base.HandleAsync(next, contexto, politica, resultado);
    }
}

public static class UsuarioActual
{
    public static int? IdUsuario(this ClaimsPrincipal usuario) =>
        int.TryParse(usuario.FindFirstValue("sub"), out var id) ? id : null;
}
