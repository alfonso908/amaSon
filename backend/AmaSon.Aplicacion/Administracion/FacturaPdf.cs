using System.Globalization;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AmaSon.Aplicacion.Administracion;

/// <summary>Datos de amaSón que salen en la cabecera de la factura (empresa propia y configuración).</summary>
public sealed record EmisorFactura(string Nombre, string Cif, string? Direccion, string? Email, string? Telefono);

/// <summary>PDF de una factura con QuestPDF (licencia Community). Colores de la marca y sin imágenes.</summary>
public static class FacturaPdf
{
    private const string Verde = "#0F3D2E", Texto = "#16241D", Secundario = "#5A6B62", Borde = "#E2E8DE", Fondo = "#F3F6EF";
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    static FacturaPdf() => QuestPDF.Settings.License = LicenseType.Community;

    private static string Euros(decimal v) => v.ToString("#,##0.00 €", Es);
    private static string Fecha(DateOnly d) => d.ToString("dd/MM/yyyy", Es);

    private static readonly Dictionary<string, string> FormasPago = new()
    {
        ["tarjeta"] = "Tarjeta", ["efectivo"] = "Efectivo", ["plazos"] = "A plazos",
        ["fecha_indicada"] = "En la fecha indicada", ["fraccionado"] = "Fraccionado",
    };

    /// <summary>
    /// Qué le falta o qué no cuadra en la factura, o null si se puede hacer el PDF. Una factura es un documento legal:
    /// es mejor no darla que darla sin CIF, sin líneas o con un total que no sale de ellas.
    /// </summary>
    public static string? Problema(Factura f, EmisorFactura emisor)
    {
        if (string.IsNullOrWhiteSpace(emisor.Nombre) || string.IsNullOrWhiteSpace(emisor.Cif))
            return "Falta el nombre o el CIF de la empresa propia. Complétalos en Empresas.";
        if (string.IsNullOrWhiteSpace(f.IdClienteNavigation?.Nombre) || string.IsNullOrWhiteSpace(f.IdClienteNavigation.NifCif))
            return "Al cliente le falta el nombre o el NIF. Complétalos en su ficha.";
        if (string.IsNullOrWhiteSpace(f.Numero)) return "La factura no tiene número.";
        if (f.LineaFactura.Count == 0) return "La factura no tiene ninguna línea.";
        if (f.LineaFactura.Sum(l => l.Importe) != f.BaseImponible) return "La suma de las líneas no coincide con la base imponible.";
        if (f.BaseImponible + f.Iva != f.Total) return "La base imponible y el IVA no suman el total.";
        // Redondeando línea a línea o al final puede bailar un céntimo por línea
        var iva = f.LineaFactura.Sum(l => l.Importe * l.IvaPorcentaje / 100);
        return Math.Abs(iva - f.Iva) > 0.01m * f.LineaFactura.Count ? "El IVA no coincide con el de las líneas." : null;
    }

