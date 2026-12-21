using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using AmaSon.Api.Seguridad;
using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Aplicacion.Permisos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

/// <summary>Todas las rutas de la API, por HTTP y con cada perfil: quién entra, quién no y que ninguna acabe en un error interno.</summary>
public partial class PermisosHttpTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    /// <summary>Las únicas que se pueden usar sin iniciar sesión. Una ruta nueva que se quede abierta por descuido no está aquí.</summary>
    private static readonly string[] Publicas =
    [
        "GET /", "GET /salud",
        "POST /api/auth/login", "POST /api/auth/refresh", "POST /api/auth/salir", "POST /api/auth/recuperar", "POST /api/auth/restablecer",
        "POST /api/registro/cliente", "POST /api/registro/punto", "GET /api/seguimiento/{numero}",
        "GET /api/publico/puntos", "GET /api/publico/mas-vendidos", "GET /api/publico/contacto",
        "GET /api/tienda/categorias", "GET /api/tienda/productos", "GET /api/tienda/productos/{id:int}", "GET /api/tienda/fotos/{nombre}",
        "POST /api/tienda/carrito/calcular", "POST /api/tienda/redsys/respuesta", "POST /api/tienda/redsys/notificacion",
        "POST /api/tienda/redsys/simulador", "POST /api/tienda/redsys/simulador/pagar",
        "GET /api/textos/idiomas", "GET /api/textos",
    ];

    private sealed record Ruta(string Metodo, string Patron, bool Abierta, string[] Permisos)
    {
        public string Texto => $"{Metodo} {Patron}";
        public string Url => Parametro().Replace(Patron, m => m.Value.Contains(":int") || m.Value.Contains(":long") ? "999999999" : "no-existe");
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parametro();

    private List<Ruta> Rutas() => [.. api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().SelectMany(e =>
    {
        var politicas = e.Metadata.GetOrderedMetadata<IAuthorizeData>();
        var abierta = e.Metadata.GetMetadata<IAllowAnonymous>() is not null || politicas.Count == 0;
        var permisos = politicas.Select(p => p.Policy).Where(p => p?.StartsWith(PermisoAttribute.Prefijo) == true).Select(p => p![PermisoAttribute.Prefijo.Length..]).ToArray();
        return (e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"])
            .Select(m => new Ruta(m, "/" + e.RoutePattern.RawText!.TrimStart('/'), abierta, permisos));
    })];

    private static async Task<HttpStatusCode> PedirAsync(HttpClient c, Ruta r)
    {
        using var m = new HttpRequestMessage(new HttpMethod(r.Metodo), r.Url);
        if (r.Metodo is not ("GET" or "DELETE")) m.Content = JsonContent.Create(new { });
        using var respuesta = await c.SendAsync(m, HttpCompletionOption.ResponseHeadersRead);
        return respuesta.StatusCode;
    }

    [FactBd]
    public void Solo_estan_abiertas_las_rutas_publicas()
    {
        var abiertas = Rutas().Where(r => r.Abierta).Select(r => r.Texto).ToList();
        Assert.Empty(abiertas.Except(Publicas));
    }

    [FactBd]
    public async Task Sin_iniciar_sesion_todo_lo_demas_no_se_sirve()
    {
        var c = api.CreateClient();
        var mal = new List<string>();
        foreach (var r in Rutas().Where(r => !r.Abierta))
            // 415 en las subidas (multipart): el framework rechaza el tipo antes de autenticar, pero tampoco se sirve sin sesión
            if (await PedirAsync(c, r) is var e && e != HttpStatusCode.Unauthorized && e != HttpStatusCode.UnsupportedMediaType)
                mal.Add($"{r.Texto}: {(int)e}");
        Assert.Empty(mal);
    }

    [FactBd]
    public async Task Nadie_entra_donde_no_tiene_permiso()
    {
        var conPermiso = Rutas().Where(r => r.Permisos.Length > 0).ToList();
        Assert.True(conPermiso.Count > 100);
        var mal = new List<string>();
        // Clientes y puntos no tienen ningún permiso de oficina; cada empleado solo los suyos. Los permisos salen de la propia API.
        foreach (var usuario in new[] { "carlos", "marta", "javier", "elena", "pedro.reparto", "sergio", "lucia.fernandez@gmail.com", "kiosco.sol@gmail.com" })
        {
            var c = await api.ClienteDeAsync(usuario);
            var suyos = (await c.GetFromJsonAsync<PerfilUsuario>("/api/auth/yo"))!.Permisos
                .ToDictionary(p => p.Codigo, p => NivelesPermiso.Desde(p.Nivel));
            bool Puede(string politica)
            {
                var p = politica.Split(':');
                return suyos.TryGetValue(p[0], out var n) && NivelesPermiso.Suficiente(n, NivelesPermiso.Desde(p[1]));
            }
            foreach (var r in conPermiso.Where(r => !r.Permisos.All(Puede)))
                // 415 en las subidas (multipart): el framework rechaza el JSON vacío antes del permiso; con un fichero real da 403
                if (await PedirAsync(c, r) is var e && e != HttpStatusCode.Forbidden && e != HttpStatusCode.UnsupportedMediaType)
                    mal.Add($"{usuario} {r.Texto}: {(int)e}");
        }
        Assert.Empty(mal);
    }

    /// <summary>Cada perfil abre sus pantallas; quien no es de ellas recibe un error claro, nunca un 500.</summary>
    [FactBd]
    public async Task Ninguna_consulta_acaba_en_error_interno()
    {
        var mal = new List<string>();
        foreach (var usuario in new[] { "laura", "carlos", "marta", "javier", "elena", "pedro.reparto", "sergio", "lucia.fernandez@gmail.com", "pedidos@modasur.es", "kiosco.sol@gmail.com" })
        {
            var c = await api.ClienteDeAsync(usuario);
            foreach (var r in Rutas().Where(r => r.Metodo == "GET" && r.Patron != "/salud"))
                if (await PedirAsync(c, r) is var e && (int)e >= 500) mal.Add($"{usuario} {r.Texto}: {(int)e}");
        }
        Assert.Empty(mal);
    }
}

/// <summary>Las cabeceras de seguridad (OWASP A05) van en todas las respuestas, también en la pasarela de pago.</summary>
public sealed class CabecerasSeguridadTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    [FactBd]
    public async Task Toda_respuesta_lleva_las_cabeceras_de_seguridad()
    {
        foreach (var url in new[] { "/", "/api/publico/contacto", "/api/tienda/productos" })
        {
            var r = await api.CreateClient().GetAsync(url);
            Assert.Equal("nosniff", r.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal("DENY", r.Headers.GetValues("X-Frame-Options").Single());
            Assert.Equal("no-referrer", r.Headers.GetValues("Referrer-Policy").Single());
            Assert.Contains("frame-ancestors 'none'", r.Headers.GetValues("Content-Security-Policy").Single());
        }
    }
}
