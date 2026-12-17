using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using AmaSon.Aplicacion.Administracion;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Oficina;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Correo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace AmaSon.Tests;

public class FicherosTests
{
    private static MemoryStream Zip(string entrada)
    {
        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        using (var w = new StreamWriter(zip.CreateEntry(entrada).Open())) w.Write("contenido");
        ms.Position = 0;
        return ms;
    }

    private static MemoryStream Texto(string t) => new(Encoding.UTF8.GetBytes(t));

    [Fact]
    public void Un_fichero_es_lo_que_dice_su_extension()
    {
        Assert.True(Ficheros.EsLoQueDice(".pdf", Texto("%PDF-1.7 ...")));
        Assert.False(Ficheros.EsLoQueDice(".pdf", Texto("MZ esto es un programa")));
        Assert.True(Ficheros.EsLoQueDice(".docx", Zip("word/document.xml")));
        Assert.False(Ficheros.EsLoQueDice(".docx", Zip("xl/workbook.xml")));
        Assert.False(Ficheros.EsLoQueDice(".docx", Texto("PK roto")));
        Assert.True(Ficheros.EsLoQueDice(".zip", Zip("lo_que_sea.bin")));
        Assert.True(Ficheros.EsLoQueDice(".csv", Texto("Año;Importe\n2026;3,5")));
        Assert.False(Ficheros.EsLoQueDice(".txt", new MemoryStream([65, 0, 66])));
        Assert.False(Ficheros.EsLoQueDice(".png", Texto("GIF89a")));
        Assert.True(Ficheros.EsLoQueDice(".gif", Texto("GIF89a")));
    }

    [Fact]
    public void Comprobarlo_no_gasta_el_contenido()
    {
        using var zip = Zip("word/document.xml");
        Ficheros.ComprobarDocumento("contrato.docx", zip.Length, zip);
        Assert.Equal(0, zip.Position);
    }

    [Theory]
    [InlineData("factura.pdf", 0, "vacío")]
    [InlineData("factura.pdf", 11 * 1024 * 1024, "10 MB")]
    [InlineData("factura.exe", 5, "no se puede subir")]
    [InlineData("factura.pdf", 5, "dañado")]
    public void Un_documento_que_no_vale_dice_por_que(string nombre, long tamano, string mensaje)
    {
        var e = Assert.Throws<ExcepcionNegocio>(() => Ficheros.ComprobarDocumento(nombre, tamano, Texto("hola")));
        Assert.Equal(400, e.Estado);
        Assert.Contains(mensaje, e.Message);
    }

    [Fact]
    public void Un_correo_lleva_cualquier_fichero_menos_programas()
    {
        Ficheros.ComprobarAdjunto("planos.dwg", Texto("AC1032"));
        Assert.Throws<ExcepcionNegocio>(() => Ficheros.ComprobarAdjunto("instalar.bat", Texto("del *")));
        Assert.Throws<ExcepcionNegocio>(() => Ficheros.ComprobarAdjunto("foto.raw", Texto("MZ...")));
        Assert.Throws<ExcepcionNegocio>(() => Ficheros.ComprobarAdjunto("foto.png", Texto("no es una foto")));
    }

    [Theory]
    [InlineData("documentos/d2/../../claves")]
    [InlineData("..")]
    [InlineData("documentos\\..\\x")]
    [InlineData("")]
    public void Una_ruta_no_sale_de_la_carpeta_de_ficheros(string ruta) =>
        Assert.Throws<InvalidOperationException>(() => AlmacenAdjuntos.Segura(ruta));

    [Fact]
    public void Las_rutas_normales_valen() => Assert.Equal("documentos/d2/Facturas 2026/a..b.pdf", AlmacenAdjuntos.Segura("documentos/d2/Facturas 2026/a..b.pdf"));
}

public class FacturaPdfTests
{
    private static readonly EmisorFactura Emisor = new("amaSón", "B28000016", "Calle 1", "a@b.es", "910000000");

    private static Factura Buena() => new()
    {
        Numero = "FAC-1", FechaEmision = new DateOnly(2026, 12, 17), BaseImponible = 10, Iva = 2.10m, Total = 12.10m, FormaPago = "tarjeta", Estado = "pendiente",
        IdClienteNavigation = new Cliente { Nombre = "Lucía", NifCif = "12345678Z", Email = "l@example.com" },
        IdAlbaranNavigation = new Albaran { Numero = "ALB-1" },
        LineaFactura = { new LineaFactura { Concepto = "Cajas", Cantidad = 2, PrecioUnitario = 5, IvaPorcentaje = 21, Importe = 10 } },
    };

