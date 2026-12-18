using System.Net;
using System.Text.Json;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Logistica;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Dominio.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

/// <summary>Logística con varias empresas cliente (PB-73) y su aviso al comprar (PB-72), con la base de datos en memoria.</summary>
public sealed class EmpresasClienteTests : IDisposable
{
    private const int UsuarioModaSur = 14, Logistica = 30;
    private readonly ApiEnMemoria api = new ApiEnMemoria().Sembrar();

    public EmpresasClienteTests()
    {
        using var bd = api.Bd();
        bd.Usuario.Add(new Usuario { IdUsuario = UsuarioModaSur, Nombre = "Moda Sur", PasswordHash = "x", IdRol = 7, Activo = true });
        bd.Cliente.Add(new Cliente
        {
            IdCliente = 4, IdUsuario = UsuarioModaSur, Tipo = "empresa", Nombre = "Moda Sur", NifCif = "B41000004",
            Email = "pedidos@example.com", Telefono = "910000004", ModalidadPago = "inmediato", Activo = true
        });
        var modaSur = bd.Empresa.Single(e => e.IdEmpresa == 2);
        modaSur.IdCliente = 4;
        bd.Empresa.Add(new Empresa { IdEmpresa = 3, Nombre = "De baja", Cif = "B41000005", Tipo = "colaboradora", Activa = false });
        bd.Departamento.Add(new Departamento { IdDepartamento = 5, Nombre = "Logística" });
        bd.Configuracion.Add(new Configuracion { Clave = "departamento_alertas_reparto", Valor = "Logística" });
        bd.Usuario.Add(new Usuario { IdUsuario = Logistica, Nombre = "Logística", PasswordHash = "x", IdRol = 8, Activo = true });
        bd.Empleado.Add(new Empleado { IdUsuario = Logistica, IdDepartamento = 5 });

        var n = 0;
        Paquete Nuevo(int empresa, string estado, DateTime? entrega = null) => new()
        {
            NumeroSeguimiento = $"AMS{++n:000000000}", CodigoQr = $"QR{n}", CodigoRecogida = "1234", IdEmpresa = empresa, IdTarifa = 3,
            TipoEntrega = "domicilio", NombreDestinatario = "Destino", DireccionDestino = "Calle 1", CpDestino = "28001", PesoKg = 1,
            Estado = estado, FechaEntrega = entrega, EntregadoEn = entrega is null ? null : "domicilio",
        };
        var conIncidencia = Nuevo(2, "en_reparto");
        conIncidencia.IncidenciaPaquete.Add(new IncidenciaPaquete { Tipo = "ausente", Fecha = DateTime.Now });
        bd.Paquete.AddRange(
            Nuevo(1, "en_preparacion"), Nuevo(1, "entregado", DateTime.Now.AddDays(-2)), Nuevo(1, "entregado", DateTime.Now.AddDays(-60)),
            Nuevo(2, "en_preparacion"), Nuevo(2, "en_preparacion"), conIncidencia, Nuevo(2, "en_punto_recogida"), Nuevo(2, "cancelado"));
        bd.SaveChanges();
    }

    public void Dispose() => api.Dispose();

    private T Servicio<T>() where T : notnull => api.Services.CreateScope().ServiceProvider.GetRequiredService<T>();

    [Fact]
    public async Task Logistica_ve_cuanto_trabajo_tiene_de_cada_empresa_y_amason_va_primero()
    {
        var empresas = await Servicio<ServicioEmpresasCliente>().ListarAsync();

        // La de baja sin nada en curso no sale
        Assert.Equal(["amaSón", "Moda Sur"], empresas.Select(e => e.Nombre));
        var amason = empresas[0];
        Assert.Equal((1, 0, 0, 1, 0), (amason.PorPreparar, amason.EnCamino, amason.EnPunto, amason.Entregados, amason.Incidencias));
        var modaSur = empresas[1];
        Assert.Equal((2, 1, 1, 0, 1), (modaSur.PorPreparar, modaSur.EnCamino, modaSur.EnPunto, modaSur.Entregados, modaSur.Incidencias));
    }

    [Fact]
    public async Task De_una_empresa_salen_solo_sus_paquetes_en_curso()
    {
        var servicio = Servicio<ServicioEmpresasCliente>();
        var paquetes = await servicio.PaquetesAsync(2);
        Assert.Equal(["en_preparacion", "en_preparacion", "en_reparto", "en_punto_recogida"], paquetes.Select(p => p.Estado));
        Assert.Equal(404, (await Assert.ThrowsAsync<ExcepcionNegocio>(() => servicio.PaquetesAsync(99))).Estado);
    }

    [Fact]
    public async Task Las_empresas_cliente_y_sus_paquetes_piden_el_permiso_de_rutas()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/logistica/empresas")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.ClienteDe(UsuarioModaSur).GetAsync("/api/logistica/empresas")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.ClienteDe(UsuarioModaSur).GetAsync("/api/logistica/empresas/2/paquetes")).StatusCode);
    }

    [Fact]
    public async Task Un_pedido_por_telefono_sin_tarjeta_avisa_a_logistica_con_su_empresa()
    {
        var pedidos = Servicio<ServicioPedidos>();
        var id = await pedidos.CrearPorTelefonoAsync(ApiEnMemoria.UsuarioEmpleado, 1, [(1, 2)],
            new PeticionPedido("domicilio", 1, null, null, null, null, "efectivo", null, null));

        using var bd = api.Bd();
        var aviso = await bd.Alerta.AsNoTracking().SingleAsync(a => a.IdPaqueteNavigation!.IdPedido == id);
        Assert.Equal((5, AvisoLogistica.ClavePreparar), (aviso.IdDepartamento!.Value, aviso.ClaveTexto));
        Assert.Contains("amaSón", aviso.Mensaje);
        var parametros = JsonDocument.Parse(aviso.Parametros!).RootElement;
        Assert.Equal(id, parametros.GetProperty("pedido").GetInt32());
        Assert.Equal("amaSón", parametros.GetProperty("empresa").GetString());

        // Con tarjeta todavía no: avisa cuando se paga por el enlace
        var conTarjeta = await pedidos.CrearPorTelefonoAsync(ApiEnMemoria.UsuarioEmpleado, 1, [(1, 1)],
            new PeticionPedido("domicilio", 1, null, null, null, null, "tarjeta", null, null));
        Assert.False(await bd.Alerta.AnyAsync(a => a.IdPaqueteNavigation!.IdPedido == conTarjeta));
    }

    [Fact]
    public async Task El_envio_que_contrata_una_empresa_colaboradora_es_suyo_y_el_de_un_particular_de_amason()
    {
        var envios = Servicio<ServicioEnvios>();
        ExtremoEnvio Extremo(string nombre) => new(nombre, "600111222", "Calle Mayor 1", "Madrid", "28013");
        var peticion = new PeticionEnvio("otro", 3, 1.5m, Extremo("Moda Sur"), Extremo("Lucía"), null, null, null);

        var deEmpresa = await envios.CrearAsync(UsuarioModaSur, peticion);
        var deParticular = await envios.CrearAsync(ApiEnMemoria.UsuarioCliente, peticion);

        using var bd = api.Bd();
        Assert.Equal(2, await bd.Paquete.Where(p => p.IdPedido == deEmpresa.IdPedido).Select(p => p.IdEmpresa).SingleAsync());
        Assert.Equal(1, await bd.Paquete.Where(p => p.IdPedido == deParticular.IdPedido).Select(p => p.IdEmpresa).SingleAsync());
    }
}
