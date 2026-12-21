using Amason.Api.Correo;

namespace Amason.Api.Tests;

public class NormalizadorEmailTests
{
    [Theory]
    [InlineData("juan.amason@gmail.com", "juanamason@gmail.com")]
    [InlineData("Juan.Amason@Gmail.com", "juanamason@gmail.com")]
    [InlineData("juan.amason+logistica@gmail.com", "juanamason@gmail.com")]
    [InlineData("j.u.a.n.amason@googlemail.com", "juanamason@gmail.com")]
    [InlineData("  juan.amason@gmail.com  ", "juanamason@gmail.com")]
    public void Gmail_ignora_puntos_mayusculas_y_mas(string entrada, string esperado)
        => Assert.Equal(esperado, NormalizadorEmail.Normalizar(entrada));

    [Fact]
    public void Otros_dominios_conservan_los_puntos()
        => Assert.Equal("punto.centro@example.com", NormalizadorEmail.Normalizar("Punto.Centro@Example.com"));

    // Igual que email_base en la base de datos: el "+algo" no cuenta en ningún dominio,
    // así nadie puede darse de alta dos veces con el mismo buzón
    [Theory]
    [InlineData("cliente+promo@empresa.com", "cliente@empresa.com")]
    [InlineData("Ana.Garcia+X@Empresa.es", "ana.garcia@empresa.es")]
    [InlineData("juan+ventas@amason.com", "juan@amason.com")]
    public void Todos_los_dominios_ignoran_el_mas(string entrada, string esperado)
        => Assert.Equal(esperado, NormalizadorEmail.Normalizar(entrada));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("sinarroba")]
    [InlineData("a@b@c.com")]
    [InlineData("@gmail.com")]
    [InlineData("juan@")]
    [InlineData("juan@localhost")]
    [InlineData("+algo@gmail.com")]
    [InlineData("+algo@empresa.com")]
    public void Emails_no_validos_fallan(string entrada)
    {
        Assert.False(NormalizadorEmail.TryNormalizar(entrada, out _));
        Assert.Throws<ArgumentException>(() => NormalizadorEmail.Normalizar(entrada));
    }
}
