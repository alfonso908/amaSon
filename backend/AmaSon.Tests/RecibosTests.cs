using System.Xml.Linq;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using Xunit;

namespace AmaSon.Tests;

public class RecibosTests
{
    public const string Identificador = "ES12000B28000001";

    [Theory]
    [InlineData("ES91 2100 0418 4502 0005 1332", true)]
    [InlineData("de89370400440532013000", true)]
    [InlineData("ES9121000418450200051333", false)]   // una cifra mal
    [InlineData("ES912100041845020005133", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Un_iban_vale_si_cuadran_sus_cifras_de_control(string? iban, bool vale) => Assert.Equal(vale, Iban.EsValido(iban));

    [Fact]
    public void El_identificador_de_acreedor_lleva_su_control_sin_contar_el_sufijo()
    {
        Assert.True(ServicioRecibos.EsIdentificador(Identificador));
        Assert.True(ServicioRecibos.EsIdentificador(Identificador.Replace("ES12000", "ES12123")));
        Assert.False(ServicioRecibos.EsIdentificador(Identificador.Replace("ES12", "ES13")));
        Assert.False(ServicioRecibos.EsIdentificador(""));
    }

    [Fact]
    public void El_fichero_suma_lo_de_cada_recibo_y_quita_los_acentos()
    {
        var xml = XDocument.Parse(ServicioRecibos.Xml("AMASON-1", new DateTime(2026, 12, 18, 9, 0, 0), new DateOnly(2027, 1, 5), "amaSón", "ES9121000418450200051332", Identificador,
        [
            new(4, "Moda Sur & Cía. S.L.", "ES9121000418450200051332", new DateOnly(2026, 12, 18), 1010.9m, "Pedidos 1 2"),
            new(5, "Peñas", "DE89370400440532013000", new DateOnly(2026, 12, 1), 0.1m, new string('x', 200)),
        ]));
        List<string> De(string nombre) => xml.Descendants().Where(e => e.Name.LocalName == nombre).Select(e => e.Value).ToList();
        Assert.Equal(["2", "2"], De("NbOfTxs"));
        Assert.Equal(["1011.00", "1011.00"], De("CtrlSum"));
        Assert.Equal(["1010.90", "0.10"], De("InstdAmt"));
        Assert.Equal(["amaSon", "amaSon", "Moda Sur   Cia. S.L.", "Penas"], De("Nm"));
        Assert.Equal(["AMASON-4-20261218", "AMASON-5-20261201"], De("MndtId"));
        Assert.Equal(["2027-01-05"], De("ReqdColltnDt"));
        Assert.Equal(140, De("Ustrd")[1].Length);
    }
}
