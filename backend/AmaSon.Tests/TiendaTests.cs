using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Registro;
using AmaSon.Aplicacion.Seguimiento;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MySqlConnector;

namespace AmaSon.Tests;

public class ArchivoEnvTests
{
    [Fact]
    public void Con_los_datos_vacios_no_hay_conexion() =>
        Assert.Null(ArchivoEnv.CadenaConexion(["MYSQL_USER=otro", "BD_SERVIDOR=", "BD_PUERTO=3306", "BD_NOMBRE=", "BD_USUARIO=", "BD_PASSWORD="]));

    [Fact]
    public void La_password_puede_llevar_simbolos()
    {
        var cadena = ArchivoEnv.CadenaConexion(
            ["# comentario", "BD_SERVIDOR=bd.ejemplo", "BD_PUERTO=3307", "BD_NOMBRE=amason", "BD_USUARIO=app", "BD_PASSWORD='a;b=c #1'"]);

        var c = new MySqlConnectionStringBuilder(cadena!);
        Assert.Equal(("bd.ejemplo", 3307u, "amason", "app", "a;b=c #1"), (c.Server, c.Port, c.Database, c.UserID, c.Password));
    }

    [Fact]
    public void Si_falta_un_dato_dice_cual()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            ArchivoEnv.CadenaConexion(["BD_SERVIDOR=bd.ejemplo", "BD_NOMBRE=amason", "BD_USUARIO=app"]));
        Assert.Contains("BD_PASSWORD", ex.Message);
    }
}

/// <summary>La API entera con una base de datos en memoria: no tiene los triggers de MySQL, pero no necesita Docker.</summary>
public sealed class ApiEnMemoria : WebApplicationFactory<Program>
{
    public const int UsuarioCliente = 11, UsuarioEmpleado = 3, UsuarioPunto = 16, UsuarioPuntoPendiente = 19;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var nombre = Guid.NewGuid().ToString();
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Clave"] = "clave-solo-para-las-pruebas-automaticas-0123456789",
            ["Simulador:EnSegundoPlano"] = "false",
            ["Correo:RevisarImap"] = "false",
            ["Adjuntos:Carpeta"] = Path.Combine(Path.GetTempPath(), "amason-pruebas")
        }));
        builder.ConfigureTestServices(s =>
        {
            s.RemoveAll<DbContextOptions<AmasonContext>>();
            s.RemoveAll<IDbContextOptionsConfiguration<AmasonContext>>();
            s.AddDbContext<AmasonContext>(o => o.UseInMemoryDatabase(nombre));
        });
    }

    public AmasonContext Bd() => Services.CreateScope().ServiceProvider.GetRequiredService<AmasonContext>();

    public HttpClient ClienteDe(int idUsuario)
    {
        var cliente = CreateClient();
        var token = Services.GetRequiredService<ServicioTokens>().CrearAcceso(idUsuario, "Prueba", "cliente");
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return cliente;
    }

    public ApiEnMemoria Sembrar()
    {
        using var bd = Bd();
        bd.Database.EnsureCreated();
        bd.Rol.AddRange(new Rol { IdRol = 8, Nombre = "cliente" }, new Rol { IdRol = 3, Nombre = "ventas" }, new Rol { IdRol = 10, Nombre = "punto_colaborador" });
        foreach (var (id, rol) in new[] { (UsuarioCliente, 8), (UsuarioEmpleado, 3), (UsuarioPunto, 10), (UsuarioPuntoPendiente, 10) })
            bd.Usuario.Add(new Usuario { IdUsuario = id, Nombre = "Usuario", PasswordHash = "x", IdRol = rol, Activo = true });
        bd.Cliente.Add(new Cliente
        {
            IdCliente = 1, IdUsuario = UsuarioCliente, Tipo = "particular", Nombre = "Lucía Fernández Gil", NifCif = "12345678Z",
            Email = "lucia@example.com", Telefono = "600111222", ModalidadPago = "inmediato", Activo = true
        });
        bd.Direccion.Add(new Direccion { IdCliente = 1, Direccion1 = "Calle de Alcalá 120", Ciudad = "Madrid", CodigoPostal = "28009", Principal = true });
        foreach (var (id, estado) in new[] { (UsuarioPunto, "aprobada"), (UsuarioPuntoPendiente, "pendiente") })
            bd.PuntoColaborador.Add(new PuntoColaborador
            {
                IdUsuario = id, NombreComercial = "Punto", Cif = $"B280000{id}", Direccion = "Puerta del Sol 7", Ciudad = "Madrid",
                CodigoPostal = "28013", Estado = estado, Activo = true
            });
        bd.Empresa.AddRange(
            new Empresa { IdEmpresa = 1, Nombre = "amaSón", Cif = "B28000001", Tipo = "propia", Activa = true },
            new Empresa { IdEmpresa = 2, Nombre = "Moda Sur", Cif = "B41000004", Tipo = "colaboradora", Activa = true });
        bd.Producto.AddRange(
            new Producto { IdProducto = 1, IdEmpresa = 1, Sku = "A", Nombre = "Caja", Precio = 1.50m, IvaPorcentaje = 21, Stock = 500, PesoKg = 0.20m, Activo = true },
            new Producto { IdProducto = 5, IdEmpresa = 1, Sku = "B", Nombre = "Báscula", Precio = 24.90m, IvaPorcentaje = 10, Stock = 25, PesoKg = 1.50m, Activo = true },
            new Producto { IdProducto = 6, IdEmpresa = 1, Sku = "C", Nombre = "Etiquetas", Precio = 12m, IvaPorcentaje = 21, Stock = 0, PesoKg = 0.60m, Activo = true },
            new Producto { IdProducto = 7, IdEmpresa = 1, Sku = "D", Nombre = "Retirado", Precio = 9m, IvaPorcentaje = 21, Stock = 9, PesoKg = 1m, Activo = false },
            new Producto { IdProducto = 8, IdEmpresa = 2, Sku = "E", Nombre = "Ajeno", IvaPorcentaje = 21, PesoKg = 1m, Activo = true });
        bd.Tarifa.AddRange(
            new Tarifa { IdTarifa = 1, TipoEnvio = "carta", Tamano = "S", PesoMaxKg = 5m, Precio = 1.5m, Activa = true },
            new Tarifa { IdTarifa = 3, TipoEnvio = "paquete", Tamano = "S", PesoMaxKg = 2m, Precio = 4.5m, Activa = true },
            new Tarifa { IdTarifa = 4, TipoEnvio = "paquete", Tamano = "M", PesoMaxKg = 5m, Precio = 6.5m, Activa = true },
            new Tarifa { IdTarifa = 6, TipoEnvio = "paquete", Tamano = "XL", PesoMaxKg = 30m, Precio = 15.9m, Activa = true });
        bd.Configuracion.AddRange(
            new Configuracion { Clave = "coste_envio_domicilio", Valor = "4.95" }, new Configuracion { Clave = "coste_envio_punto", Valor = "2.95" },
            new Configuracion { Clave = "iva_general", Valor = "21" }, new Configuracion { Clave = "dias_entrega", Valor = "3" });
        bd.SaveChanges();
        return this;
    }
}

