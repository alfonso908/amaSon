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
