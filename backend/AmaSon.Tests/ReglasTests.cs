using AmaSon.Aplicacion.Autenticacion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Infraestructura.Datos;
using Microsoft.Extensions.Options;

namespace AmaSon.Tests;

public class NivelesPermisoTests
{
    [Theory]
    [InlineData("leer", NivelPermiso.Leer, true)]
    [InlineData("leer", NivelPermiso.Editar, false)]
    [InlineData("editar", NivelPermiso.Leer, true)]
    [InlineData("editar", NivelPermiso.Total, false)]
    [InlineData("total", NivelPermiso.Total, true)]
    public void Cada_nivel_incluye_los_anteriores(string asignado, NivelPermiso requerido, bool esperado) =>
        Assert.Equal(esperado, NivelesPermiso.Suficiente(NivelesPermiso.Desde(asignado), requerido));

    [Fact]
    public void Un_nivel_desconocido_es_un_error() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => NivelesPermiso.Desde("admin"));
}

public class TraductorErroresBdTests
{
    [Fact]
    public void El_error_45000_de_un_trigger_es_un_409_con_su_clave() =>
        Assert.Equal((409, "error.correo.contacto_no_aprobado"),
            TraductorErroresBd.Traducir("45000", 1644, "error.correo.contacto_no_aprobado"));

    [Theory]
    [InlineData("error.stock.insuficiente", true)]
    [InlineData("error.usuario.correo_corporativo_solo_empleados", true)]
    [InlineData("No hay stock suficiente.", false)]
    [InlineData("sin_punto", false)]
    public void Se_distingue_una_clave_de_texto_de_una_frase(string mensaje, bool esClave) =>
        Assert.Equal(esClave, TraductorErroresBd.EsClave(mensaje));

    [Theory]
    [InlineData(1062, 409)]
    [InlineData(3819, 400)]
    [InlineData(1451, 409)]
    [InlineData(1452, 400)]
    public void Las_restricciones_dan_un_error_claro(int numero, int estado) =>
        Assert.Equal(estado, TraductorErroresBd.Traducir("23000", numero, "texto interno")!.Value.Estado);

    [Fact]
    public void Un_error_desconocido_no_se_traduce() =>
        Assert.Null(TraductorErroresBd.Traducir("HY000", 2013, "Lost connection"));
}

public class ServicioTokensTests
{
    private static readonly ServicioTokens Tokens = new(Options.Create(new OpcionesJwt { Clave = new string('k', 40) }));

    [Fact]
    public async Task El_refresh_vale_mientras_no_cambie_la_contrasena()
    {
        var token = Tokens.CrearRefresh(7, "hash-1").Token;
        var validado = await Tokens.ValidarAsync(token, PropositoToken.Refresh);

        Assert.Equal(7, validado!.IdUsuario);
        Assert.Equal(ServicioTokens.Sello("hash-1"), validado.Sello);
        Assert.NotEqual(ServicioTokens.Sello("hash-2"), validado.Sello);
    }

    [Fact]
    public async Task Un_token_de_acceso_no_sirve_como_refresh_ni_para_recuperar()
    {
        var acceso = Tokens.CrearAcceso(7, "Pedro", "repartidor", "hash-1").Token;

        Assert.Null(await Tokens.ValidarAsync(acceso, PropositoToken.Refresh));
        Assert.Null(await Tokens.ValidarAsync(acceso, PropositoToken.Recuperacion));
    }

    [Fact]
    public async Task Un_token_firmado_con_otra_clave_no_vale()
    {
        var otro = new ServicioTokens(Options.Create(new OpcionesJwt { Clave = new string('x', 40) }));
        Assert.Null(await Tokens.ValidarAsync(otro.CrearRefresh(7, "hash").Token, PropositoToken.Refresh));
    }

    [Fact]
    public void Una_clave_corta_no_se_acepta() =>
        Assert.Throws<InvalidOperationException>(() => new OpcionesJwt { Clave = "corta" }.ClaveFirma());
}

public class ReglasAutenticacionTests
{
    [Theory]
    [InlineData("Juan.Amason+Ventas@Gmail.com", "juanamason@gmail.com")]
    [InlineData("Juan.Perez+ventas@empresa.es", "juan.perez@empresa.es")]
    [InlineData(" lucia@gmail.com ", "lucia@gmail.com")]
    [InlineData("sin-arroba", null)]
    [InlineData("a@b@c", null)]
    [InlineData("@gmail.com", null)]
    public void El_correo_base_es_como_fn_correo_base(string email, string? esperado) =>
        Assert.Equal(esperado, ServicioAutenticacion.CorreoBase(email));

    [Theory]
    [InlineData("corta1")]
    [InlineData("sinnumeros")]
    [InlineData("12345678")]
    public void Las_contrasenas_debiles_se_rechazan(string password) =>
        Assert.Equal(400, Assert.Throws<ExcepcionNegocio>(() => ServicioAutenticacion.ValidarPassword(password)).Estado);

    [Fact]
    public void Una_contrasena_valida_se_acepta() => ServicioAutenticacion.ValidarPassword("Amason2026!");
}