public sealed class TiendaTests : IDisposable
{
    private readonly ApiEnMemoria api = new ApiEnMemoria().Sembrar();

    private static PeticionPedido Pedido(params LineaPedida[] lineas) => new(
        [.. lineas], "domicilio", null, "Lucía Fernández Gil", "600111222", "Calle de Alcalá 120", "Madrid", "28009", "tarjeta", null);

    public void Dispose() => api.Dispose();

    [Fact]
    public async Task El_pedido_entra_en_el_sistema_y_genera_su_paquete()
    {
        var respuesta = await api.ClienteDe(ApiEnMemoria.UsuarioCliente).PostAsJsonAsync("/api/tienda/pedidos",
            Pedido(new LineaPedida(1, 2), new LineaPedida(5, 2)));

        Assert.True(respuesta.StatusCode == HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        var creado = await respuesta.Content.ReadFromJsonAsync<PedidoCreado>();
        using var bd = api.Bd();
        var p = await bd.Pedido.Include(x => x.LineaPedido).Include(x => x.Paquete).Include(x => x.Pago).SingleAsync();
        Assert.Equal((1, "compra", "web", "pendiente", "tarjeta"), (p.IdCliente, p.Tipo, p.Canal, p.Estado, p.FormaPago));
        // 3,00 al 21 % + 49,80 al 10 % + envío 4,95 al 21 % = 0,63 + 4,98 + 1,0395
        Assert.Equal((52.80m, 4.95m, 6.65m, 64.40m), (p.Subtotal, p.CosteEnvio, p.Impuestos, p.Total));
        Assert.Equal(2, p.LineaPedido.Count);

        var paquete = Assert.Single(p.Paquete);
        Assert.Equal(creado!.NumeroSeguimiento, paquete.NumeroSeguimiento);
        Assert.Matches("^AMS[0-9]{9}$", paquete.NumeroSeguimiento);
        Assert.Matches("^[0-9]{4}$", paquete.CodigoRecogida);
        Assert.Equal((1, 4, 3.40m, "en_preparacion"), (paquete.IdEmpresa, paquete.IdTarifa, paquete.PesoKg, paquete.Estado));
        Assert.Equal(("Calle de Alcalá 120, Madrid", "28009", "12345678Z"), (paquete.DireccionDestino, paquete.CpDestino, paquete.DniDestinatario));

        var pago = Assert.Single(p.Pago);
        Assert.Equal((64.40m, "pendiente"), (pago.Importe, pago.Estado));
    }

    [Fact]
    public async Task En_un_punto_de_recogida_cambia_el_envio_y_el_destino()
    {
        var cliente = api.ClienteDe(ApiEnMemoria.UsuarioCliente);
        var base_ = Pedido(new LineaPedida(1, 1)) with { TipoEntrega = "punto_recogida", Direccion = null, Ciudad = null, CodigoPostal = null };

        var pendiente = await cliente.PostAsJsonAsync("/api/tienda/pedidos", base_ with { IdPunto = ApiEnMemoria.UsuarioPuntoPendiente });
        var bien = await cliente.PostAsJsonAsync("/api/tienda/pedidos", base_ with { IdPunto = ApiEnMemoria.UsuarioPunto });

        Assert.Equal(HttpStatusCode.BadRequest, pendiente.StatusCode);
        Assert.Equal(HttpStatusCode.Created, bien.StatusCode);
        using var bd = api.Bd();
        var p = await bd.Pedido.Include(x => x.Paquete).SingleAsync();
        Assert.Equal(2.95m, p.CosteEnvio);
        Assert.Equal((ApiEnMemoria.UsuarioPunto, "Puerta del Sol 7, Madrid"), (p.Paquete.Single().IdPunto!.Value, p.Paquete.Single().DireccionDestino));
    }

    [Theory]
    [InlineData(6, 1, 409, "agotado")]
    [InlineData(5, 26, 409, "solo quedan 25")]
    [InlineData(7, 1, 409, "ya no está a la venta")]
    [InlineData(8, 1, 409, "ya no está a la venta")]   // de otra empresa
    [InlineData(1, 0, 400, "cantidad")]
    [InlineData(1, -3, 400, "cantidad")]
    [InlineData(1, 151, 409, "máximo por paquete es 30 kg")]
    public async Task Un_pedido_que_no_se_puede_servir_no_guarda_nada(int producto, int cantidad, int estado, string mensaje)
    {
        var respuesta = await api.ClienteDe(ApiEnMemoria.UsuarioCliente).PostAsJsonAsync("/api/tienda/pedidos", Pedido(new LineaPedida(producto, cantidad)));

        Assert.Equal(estado, (int)respuesta.StatusCode);
        Assert.Contains(mensaje, (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        using var bd = api.Bd();
        Assert.False(await bd.Pedido.AnyAsync() || await bd.Paquete.AnyAsync() || await bd.Pago.AnyAsync());
    }

    [Fact]
    public async Task Solo_compran_los_clientes_y_con_el_total_que_han_visto()
    {
        var pedido = Pedido(new LineaPedida(1, 1));

        var sinSesion = await api.CreateClient().PostAsJsonAsync("/api/tienda/pedidos", pedido);
        var empleado = await api.ClienteDe(ApiEnMemoria.UsuarioEmpleado).PostAsJsonAsync("/api/tienda/pedidos", pedido);
        var otroTotal = await api.ClienteDe(ApiEnMemoria.UsuarioCliente).PostAsJsonAsync("/api/tienda/pedidos", pedido with { TotalVisto = 0.01m });

        Assert.Equal(HttpStatusCode.Unauthorized, sinSesion.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, empleado.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, otroTotal.StatusCode);
    }

    [Fact]
    public async Task La_tienda_solo_ensena_productos_propios_y_activos()
    {
        var productos = await api.CreateClient().GetFromJsonAsync<List<ProductoTienda>>("/api/tienda/productos");
        Assert.Equal([5, 1, 6], productos!.Select(p => p.Id));

        var datos = await api.ClienteDe(ApiEnMemoria.UsuarioCliente).GetFromJsonAsync<DatosEnvio>("/api/tienda/datos-envio");
        Assert.Equal(new DatosEnvio("Lucía Fernández Gil", "600111222", "Calle de Alcalá 120", "Madrid", "28009"), datos);
    }
}

public sealed class EnviosEmpresaTests : IDisposable
{
    private const int UsuarioEmpresa = 14;
    private readonly ApiEnMemoria api = new ApiEnMemoria().Sembrar();

    public EnviosEmpresaTests()
    {
        using var bd = api.Bd();
        bd.Usuario.Add(new Usuario { IdUsuario = UsuarioEmpresa, Nombre = "Moda Sur", PasswordHash = "x", IdRol = 8, Activo = true });
        bd.Cliente.Add(new Cliente
        {
            IdCliente = 4, IdUsuario = UsuarioEmpresa, Tipo = "empresa", Nombre = "Moda Sur", NifCif = "B41000004",
            Email = "pedidos@example.com", ModalidadPago = "inmediato", Activo = true
        });
        bd.Pedido.Add(new Pedido { IdPedido = 70, IdCliente = 4, Tipo = "envio", Canal = "web", Estado = "en_curso", FormaPago = "tarjeta", Fecha = DateTime.Now });
        Paquete Nuevo(string numero, int empresa, int? pedido, string estado) => new()
        {
            NumeroSeguimiento = numero, CodigoQr = numero, CodigoRecogida = "1234", IdEmpresa = empresa, IdPedido = pedido, IdTarifa = 3,
            TipoEntrega = "domicilio", NombreDestinatario = "Destino", DireccionDestino = "Calle 1", CpDestino = "28001", PesoKg = 1, Estado = estado
        };
        bd.Paquete.AddRange(
            Nuevo("AMS000000001", 2, 70, "en_reparto"),       // de la empresa, con pedido suyo
            Nuevo("AMS000000002", 2, null, "entregado"),      // de la empresa, sin pedido
            Nuevo("AMS000000003", 1, null, "en_preparacion")); // ajeno
        bd.SaveChanges();
    }

    public void Dispose() => api.Dispose();

    private async Task<string[]> NumerosAsync() =>
        [.. (await api.ClienteDe(UsuarioEmpresa).GetFromJsonAsync<List<PaqueteResumen>>("/api/seguimiento/mios"))!.Select(p => p.NumeroSeguimiento).Order()];

    private ServicioRegistro Registro() => api.Services.CreateScope().ServiceProvider.GetRequiredService<ServicioRegistro>();

    [Fact]
    public async Task Al_vincularla_ve_todos_sus_envios_y_ninguno_ajeno()
    {
        Assert.Equal(["AMS000000001"], await NumerosAsync());

        await Registro().VincularEmpresaAsync(" b41000004 ");

        Assert.Equal(["AMS000000001", "AMS000000002"], await NumerosAsync());
        var empresa = api.ClienteDe(UsuarioEmpresa);
        var suyo = await empresa.GetFromJsonAsync<SeguimientoVista>("/api/seguimiento/AMS000000002");
        Assert.Equal(("empresa", "Destino", null), (suyo!.Acceso, suyo.NombreDestinatario, suyo.CodigoRecogida));
        Assert.Equal("publico", (await empresa.GetFromJsonAsync<SeguimientoVista>("/api/seguimiento/AMS000000003"))!.Acceso);
        Assert.Equal(409, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => Registro().VincularEmpresaAsync("B41000004"))).Estado);
    }

    [Fact]
    public async Task El_perfil_dice_si_es_empresa_aunque_su_rol_sea_cliente()
    {
        Assert.True((await api.ClienteDe(UsuarioEmpresa).GetFromJsonAsync<PerfilUsuario>("/api/auth/yo"))!.EsEmpresa);
        Assert.False((await api.ClienteDe(ApiEnMemoria.UsuarioCliente).GetFromJsonAsync<PerfilUsuario>("/api/auth/yo"))!.EsEmpresa);
    }

    [Fact]
    public async Task Solo_se_vinculan_cuentas_de_empresa_registradas() =>
        Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => Registro().VincularEmpresaAsync("12345678Z"))).Estado);
}

/// <summary>Lo mismo contra MySQL, con sus triggers y restricciones.</summary>
public class TiendaBdTests(ApiAmason api) : IClassFixture<ApiAmason>
{
    [FactBd]
    public async Task El_pedido_y_su_paquete_se_ven_en_el_seguimiento()
    {
        var lucia = await api.ClienteDeAsync("lucia.fernandez@gmail.com");

        var respuesta = await lucia.PostAsJsonAsync("/api/tienda/pedidos", new PeticionPedido(
            [new LineaPedida(1, 1)], "punto_recogida", 16, "Lucía Fernández Gil", "600111222", null, null, null, "efectivo", null));

        Assert.True(respuesta.StatusCode == HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        var creado = await respuesta.Content.ReadFromJsonAsync<PedidoCreado>();
        var vista = await lucia.GetFromJsonAsync<AmaSon.Aplicacion.Seguimiento.SeguimientoVista>($"/api/seguimiento/{creado!.NumeroSeguimiento}");
        Assert.Equal(("cliente", "en_preparacion"), (vista!.Acceso, vista.Estado));
        Assert.Single(vista.Eventos);   // lo crea el trigger
    }
}
