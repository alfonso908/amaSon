using System.Globalization;
using AmaSon.Dominio.Entidades;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ZXing;
using ZXing.QrCode;

namespace AmaSon.Aplicacion.Logistica;

/// <summary>La etiqueta que el cliente imprime y pega en el paquete que devuelve: el QR, de quién viene y a qué almacén va.</summary>
public static class EtiquetaDevolucionPdf
{
    private const string Verde = "#0F3D2E", Texto = "#16241D", Secundario = "#5A6B62";
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    static EtiquetaDevolucionPdf() => QuestPDF.Settings.License = LicenseType.Community;

    /// <param name="d">Con su paquete.</param>
    public static byte[] Generar(Devolucion d, string almacen)
    {
        var p = d.IdPaqueteNavigation;
        var como = p.FechaRecogida is { } dia
            ? $"Lo recoge un repartidor el {dia.ToString("d 'de' MMMM", Es)}, {(p.FranjaRecogida == "tarde" ? "por la tarde" : "por la mañana")}"
            : "Se entrega en un punto de recogida amaSón";
        return Document.Create(doc => doc.Page(pagina =>
        {
            pagina.Size(PageSizes.A5);
            pagina.Margin(28);
            pagina.DefaultTextStyle(t => t.FontSize(11).FontColor(Texto));
            pagina.Content().Border(1.5f).BorderColor(Verde).Padding(18).Column(c =>
            {
                c.Spacing(12);
                c.Item().Row(f =>
                {
                    f.RelativeItem().Text("amaSón").FontSize(20).Bold().FontColor(Verde);
                    f.AutoItem().AlignMiddle().Text("Devolución").FontSize(15).Bold();
                });
                c.Item().LineHorizontal(1).LineColor(Verde);
                c.Item().AlignCenter().Width(170).Height(170).Svg(QrSvg(p.CodigoQr));
                c.Item().AlignCenter().Text(p.NumeroSeguimiento).FontSize(18).Bold();
                c.Item().LineHorizontal(1).LineColor(Verde);
                Dato(c, "Para", "amaSón, devoluciones", almacen);
                Dato(c, "De", p.NombreDestinatario, $"{p.DireccionDestino}, {p.CpDestino}");
                Dato(c, "Cómo vuelve", como, $"Pedido {p.IdPedido}. Solicitada el {d.FechaSolicitud.ToString("dd/MM/yyyy", Es)}");
            });
            pagina.Footer().PaddingTop(8).Text("Pega esta etiqueta en el paquete, encima de la anterior, con el código QR a la vista.").FontSize(9).FontColor(Secundario);
        })).GeneratePdf();
    }

    private static void Dato(ColumnDescriptor c, string titulo, string principal, string detalle) => c.Item().Row(f =>
    {
        f.ConstantItem(80).Text(titulo).FontColor(Secundario);
        f.RelativeItem().Column(x =>
        {
            x.Item().Text(principal).Bold();
            x.Item().Text(detalle);
        });
    });

    /// <summary>El QR dibujado con un cuadrado por módulo, con su margen blanco de 4 módulos.</summary>
    public static string QrSvg(string texto)
    {
        var m = new QRCodeWriter().encode(texto, BarcodeFormat.QR_CODE, 0, 0);
        var trazo = new System.Text.StringBuilder();
        for (var y = 0; y < m.Height; y++)
            for (var x = 0; x < m.Width; x++)
                if (m[x, y]) trazo.Append(CultureInfo.InvariantCulture, $"M{x} {y}h1v1h-1z");
        return $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {m.Width} {m.Height}\"><path d=\"{trazo}\" fill=\"#000000\"/></svg>";
    }
}
