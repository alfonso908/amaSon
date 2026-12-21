using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AmaSon.Aplicacion.Colaboradores;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Tests;

public class ExposicionTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    [FactBd]
    public async Task Flota_valida_matricula_tipo_vinculos_y_bajas()
    {
        const string bases = "/api/logistica/almacenes", coches = "/api/logistica/vehiculos";
        var admin = await api.ClienteDeAsync("laura");
        Assert.Equal(HttpStatusCode.Forbidden, (await (await api.ClienteDeAsync("sergio")).GetAsync(bases)).StatusCode);
        var nombre = Guid.NewGuid().ToString("N");
        var a = new { nombre, direccion = "Calle Sol", ciudad = "Madrid", codigoPostal = "28001" };
        var id = await (await admin.PostAsJsonAsync(bases, a)).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<int>();
        var v = new { matricula = nombre[..8], tipo = "camion", capacidadKg = 200, idAlmacen = id, baja = false };
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(coches, v with { tipo = "tren" })).StatusCode);
        var vehiculo = await (await admin.PostAsJsonAsync(coches, v)).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<int>();
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(coches, v)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"{bases}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"{coches}/1")).StatusCode);
        (await admin.PutAsJsonAsync($"{coches}/{vehiculo}", v with { baja = true })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"{bases}/{id}", a with { ciudad = "Toledo" })).EnsureSuccessStatusCode();
        (await admin.DeleteAsync($"{coches}/{vehiculo}")).EnsureSuccessStatusCode();
        (await admin.DeleteAsync($"{bases}/{id}")).EnsureSuccessStatusCode();
    }

    [FactBd]
    public async Task Servicios_independientes_con_contadores()
    {
        var admin = await api.ClienteDeAsync("laura");
        const string url = "/api/logistica/puntos";
        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync(url + "/16")).StatusCode);
        var antes = (await admin.GetFromJsonAsync<List<PuntoAlta>>(url))!;
        await using var bd = api.Bd();
        foreach (var id in new[] {16,17})
        {
            var anterior = await bd.Database.SqlQuery<int>($"SELECT ultimo_servicio AS Value FROM punto_colaborador WHERE id_usuario={id}").SingleAsync();
            var ruta = $"{url}/{id}/servicios";
            var codigo = await (await admin.PostAsJsonAsync(ruta, new { nombre = "Recogida" })).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<int>();
            Assert.Equal(anterior + 1, codigo);
            (await admin.PutAsJsonAsync($"{ruta}/{codigo}", new { nombre = "Entrega" })).EnsureSuccessStatusCode();
            var punto = (await admin.GetFromJsonAsync<List<PuntoAlta>>(url))!.Single(p => p.Id == id);
            Assert.Equal(antes.Single(p => p.Id == id).Servicios.Count + 1, punto.Servicios.Count);
            Assert.Contains(punto.Servicios, s => s.Codigo == codigo && s.Nombre == "Entrega");
            (await admin.DeleteAsync($"{ruta}/{codigo}")).EnsureSuccessStatusCode();
        }
    }

    [FactBd]
    public async Task Csv_completo_filtrado_y_protegido()
    {
        var admin = await api.ClienteDeAsync("laura");
        var usuario = await api.ClienteDeAsync("sergio");
        const string url = "/api/caja-negra/csv?idUsuario=2&accion=iniciar_sesion&resultado=correcto&tamano=1";
        Assert.Equal(HttpStatusCode.Forbidden, (await usuario.GetAsync(url)).StatusCode);
        await api.ClienteDeAsync("laura");
        var csv = await admin.GetStringAsync(url);
        var filas = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1).ToList();
        Assert.True(filas.Count >= 2);
        Assert.All(filas, fila => { Assert.Contains(";2;", fila); Assert.Contains("iniciar_sesion", fila); Assert.Contains("correcto", fila); });
    }

    [FactBd]
    public async Task Solo_empresa_rota_y_revoca_su_clave()
    {
        const string ruta = "/api/empresa/credencial";
        var cliente = await api.ClienteDeAsync("lucia.fernandez@gmail.com");
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PostAsync(ruta, null)).StatusCode);
        var empresa = await api.ClienteDeAsync("pedidos@modasur.es");
        var externo = api.CreateClient();
        var alta = (await empresa.PostAsync(ruta, null)).EnsureSuccessStatusCode();
        externo.DefaultRequestHeaders.Add("X-Api-Key", (await alta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("clave").GetString());
        (await externo.GetAsync(ruta + "/novedades")).EnsureSuccessStatusCode();
        (await empresa.DeleteAsync(ruta)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await externo.GetAsync(ruta + "/novedades")).StatusCode);
    }
}
