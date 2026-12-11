using Amason.Api.Correo;
using Amason.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Tests;

public class PoliticaCorreoTests
{
    // Cada test usa su propia BD en memoria con los datos de prueba.
    private static PoliticaCorreo CrearPolitica()
    {
        var opciones = new DbContextOptionsBuilder<AmasonDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new AmasonDbContext(opciones);
        DatosPrueba.Sembrar(db);
        return new PoliticaCorreo(db);
    }

    [Theory]
    [InlineData("juan.amason@gmail.com")]
    [InlineData("Juan.Amason+Logistica@gmail.com")]
    [InlineData("j.u.a.n.amason@gmail.com")]
    [InlineData("amason.empresa@gmail.com")]
    public async Task Empleado_activo_es_interno(string email)
        => Assert.Equal(TipoDestinatario.Interno, await CrearPolitica().ClasificarAsync(email));

    [Fact]
    public async Task Cuenta_con_la_estructura_pero_no_en_BD_no_esta_autorizada()
        => Assert.Equal(TipoDestinatario.NoAutorizado,
            await CrearPolitica().ClasificarAsync("pepe.amason@gmail.com"));

    [Fact]
    public async Task Empleado_dado_de_baja_no_esta_autorizado()
        => Assert.Equal(TipoDestinatario.NoAutorizado,
            await CrearPolitica().ClasificarAsync("antiguo.amason@gmail.com"));

    [Fact]
    public async Task Externo_aprobado_se_puede_escribir()
    {
        var politica = CrearPolitica();
        Assert.Equal(TipoDestinatario.ExternoAprobado, await politica.ClasificarAsync("cliente.aprobado@example.com"));
        Assert.True(await politica.PuedeEnviarAsync("cliente.aprobado@example.com"));
    }

    [Theory]
    [InlineData("desconocido@example.com")] // pendiente
    [InlineData("revocado@example.com")]    // revocado
    [InlineData("nadie@example.com")]       // no existe
    [InlineData("punto.centro@example.com")] // usuario Personal, pero no está en la lista de confianza
    [InlineData("esto no es un email")]
    [InlineData(null)]
    public async Task Resto_de_casos_no_esta_autorizado(string? email)
    {
        var politica = CrearPolitica();
        Assert.Equal(TipoDestinatario.NoAutorizado, await politica.ClasificarAsync(email));
        Assert.False(await politica.PuedeEnviarAsync(email));
    }

    [Fact]
    public async Task Por_IMAP_un_remitente_que_dice_ser_interno_no_se_acepta()
        => Assert.False(await CrearPolitica().AceptarRemitenteExternoAsync("juan.amason@gmail.com"));

    [Fact]
    public async Task Por_IMAP_un_externo_aprobado_se_acepta()
        => Assert.True(await CrearPolitica().AceptarRemitenteExternoAsync("cliente.aprobado@example.com"));
}
