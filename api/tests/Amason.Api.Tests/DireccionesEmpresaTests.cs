using Amason.Api.Correo;

namespace Amason.Api.Tests;

public class DireccionesEmpresaTests
{
    private const string Cuenta = "amason.empresa@gmail.com";

    [Theory]
    [InlineData("juan@amason.com", "juan")]
    [InlineData("Juan.Perez@Amason.com", "juan.perez")]
    [InlineData("ana-maria_2@amason.com", "ana-maria_2")]
    public void La_etiqueta_sale_del_usuario_amason(string email, string esperada)
        => Assert.Equal(esperada, DireccionesEmpresa.EtiquetaDesdeEmail(email));

    [Theory]
    [InlineData("juan@example.com")]        // no es una cuenta amaSón
    [InlineData("juan.amason@gmail.com")]
    [InlineData("juan+algo@amason.com")]    // un "+" dentro de la etiqueta no vale
    [InlineData(".juan@amason.com")]
    public void Sin_cuenta_amason_valida_no_hay_etiqueta(string email)
        => Assert.Throws<ArgumentException>(() => DireccionesEmpresa.EtiquetaDesdeEmail(email));

    [Fact]
    public void Construye_la_direccion_con_etiqueta()
        => Assert.Equal("amason.empresa+juan@gmail.com", DireccionesEmpresa.DireccionConEtiqueta(Cuenta, "juan"));

    [Theory]
    [InlineData("amason.empresa+juan@gmail.com", "juan")]
    [InlineData("Amason.Empresa+Juan.Perez@GMAIL.com", "juan.perez")]
    [InlineData("amasonempresa+juan@googlemail.com", "juan")]
    public void Lee_la_etiqueta_de_la_cuenta_de_empresa(string direccion, string esperada)
        => Assert.Equal(esperada, DireccionesEmpresa.ExtraerEtiqueta(Cuenta, direccion));

    [Theory]
    [InlineData("amason.empresa@gmail.com")]       // sin etiqueta
    [InlineData("amason.empresa+@gmail.com")]      // etiqueta vacía
    [InlineData("amason.empresa+a+b@gmail.com")]   // etiqueta con "+"
    [InlineData("otra.cuenta+juan@gmail.com")]     // otra cuenta
    [InlineData("juan@amason.com")]
    [InlineData("no es un email")]
    [InlineData(null)]
    public void Sin_etiqueta_valida_devuelve_null(string? direccion)
        => Assert.Null(DireccionesEmpresa.ExtraerEtiqueta(Cuenta, direccion));

    [Theory]
    [InlineData("juan@amason.com", true)]
    [InlineData("JUAN@AMASON.COM", true)]
    [InlineData("juan@amason.com.example.com", false)]
    [InlineData("juan@noamason.com", false)]
    [InlineData("amason.empresa@gmail.com", false)]
    public void Detecta_las_direcciones_amason(string email, bool esperado)
        => Assert.Equal(esperado, DireccionesEmpresa.EsDireccionInterna(email));
}