    [Fact]
    public void Una_factura_que_cuadra_se_hace_en_pdf() =>
        Assert.Equal("%PDF", Encoding.ASCII.GetString(FacturaPdf.Generar(Buena(), Emisor), 0, 4));

    [Fact]
    public void Si_falta_algo_o_no_cuadra_no_hay_pdf()
    {
        void Falla(string mensaje, Action<Factura> cambio, EmisorFactura? emisor = null)
        {
            var f = Buena();
            cambio(f);
            var e = Assert.Throws<ExcepcionNegocio>(() => FacturaPdf.Generar(f, emisor ?? Emisor));
            Assert.Equal(409, e.Estado);
            Assert.Contains(mensaje, e.Message);
        }
        Falla("ninguna línea", f => f.LineaFactura.Clear());
        Falla("base imponible", f => f.BaseImponible = 11);
        Falla("no suman el total", f => f.Total = 13);
        Falla("IVA no coincide", f => { f.Iva = 1; f.Total = 11; });
        Falla("NIF", f => f.IdClienteNavigation.NifCif = " ");
        Falla("CIF de la empresa", _ => { }, Emisor with { Cif = "" });
    }
}

public sealed class ValidacionApiTests : IDisposable
{
    private readonly ApiEnMemoria api = new ApiEnMemoria().Sembrar();
    public void Dispose() => api.Dispose();

    [Theory]
    [InlineData("600 123 456", true)]
    [InlineData("+34 600123456", true)]
    [InlineData("12345", false)]
    [InlineData("llámame", false)]
    public void Telefono(string valor, bool esperado) => Assert.Equal(esperado, Validaciones.EsTelefono(valor));

    [Theory]
    [InlineData("28013", true)]
    [InlineData("52001", true)]
    [InlineData("53000", false)]
    [InlineData("00100", false)]
    [InlineData("2801", false)]
    public void Codigo_postal(string valor, bool esperado) => Assert.Equal(esperado, Validaciones.EsCodigoPostal(valor));

    [Fact]
    public async Task Un_informe_no_se_guarda_vacio_ni_con_dias_por_llegar()
    {
        using var bd = api.Bd();
        var informes = new ServicioInformes(bd);
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        async Task<int> Estado(DateOnly desde, DateOnly hasta) =>
            (await Assert.ThrowsAsync<ExcepcionNegocio>(() => informes.GenerarAsync(ApiEnMemoria.UsuarioEmpleado, new("historial_pedidos", desde, hasta)))).Estado;

        Assert.Equal(400, await Estado(hoy, hoy.AddDays(1)));
        Assert.Equal(400, await Estado(hoy, hoy.AddDays(-1)));
        Assert.Equal(409, await Estado(hoy.AddDays(-2), hoy));
        Assert.Empty(bd.Informe);

        bd.Pedido.Add(new Pedido { IdCliente = 1, Tipo = "compra", Canal = "web", Estado = "pendiente", FormaPago = "tarjeta", Fecha = DateTime.Now, Total = 12 });
        await bd.SaveChangesAsync();
        Assert.True(await informes.GenerarAsync(ApiEnMemoria.UsuarioEmpleado, new("historial_pedidos", hoy.AddDays(-2), hoy)) > 0);
    }

    [Fact]
    public async Task Una_ficha_no_admite_un_telefono_que_no_lo_es()
    {
        using var bd = api.Bd();
        var fichas = new ServicioFichas(bd);
        var e = await Assert.ThrowsAsync<ExcepcionNegocio>(() => fichas.CrearEmpresaAsync(new("Transportes", "B28000016", null, "no tengo")));
        Assert.Contains("teléfono", e.Message);
        Assert.True(await fichas.CrearEmpresaAsync(new("Transportes", "B28000016", null, "910 000 000")) > 0);
    }

    [Fact]
    public async Task Un_dato_con_otro_formato_da_un_error_que_se_entiende()
    {
        var r = await api.CreateClient().PostAsync("/api/auth/login", new StringContent("{\"usuario\": 5}", Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        Assert.StartsWith("Revisa los datos", (await r.Content.ReadFromJsonAsync<ProblemDetails>())!.Title);
    }
}
