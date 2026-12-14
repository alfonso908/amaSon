using System.Net;
using System.Net.Http.Json;
using AmaSon.Aplicacion.Reclamaciones;
using AmaSon.Dominio.Entidades;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Tests;

public sealed class ReclamacionesTests : IDisposable
{
    private const int Administrativo = 2, SoloLectura = 5;
    private readonly ApiEnMemoria api = new ApiEnMemoria().Sembrar();

    public ReclamacionesTests()
    {
        using var bd = api.Bd();
        bd.Departamento.Add(new Departamento { IdDepartamento = 2, Nombre = "Administración" });
        bd.Permiso.Add(new Permiso { IdPermiso = 1, Codigo = "reclamaciones", Modulo = "ventas" });
        foreach (var (id, nivel) in new[] { (Administrativo, "editar"), (SoloLectura, "leer") })
        {
            bd.Usuario.Add(new Usuario { IdUsuario = id, Nombre = "Laura", Apellidos = "Molina", PasswordHash = "x", IdRol = 3, Activo = true });
            bd.Empleado.Add(new Empleado { IdUsuario = id, IdDepartamento = 2, Puesto = "Administrativo" });
            bd.UsuarioPermiso.Add(new UsuarioPermiso { IdUsuario = id, IdPermiso = 1, Nivel = nivel, AsignadoPor = id });
        }
        bd.Cliente.Add(new Cliente
        {
            IdCliente = 2, Tipo = "particular", Nombre = "David Romero", NifCif = "23456789D", Email = "david@example.com",
            ModalidadPago = "inmediato", Activo = true
        });
        foreach (var (id, cliente) in new[] { (50, 1), (51, 2) })
        {
            bd.Pedido.Add(new Pedido { IdPedido = id, IdCliente = cliente, Tipo = "compra", Canal = "web", Estado = "en_curso", FormaPago = "tarjeta", Fecha = DateTime.Now });
            bd.Paquete.Add(new Paquete
            {
                IdPaquete = id, NumeroSeguimiento = $"AMS0000000{id}", CodigoQr = $"{id}", CodigoRecogida = "1234", IdEmpresa = 1, IdPedido = id,
                IdTarifa = 3, TipoEntrega = "domicilio", NombreDestinatario = "X", DireccionDestino = "Calle 1", CpDestino = "28001", PesoKg = 1, Estado = "en_reparto"
            });
        }
        bd.Reclamacion.Add(new Reclamacion
        {
            Numero = $"REC-{DateTime.Now.Year}-0009", IdCliente = 2, Canal = "telefono", Motivo = "otro", Asunto = "Anterior", Descripcion = "x",
            Prioridad = "media", Estado = "abierta", IdDepartamento = 2, Fecha = DateTime.Now
        });
        bd.SaveChanges();
    }

    public void Dispose() => api.Dispose();

    private static PeticionReclamacion Peticion() =>
        new(1, "telefono", "paquete_danado", "Caja rota", "La caja llegó rota.\nFalta una pieza.", "alta", 2, 50, 50);