    public static byte[] Generar(Factura f, EmisorFactura emisor)
    {
        if (Problema(f, emisor) is { } problema)
            throw new ExcepcionNegocio(409, $"No se puede hacer el PDF de la factura {f.Numero}. {problema}");
        var c = f.IdClienteNavigation;
        var lineas = f.LineaFactura.OrderBy(l => l.IdProducto is null).ThenBy(l => l.IdLineaFactura).ToList();

        return Document.Create(doc => doc.Page(p =>
        {
            p.Size(PageSizes.A4);
            p.Margin(40);
            p.DefaultTextStyle(t => t.FontSize(10).FontColor(Texto));

            p.Header().PaddingBottom(20).Row(fila =>
            {
                fila.RelativeItem().Column(col =>
                {
                    col.Item().Text(emisor.Nombre).FontSize(18).Bold().FontColor(Verde);
                    col.Item().Text($"CIF {emisor.Cif}").FontColor(Secundario);
                    if (emisor.Direccion is { } d) col.Item().Text(d).FontColor(Secundario);
                    var contacto = string.Join("  ", new[] { emisor.Email, emisor.Telefono }.Where(x => !string.IsNullOrWhiteSpace(x)));
                    if (contacto.Length > 0) col.Item().Text(contacto).FontColor(Secundario);
                });
                fila.ConstantItem(200).AlignRight().Column(col =>
                {
                    col.Item().AlignRight().Text("Factura").FontSize(20).Bold();
                    col.Item().AlignRight().Text(f.Numero).FontSize(12).Bold().FontColor(Verde);
                    col.Item().AlignRight().Text($"Fecha: {Fecha(f.FechaEmision)}");
                    if (f.FechaVencimiento is { } v) col.Item().AlignRight().Text($"Vence: {Fecha(v)}");
                    col.Item().AlignRight().Text($"Albarán: {f.IdAlbaranNavigation.Numero}").FontColor(Secundario);
                });
            });

            p.Content().Column(col =>
            {
                col.Spacing(16);
                col.Item().Background(Fondo).Padding(12).Column(cli =>
                {
                    cli.Item().Text("Cliente").FontColor(Secundario);
                    cli.Item().Text(c.Nombre).Bold();
                    cli.Item().Text($"NIF/CIF {c.NifCif}");
                    var dir = string.Join(", ", new[] { c.Direccion, string.Join(" ", new[] { c.CodigoPostal, c.Ciudad }.Where(x => !string.IsNullOrWhiteSpace(x))) }
                        .Where(x => !string.IsNullOrWhiteSpace(x)));
                    if (dir.Length > 0) cli.Item().Text(dir);
                    cli.Item().Text(c.Email).FontColor(Secundario);
                });

                col.Item().Table(t =>
                {
                    t.ColumnsDefinition(cd =>
                    {
                        cd.RelativeColumn(5);
                        cd.RelativeColumn(1.2f);
                        cd.RelativeColumn(1.8f);
                        cd.RelativeColumn(1.2f);
                        cd.RelativeColumn(2);
                    });
                    t.Header(h =>
                    {
                        foreach (var (titulo, derecha) in new[] { ("Concepto", false), ("Cant.", true), ("Precio", true), ("IVA", true), ("Importe", true) })
                        {
                            var celda = h.Cell().Background(Verde).PaddingVertical(6).PaddingHorizontal(6);
                            (derecha ? celda.AlignRight() : celda).Text(titulo).FontColor(Colors.White).Bold();
                        }
                    });
                    foreach (var l in lineas)
                    {
                        static IContainer Celda(IContainer x) => x.BorderBottom(1).BorderColor(Borde).PaddingVertical(6).PaddingHorizontal(6);
                        t.Cell().Element(Celda).Text(l.Concepto);
                        t.Cell().Element(Celda).AlignRight().Text(l.Cantidad.ToString("0.##", Es));
                        t.Cell().Element(Celda).AlignRight().Text(Euros(l.PrecioUnitario));
                        t.Cell().Element(Celda).AlignRight().Text(l.IvaPorcentaje.ToString("0.##", Es) + " %");
                        t.Cell().Element(Celda).AlignRight().Text(Euros(l.Importe));
                    }
                });

                col.Item().AlignRight().Width(220).Column(tot =>
                {
                    void Fila(string etiqueta, string valor, bool fuerte = false) => tot.Item().Row(r =>
                    {
                        var e = r.RelativeItem().Text(etiqueta);
                        var v = r.RelativeItem().AlignRight().Text(valor);
                        if (fuerte) { e.Bold().FontSize(12); v.Bold().FontSize(12).FontColor(Verde); }
                    });
                    Fila("Base imponible", Euros(f.BaseImponible));
                    Fila("IVA", Euros(f.Iva));
                    Fila("Total", Euros(f.Total), true);
                });

                col.Item().Text(t =>
                {
                    t.Span("Forma de pago: ").FontColor(Secundario);
                    t.Span(FormasPago.GetValueOrDefault(f.FormaPago, f.FormaPago));
                    if (f.Estado == "anulada") t.Span("   ANULADA").Bold().FontColor("#9B2C1F");
                });
            });

            p.Footer().AlignCenter().Text(t =>
            {
                t.Span("Página ").FontColor(Secundario);
                t.CurrentPageNumber().FontColor(Secundario);
                t.Span(" de ").FontColor(Secundario);
                t.TotalPages().FontColor(Secundario);
            });
        })).GeneratePdf();
    }
}
