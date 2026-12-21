using System.Net;
using System.Net.Http.Json;
using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Publico;
using AmaSon.Aplicacion.Registro;
using AmaSon.Aplicacion.Seguimiento;
using AmaSon.Infraestructura.Datos;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

public class ValidacionesTests
{
    [Theory]
    [InlineData("12345678Z", true)]
    [InlineData("12345678z", true)]
    [InlineData("12345678A", false)]   // letra de control incorrecta
    [InlineData("X1234567L", true)]    // NIE
    [InlineData("X1234567A", false)]
    [InlineData("1234567Z", false)]
    public void Dni_y_nie_comprueban_la_letra(string valor, bool esperado) => Assert.Equal(esperado, Validaciones.EsDniONie(valor));

    [Theory]
    [InlineData("B28000016", true)]
    [InlineData("I28000016", false)]
    [InlineData("B2800001", false)]
    public void Cif(string valor, bool esperado) => Assert.Equal(esperado, Validaciones.EsCif(valor));

    [Fact]
    public void Distancia_entre_la_puerta_del_sol_y_la_plaza_mayor()
    {
        var km = Geo.DistanciaKm(40.4168, -3.7038, 40.4155, -3.7074);
        Assert.InRange(km, 0.30, 0.36);
    }
}

public class PublicoTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    [FactBd]
    public async Task El_cliente_corrige_sus_datos_y_su_direccion_principal()
    {
        using var ambito = api.Services.CreateScope();
        var s = ambito.ServiceProvider;
        var bd = s.GetRequiredService<AmasonContext>();
        await using var transaccion = await bd.Database.BeginTransactionAsync();
        var misDatos = s.GetRequiredService<ServicioMisDatos>();
        const int Lucia = 11;

        var antes = await misDatos.LeerAsync(Lucia);
        Assert.Equal("particular", antes.Tipo);
        Assert.Equal("12345678Z", antes.NifCif);
        var sinApellidos = await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
            misDatos.GuardarAsync(Lucia, new PeticionMisDatos("Lucía", " ", null, "Calle Larios 3", "Málaga", "29005")));
        Assert.Equal(400, sinApellidos.Estado);
        await Assert.ThrowsAsync<ExcepcionNegocio>(() =>
            misDatos.GuardarAsync(Lucia, new PeticionMisDatos("Lucía", "Fernández Gil", null, "Calle Larios 3", "Málaga", "999")));
        await Assert.ThrowsAsync<ExcepcionNegocio>(() => misDatos.LeerAsync(3));   // Carlos es trabajador, no cliente

        await misDatos.GuardarAsync(Lucia, new PeticionMisDatos("Lucía", "Fernández Gil", "600 999 888", "Calle Larios 3", "Málaga", "29005"));
        bd.ChangeTracker.Clear();
        var cliente = await bd.Cliente.AsNoTracking().Include(c => c.DireccionNavigation).Include(c => c.IdUsuarioNavigation).SingleAsync(c => c.IdUsuario == Lucia);
        Assert.Equal("Lucía Fernández Gil", cliente.Nombre);
        Assert.Equal("Calle Larios 3", cliente.Direccion);
        Assert.Equal("29005", cliente.CodigoPostal);
        Assert.Equal("600 999 888", cliente.IdUsuarioNavigation!.Telefono);
        Assert.Contains(cliente.DireccionNavigation, d => d.Principal && d.Direccion1 == "Calle Larios 3" && d.Ciudad == "Málaga");
    }

    [FactBd]
    public async Task Mis_datos_solo_con_sesion_y_solo_los_de_un_cliente()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/cuenta/datos")).StatusCode);
        var carlos = await api.ClienteDeAsync("carlos");
        Assert.Equal(HttpStatusCode.NotFound, (await carlos.GetAsync("/api/cuenta/datos")).StatusCode);
        var david = await api.ClienteDeAsync("david.romero@hotmail.com");
        var datos = await david.GetFromJsonAsync<MisDatos>("/api/cuenta/datos");
        Assert.Equal("23456789D", datos!.NifCif);
    }

    [FactBd]
    public async Task Sin_sesion_solo_se_ve_la_ciudad()
    {
        var vista = await api.CreateClient().GetFromJsonAsync<SeguimientoVista>("/api/seguimiento/ams000000002");

        Assert.Equal("publico", vista!.Acceso);
        Assert.Equal("Madrid", vista.CiudadActual);
        Assert.Null(vista.CodigoRecogida);
        Assert.Null(vista.Latitud);
        Assert.Null(vista.DireccionDestino);
        Assert.All(vista.Eventos, e => Assert.Null(e.Latitud));
    }

    [FactBd]
    public async Task El_cliente_ve_la_ubicacion_exacta_y_su_codigo()
    {
        var david = await api.ClienteDeAsync("david.romero@hotmail.com");

        var vista = await david.GetFromJsonAsync<SeguimientoVista>("/api/seguimiento/AMS000000002");

        Assert.Equal("cliente", vista!.Acceso);
        Assert.Equal("3157", vista.CodigoRecogida);
        Assert.NotNull(vista.Latitud);   // posición de la furgoneta de la ruta en curso
    }

    [FactBd]
    public async Task La_empresa_colaboradora_ve_su_paquete_sin_el_codigo()
    {
        var modaSur = await api.ClienteDeAsync("pedidos@modasur.es");

        var suyo = await modaSur.GetFromJsonAsync<SeguimientoVista>("/api/seguimiento/AMS000000007");
        var ajeno = await modaSur.GetFromJsonAsync<SeguimientoVista>("/api/seguimiento/AMS000000002");

        Assert.Equal("empresa", suyo!.Acceso);
        Assert.Null(suyo.CodigoRecogida);
        Assert.NotNull(suyo.Latitud);
        Assert.Equal("publico", ajeno!.Acceso);
    }

    [FactBd]
    public async Task Un_numero_que_no_existe_da_404_con_mensaje()
    {
        var respuesta = await api.CreateClient().GetAsync("/api/seguimiento/AMS999999999");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.StartsWith("No encontramos", (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }

    [FactBd]
    public async Task Los_puntos_se_ordenan_por_cercania_y_solo_salen_los_aprobados()
    {
        var puntos = await api.CreateClient().GetFromJsonAsync<List<PuntoRecogida>>("/api/publico/puntos?lat=40.4155&lng=-3.7074");

        Assert.Equal("Estanco La Plaza", puntos![0].Nombre);
        Assert.DoesNotContain(puntos, p => p.Nombre is "Bazar Luna" or "Tienda Mar");   // pendiente y rechazado
    }

    [FactBd]
    public async Task Un_particular_se_registra_y_entra()
    {
        var numero = Random.Shared.Next(10_000_000, 99_999_999);
        var dni = $"{numero}{"TRWAGMYFPDXBNJZSQVHLCKE"[numero % 23]}";
        var email = $"prueba.{Guid.NewGuid():N}@example.com";
        var cliente = api.CreateClient();

        var mal = await cliente.PostAsJsonAsync("/api/registro/cliente", new PeticionRegistroCliente(
            "particular", "Prueba", "Automática", "12345678A", email, "Prueba2026", null, "Calle Falsa 1", "Madrid", "28001", null, true));
        var sinPrivacidad = await cliente.PostAsJsonAsync("/api/registro/cliente", new PeticionRegistroCliente(
            "particular", "Prueba", "Automática", dni, email, "Prueba2026", null, "Calle Falsa 1", "Madrid", "28001", null));
        var bien = await cliente.PostAsJsonAsync("/api/registro/cliente", new PeticionRegistroCliente(
            "particular", "Prueba", "Automática", dni, email, "Prueba2026", null, "Calle Falsa 1", "Madrid", "28001", null, true));
        var repetido = await cliente.PostAsJsonAsync("/api/registro/cliente", new PeticionRegistroCliente(
            "particular", "Otra", "Persona", dni, email.ToUpperInvariant(), "Prueba2026", null, "Calle Falsa 1", "Madrid", "28001", null, true));
        var login = await cliente.PostAsJsonAsync("/api/auth/login", new PeticionLogin(email, "Prueba2026"));

        Assert.Equal(HttpStatusCode.BadRequest, mal.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, sinPrivacidad.StatusCode);
        Assert.Equal(HttpStatusCode.Created, bien.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
        var sesion = await login.Content.ReadFromJsonAsync<RespuestaSesion>();
        Assert.Equal("cliente", sesion!.Perfil.Rol);
        Assert.NotNull(sesion.Perfil.IdCliente);
    }
}
