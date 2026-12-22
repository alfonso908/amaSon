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
            s.AddDbContext<AmasonContext>(o => o.UseInMemoryDatabase(nombre)
                .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)));
        });
    }

    public AmasonContext Bd() => Services.CreateScope().ServiceProvider.GetRequiredService<AmasonContext>();

    public HttpClient ClienteDe(int idUsuario)
    {
        var cliente = CreateClient();
        var token = Services.GetRequiredService<ServicioTokens>().CrearAcceso(idUsuario, "Prueba", "cliente", "x");
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return cliente;
    }

    public ApiEnMemoria Sembrar()
    {
        using var bd = Bd();
        bd.Database.EnsureCreated();
        bd.Rol.AddRange(new Rol { IdRol = 7, Nombre = "Cliente" }, new Rol { IdRol = 8, Nombre = "Ventas" }, new Rol { IdRol = 6, Nombre = "PuntoRecogida" });
        foreach (var (id, rol) in new[] { (UsuarioCliente, 7), (UsuarioEmpleado, 8), (UsuarioPunto, 6), (UsuarioPuntoPendiente, 6) })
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

public sealed class EnviosEmpresaTests : IDisposable
{
    private const int UsuarioEmpresa = 14;
    private readonly ApiEnMemoria api = new ApiEnMemoria().Sembrar();

    public EnviosEmpresaTests()
    {
        using var bd = api.Bd();
        bd.Usuario.Add(new Usuario { IdUsuario = UsuarioEmpresa, Nombre = "Moda Sur", PasswordHash = "x", IdRol = 7, Activo = true });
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

