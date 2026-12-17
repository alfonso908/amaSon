using AmaSon.Aplicacion.Contenidos;

namespace AmaSon.Tests;

public class TextosDeRespaldoTests
{
    [Fact]
    public void La_api_lleva_todos_los_textos_de_textos_sql_por_si_la_base_no_los_tiene() => Comprobar();

    private static void Comprobar([System.Runtime.CompilerServices.CallerFilePath] string aqui = "")
    {
        var textos = ServicioTextos.DelArchivo.Value;
        var sql = File.ReadAllText(Path.Combine(Path.GetDirectoryName(aqui)!, "../../database/textos.sql"));
        var filas = System.Text.RegularExpressions.Regex.Matches(sql, @"^\s*\('[a-z0-9_]+\.[a-z0-9_.]+'", System.Text.RegularExpressions.RegexOptions.Multiline).Count;

        Assert.True(textos.Count > 1500);
        Assert.Equal(filas, textos.Count);
        Assert.Equal("d 'de' MMMM", textos["formato.dia"].Es);
        Assert.False(string.IsNullOrWhiteSpace(textos["lista_confianza.aprobar.titulo"].En));
    }
}

public class NovedadesTests
{
    [Fact]
    public void Si_una_lista_llega_al_maximo_se_corta_en_su_ultima_fecha_para_no_saltarse_nada()
    {
        var t0 = new DateTime(2026, 12, 1);
        var llenos = Enumerable.Range(1, AmaSon.Aplicacion.Colaboradores.Novedades.Maximo)
            .Select(i => new AmaSon.Aplicacion.Colaboradores.Novedad("pedido", t0.AddMinutes(i), "pendiente", null)).ToList();
        var envios = new List<AmaSon.Aplicacion.Colaboradores.Novedad>
        {
            new("envio", t0.AddMinutes(3), "enviado", "A"), new("envio", t0.AddYears(1), "entregado", "B"),
        };

        var n = AmaSon.Aplicacion.Colaboradores.Novedades.De(t0, llenos, envios);
        Assert.Equal(t0.AddMinutes(AmaSon.Aplicacion.Colaboradores.Novedades.Maximo), n.Hasta);
        Assert.Contains(n.Cambios, c => c.NumeroSeguimiento == "A");
        Assert.DoesNotContain(n.Cambios, c => c.NumeroSeguimiento == "B");   // sale en la siguiente consulta
        Assert.Equal(t0, AmaSon.Aplicacion.Colaboradores.Novedades.De(t0).Hasta);
    }
}