    [Fact]
    public async Task Queda_guardada_asociada_al_cliente_y_con_su_documento()
    {
        var laura = api.ClienteDe(Administrativo);

        var respuesta = await laura.PostAsJsonAsync("/api/reclamaciones", Peticion());

        Assert.True(respuesta.StatusCode == HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        var creada = (await respuesta.Content.ReadFromJsonAsync<ReclamacionVista>())!;
        Assert.Equal(($"REC-{DateTime.Now.Year}-0010", 1, "Lucía Fernández Gil", "AMS000000050"),
            (creada.Numero, creada.IdCliente, creada.Cliente, creada.NumeroSeguimiento));

        using var bd = api.Bd();
        var r = await bd.Reclamacion.Include(x => x.IdDocumentoNavigation).SingleAsync(x => x.IdReclamacion == creada.Id);
        Assert.Equal((1, "telefono", "abierta", Administrativo), (r.IdCliente, r.Canal, r.Estado, r.RegistradoPor!.Value));
        Assert.Equal(("reclamacion", 2, Administrativo), (r.IdDocumentoNavigation!.Tipo, r.IdDocumentoNavigation.IdDepartamento, r.IdDocumentoNavigation.SubidoPor));

        var descarga = await laura.GetAsync($"/api/reclamaciones/{creada.Id}/documento");
        Assert.Equal($"{creada.Numero}.txt", descarga.Content.Headers.ContentDisposition!.FileName);
        var texto = await descarga.Content.ReadAsStringAsync();
        foreach (var dato in new[] { creada.Numero, "Lucía Fernández Gil", "12345678Z", "Teléfono", "Paquete dañado", "AMS000000050", "Falta una pieza.", "Laura Molina" })
            Assert.Contains(dato, texto);
        Assert.Equal(2, (await laura.GetFromJsonAsync<List<ReclamacionVista>>("/api/reclamaciones"))!.Count);
        Assert.Single((await laura.GetFromJsonAsync<List<ReclamacionVista>>("/api/reclamaciones?buscar=12345678Z"))!);
    }

    public static TheoryData<string, PeticionReclamacion, int, string> Incorrectas => new()
    {
        { "cliente", Peticion() with { IdCliente = 99 }, 400, "cliente" },
        { "pedido de otro cliente", Peticion() with { IdPedido = 51, IdPaquete = null }, 409, "no es del cliente" },
        { "paquete de otro pedido", Peticion() with { IdPaquete = 51 }, 409, "no es del cliente" },
        { "canal", Peticion() with { Canal = "web" }, 400, "por dónde ha llegado" },
        { "motivo", Peticion() with { Motivo = "inventado" }, 400, "motivo" },
        { "departamento", Peticion() with { IdDepartamento = 99 }, 400, "departamento" },
        { "asunto", Peticion() with { Asunto = "  " }, 400, "asunto" },
        { "descripcion", Peticion() with { Descripcion = null }, 400, "descripción" }
    };

    [Theory]
    [MemberData(nameof(Incorrectas))]
    public async Task Con_datos_incorrectos_no_se_guarda_nada(string caso, PeticionReclamacion peticion, int estado, string mensaje)
    {
        var respuesta = await api.ClienteDe(Administrativo).PostAsJsonAsync("/api/reclamaciones", peticion);

        Assert.True(estado == (int)respuesta.StatusCode, caso);
        Assert.Contains(mensaje, (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
        using var bd = api.Bd();
        Assert.Equal(1, await bd.Reclamacion.CountAsync());
        Assert.Equal(0, await bd.Documento.CountAsync());
    }

    [Fact]
    public async Task Solo_registra_quien_tiene_el_permiso_de_editar()
    {
        var lector = api.ClienteDe(SoloLectura);
        Assert.Equal(HttpStatusCode.OK, (await lector.GetAsync("/api/reclamaciones")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await lector.PostAsJsonAsync("/api/reclamaciones", Peticion())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await lector.GetAsync("/api/reclamaciones/clientes?buscar=luc")).StatusCode);

        var cliente = api.ClienteDe(ApiEnMemoria.UsuarioCliente);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync("/api/reclamaciones")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.CreateClient().GetAsync("/api/reclamaciones")).StatusCode);
    }

    [Fact]
    public async Task Se_busca_al_cliente_por_sus_datos_y_salen_sus_pedidos()
    {
        var laura = api.ClienteDe(Administrativo);
        foreach (var texto in new[] { "Lucía", "12345678Z", "lucia@example", "600111" })
            Assert.Equal(1, Assert.Single((await laura.GetFromJsonAsync<List<ClienteEncontrado>>($"/api/reclamaciones/clientes?buscar={texto}"))!).Id);
        Assert.Empty((await laura.GetFromJsonAsync<List<ClienteEncontrado>>("/api/reclamaciones/clientes?buscar=lu"))!);

        var referencias = await laura.GetFromJsonAsync<List<ReferenciaCliente>>("/api/reclamaciones/clientes/1/referencias");
        Assert.Equal([(50, null), (50, 50)], referencias!.Select(r => (r.IdPedido, r.IdPaquete)));
    }
}
