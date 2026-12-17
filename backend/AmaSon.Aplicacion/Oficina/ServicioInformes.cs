using System.Globalization;
using System.Text;

using System.Text.Json;
using System.Text.Json.Nodes;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Oficina;

public sealed record InformeVista(
    int Id, string Tipo, DateOnly Desde, DateOnly Hasta, int NumeroPedidos, decimal TotalVentas, string GeneradoPor, DateTime Fecha);

public sealed record FilaInforme(string Clave, string? Fecha, string? Cliente, string? Estado, decimal Importe);

public sealed record InformeDetalle(InformeVista Informe, List<FilaInforme> Filas);

public sealed record PeticionInforme(string? Tipo, DateOnly? Desde, DateOnly? Hasta);

/// <summary>
/// Informes guardados en informe. historial_pedidos: todos los pedidos hechos en esas fechas (también los cancelados).
/// historial_ventas: los que no se han cancelado, con lo vendido de cada producto. El contenido sigue el formato de los
/// datos de prueba: {"pedidos": [ids]} y {"por_producto": {"sku": importe}}.
/// </summary>
public sealed class ServicioInformes(AmasonContext bd)
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    public Task<List<InformeVista>> ListarAsync(CancellationToken ct = default) =>
        bd.Informe.AsNoTracking().OrderByDescending(i => i.FechaGeneracion).Take(200).Select(Vista()).ToListAsync(ct);

    public async Task<int> GenerarAsync(int yo, PeticionInforme p, CancellationToken ct = default)
    {
        if (p.Tipo is not ("historial_pedidos" or "historial_ventas")) throw new ExcepcionNegocio(400, "Elige el tipo de informe.");
        if (p.Desde is not { } desde || p.Hasta is not { } hasta) throw new ExcepcionNegocio(400, "Elige las dos fechas.");
        if (hasta < desde) throw new ExcepcionNegocio(400, "La fecha final no puede ser anterior a la inicial.");
        if (hasta.DayNumber - desde.DayNumber > 366) throw new ExcepcionNegocio(400, "Un informe puede abarcar como mucho un año.");
        // Un informe se queda guardado tal cual: con días por llegar estaría incompleto
        if (hasta > DateOnly.FromDateTime(DateTime.Today)) throw new ExcepcionNegocio(400, "La fecha final no puede ser futura.");

        var pedidos = bd.Pedido.AsNoTracking()
            .Where(x => x.Fecha >= desde.ToDateTime(TimeOnly.MinValue) && x.Fecha < hasta.AddDays(1).ToDateTime(TimeOnly.MinValue));
        if (p.Tipo == "historial_ventas") pedidos = pedidos.Where(x => x.Estado != "cancelado");
        var lista = await pedidos.OrderBy(x => x.IdPedido).Select(x => new { x.IdPedido, x.Total }).ToListAsync(ct);
        if (lista.Count == 0) throw new ExcepcionNegocio(409, "No hay pedidos en esas fechas, así que no se ha generado el informe.");

        JsonObject contenido;
        if (p.Tipo == "historial_pedidos")
            contenido = new JsonObject { ["pedidos"] = new JsonArray(lista.Select(x => (JsonNode)x.IdPedido).ToArray()) };
        else
        {
            var ids = lista.Select(x => x.IdPedido).ToList();
            var porProducto = await bd.LineaPedido.AsNoTracking().Where(l => ids.Contains(l.IdPedido))
                .GroupBy(l => l.IdProductoNavigation.Sku)
                .Select(g => new { Sku = g.Key, Importe = g.Sum(l => l.Cantidad * l.PrecioUnitario) })
                .OrderBy(g => g.Sku).ToListAsync(ct);
            var objeto = new JsonObject();
            foreach (var x in porProducto) objeto[x.Sku] = Math.Round(x.Importe, 2);
            contenido = new JsonObject { ["por_producto"] = objeto };
        }

        var informe = new Informe
        {
            Tipo = p.Tipo, FechaInicio = desde, FechaFin = hasta, NumeroPedidos = lista.Count,
            TotalVentas = lista.Sum(x => x.Total), Contenido = contenido.ToJsonString(), GeneradoPor = yo, FechaGeneracion = DateTime.Now
        };
        bd.Informe.Add(informe);
        await bd.SaveChangesAsync(ct);
        return informe.IdInforme;
    }

    public async Task<InformeDetalle> DetalleAsync(int id, CancellationToken ct = default)
    {
        var informe = await bd.Informe.AsNoTracking().Where(i => i.IdInforme == id).Select(Vista()).FirstOrDefaultAsync(ct)
            ?? throw new ExcepcionNegocio(404, "No existe ese informe.");
        var contenido = await bd.Informe.Where(i => i.IdInforme == id).Select(i => i.Contenido).FirstAsync(ct);
        try
        {
            return new InformeDetalle(informe, await FilasAsync(informe.Tipo, contenido, ct));
        }
        catch (Exception e) when (e is JsonException or FormatException || (e is InvalidOperationException && e.Source == "System.Text.Json"))
        {
            throw new ExcepcionNegocio(409, "Los datos guardados de este informe no se pueden leer. Genéralo otra vez con las mismas fechas.");
        }
    }

    private async Task<List<FilaInforme>> FilasAsync(string tipo, string? contenido, CancellationToken ct)
    {
        var json = string.IsNullOrEmpty(contenido) ? null : JsonNode.Parse(contenido);
        if (tipo == "historial_ventas")
            return (json?["por_producto"] as JsonObject ?? [])
                .Select(kv => new FilaInforme(kv.Key, null, null, null, kv.Value?.GetValue<decimal>() ?? 0)).ToList();

        var ids = (json?["pedidos"] as JsonArray ?? []).Select(n => n!.GetValue<int>()).ToList();
        var pedidos = await bd.Pedido.AsNoTracking().Where(x => ids.Contains(x.IdPedido)).OrderBy(x => x.IdPedido)
            .Select(x => new FilaInforme(x.IdPedido.ToString(), x.Fecha.ToString("yyyy-MM-dd HH:mm"), x.IdClienteNavigation.Nombre, x.Estado, x.Total))
            .ToListAsync(ct);
        return pedidos;
    }

    /// <summary>CSV con punto y coma y coma decimal (lo abre bien Excel en español), con BOM para los acentos.</summary>
    public async Task<(byte[] Datos, string Nombre)> CsvAsync(int id, CancellationToken ct = default)
    {
        var d = await DetalleAsync(id, ct);
        var i = d.Informe;
        var csv = new StringBuilder();
        csv.AppendLine(i.Tipo == "historial_ventas" ? "Producto;Importe" : "Pedido;Fecha;Cliente;Estado;Total");
        foreach (var f in d.Filas)
            csv.AppendLine(i.Tipo == "historial_ventas"
                ? $"{Campo(f.Clave)};{f.Importe.ToString("0.00", Es)}"
                : $"{Campo(f.Clave)};{Campo(f.Fecha)};{Campo(f.Cliente)};{Campo(f.Estado)};{f.Importe.ToString("0.00", Es)}");
        csv.AppendLine(i.Tipo == "historial_ventas"
            ? $"Total ({i.NumeroPedidos} pedidos);{i.TotalVentas.ToString("0.00", Es)}"
            : $"Total;;;{i.NumeroPedidos} pedidos;{i.TotalVentas.ToString("0.00", Es)}");
        var datos = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return (datos, $"{i.Tipo}_{i.Desde:yyyyMMdd}_{i.Hasta:yyyyMMdd}.csv");
    }

    /// <summary>Entre comillas si hace falta, y sin dejar que una hoja de cálculo lo tome como fórmula.</summary>
    public static string Campo(string? texto)
    {
        var t = texto ?? "";
        if (t.Length > 0 && "=+-@\t\r".Contains(t[0])) t = "'" + t;
        return t.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? "\"" + t.Replace("\"", "\"\"") + "\"" : t;
    }

    private static System.Linq.Expressions.Expression<Func<Informe, InformeVista>> Vista() => i => new InformeVista(
        i.IdInforme, i.Tipo, i.FechaInicio, i.FechaFin, i.NumeroPedidos, i.TotalVentas,
        i.GeneradoPorNavigation.Nombre + " " + i.GeneradoPorNavigation.Apellidos, i.FechaGeneracion);
}
