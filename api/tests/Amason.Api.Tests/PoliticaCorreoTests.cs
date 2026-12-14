using Amason.Api.Correo;
using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Amason.Api.Tests;

public class PoliticaCorreoTests
{
    // Cada test usa su propia BD en memoria con los datos de prueba.
    private static (PoliticaCorreo Politica, AmasonDbContext Db) Crear()
    {
        var opciones = new DbContextOptionsBuilder<AmasonDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AmasonDbContext(opciones);
        DatosPrueba.Sembrar(db);
        return (new PoliticaCorreo(db, Options.Create(new OpcionesCuentaEmpresa())), db);
    }

    private static PoliticaCorreo CrearPolitica() => Crear().Politica;

    private static Usuario Buscar(AmasonDbContext db, string email) =>
        db.Usuarios.Single(u => u.Email == email);

    // ---------- Qué es cada dirección ----------

    [Theory]
    [InlineData("juan@amason.com")]
    [InlineData("Juan@Amason.com")]
    [InlineData("  juan@amason.com ")]
    [InlineData("pedro@amason.com")] // los repartidores también usan el chat interno
    [InlineData("elena@amason.com")]
    public async Task Cuenta_amason_activa_es_interna(string email)
        => Assert.Equal(TipoDestinatario.Interno, await CrearPolitica().ClasificarAsync(email));

    [Theory]
    [InlineData("pepe@amason.com")]          // tiene la "forma", pero no existe en la BD
    [InlineData("antiguo@amason.com")]       // dado de baja
    [InlineData("punto.norte@example.com")]  // los puntos de recogida no usan el chat interno
    [InlineData("amason.empresa@gmail.com")] // la cuenta de empresa no es un contacto
    [InlineData("amason.empresa+juan@gmail.com")]
    [InlineData("desconocido@example.com")]  // pendiente
    [InlineData("revocado@example.com")]     // revocado
    [InlineData("nadie@example.com")]        // no existe
    [InlineData("esto no es un email")]
    [InlineData(null)]
    public async Task Resto_de_casos_no_esta_autorizado(string? email)
        => Assert.Equal(TipoDestinatario.NoAutorizado, await CrearPolitica().ClasificarAsync(email));

    [Fact]
    public async Task Externo_aprobado_es_ExternoAprobado()
        => Assert.Equal(TipoDestinatario.ExternoAprobado,
            await CrearPolitica().ClasificarAsync("cliente.aprobado@example.com"));

    [Fact]
    public async Task Una_direccion_amason_nunca_es_un_externo_aunque_este_aprobada()
    {
        var (politica, db) = Crear();
        db.ContactosExternos.Add(new ContactoExterno
        {
            Email = "colado@amason.com",
            EmailNormalizado = "colado@amason.com",
            Estado = EstadoContacto.Aprobado
        });
        await db.SaveChangesAsync();

        Assert.Equal(TipoDestinatario.NoAutorizado, await politica.ClasificarAsync("colado@amason.com"));
    }

    // ---------- Quién puede escribir a quién ----------

    [Theory]
    [InlineData("juan@amason.com", "cliente.aprobado@example.com", true)]  // con permiso externo
    [InlineData("ana@amason.com", "cliente.aprobado@example.com", false)]  // sin permiso externo
    [InlineData("pedro@amason.com", "cliente.aprobado@example.com", false)] // repartidor sin permiso externo
    [InlineData("ana@amason.com", "juan@amason.com", true)]                // chat interno: todas las cuentas amaSón
    [InlineData("pedro@amason.com", "laura@amason.com", true)]             // repartidor en el chat interno
    [InlineData("punto.norte@example.com", "juan@amason.com", false)]      // los puntos no usan el chat interno
    [InlineData("punto.norte@example.com", "cliente.aprobado@example.com", false)]
    [InlineData("juan@amason.com", "desconocido@example.com", false)]      // contacto pendiente
    [InlineData("juan@amason.com", "antiguo@amason.com", false)]           // destinatario dado de baja
    [InlineData("antiguo@amason.com", "juan@amason.com", false)]           // remitente dado de baja
    public async Task Quien_puede_escribir_a_quien(string remitente, string destinatario, bool esperado)
    {
        var (politica, db) = Crear();
        Assert.Equal(esperado, await politica.PuedeEscribirAsync(Buscar(db, remitente), destinatario));
    }

    // ---------- IMAP: de quién nos fiamos ----------

    [Fact]
    public async Task Por_IMAP_un_remitente_que_dice_ser_interno_no_se_acepta()
        => Assert.False(await CrearPolitica().AceptarRemitenteExternoAsync("juan@amason.com"));

    [Fact]
    public async Task Por_IMAP_un_externo_aprobado_se_acepta()
        => Assert.True(await CrearPolitica().AceptarRemitenteExternoAsync("cliente.aprobado@example.com"));

    // ---------- IMAP: a quién se entrega según la etiqueta ----------

    [Theory]
    [InlineData("amason.empresa+juan@gmail.com", "juan@amason.com")]
    [InlineData("Amason.Empresa+JUAN@Gmail.com", "juan@amason.com")]
    [InlineData("amasonempresa+laura@gmail.com", "laura@amason.com")] // en Gmail los puntos no cuentan
    public async Task Un_correo_a_la_etiqueta_se_entrega_a_su_empleado(string para, string esperado)
    {
        var usuario = await CrearPolitica().DestinatarioDeEntranteAsync(para);
        Assert.Equal(esperado, usuario?.Email);
    }

    [Theory]
    [InlineData("amason.empresa@gmail.com")]          // sin etiqueta
    [InlineData("amason.empresa+nadie@gmail.com")]    // etiqueta que no existe
    [InlineData("amason.empresa+ana@gmail.com")]      // empleada sin permiso externo
    [InlineData("amason.empresa+antiguo@gmail.com")]  // dado de baja
    [InlineData("otra.cuenta+juan@gmail.com")]        // la etiqueta de otra cuenta no vale
    [InlineData("juan@amason.com")]
    [InlineData(null)]
    public async Task Si_no_hay_a_quien_entregarlo_va_a_pendientes_del_admin(string? para)
        => Assert.Null(await CrearPolitica().DestinatarioDeEntranteAsync(para));
}
