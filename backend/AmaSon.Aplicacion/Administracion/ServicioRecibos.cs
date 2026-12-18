using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AmaSon.Aplicacion.Comun;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.EntityFrameworkCore;

namespace AmaSon.Aplicacion.Administracion;

/// <param name="SinCuenta">Empresas con envíos por cobrar que no han dado su cuenta: no van en el fichero.</param>
public sealed record RecibosPrevios(int Empresas, int Envios, decimal Total, List<string> SinCuenta);

public sealed record FicheroRecibos(string Nombre, string Xml);

public sealed record PeticionRecibos(DateOnly Fecha);

/// <summary>Un recibo: todo lo que se cobra a una empresa en una remesa.</summary>
public sealed record Recibo(int IdCliente, string Titular, string Iban, DateOnly FechaMandato, decimal Importe, string Concepto);

/// <summary>
/// Recibos a las empresas por los envíos cargados a su cuenta. amaSón no habla con el banco: prepara el fichero de adeudos
/// SEPA (pain.008.001.02, esquema CORE) que la oficina sube a la banca electrónica. Al prepararlo, los envíos quedan
/// cobrados, para que la empresa no los pague además con tarjeta ni salgan en otro fichero; si el banco devuelve un recibo
/// o el fichero se pierde, se vuelven a dejar pendientes.
/// </summary>
public sealed partial class ServicioRecibos(AmasonContext bd)
{
    private const int DiasMaximos = 30;
    private static DateOnly Hoy => DateOnly.FromDateTime(DateTime.Today);

    public async Task<RecibosPrevios> PreverAsync(DateOnly fecha, CancellationToken ct = default)
    {
        Comprobar(fecha);
        var pagos = await PorCobrar(fecha).AsNoTracking()
            .Select(p => new { p.Importe, Cliente = p.IdPedidoNavigation!.IdClienteNavigation })
            .Select(p => new { p.Importe, p.Cliente.IdCliente, p.Cliente.Nombre, ConCuenta = p.Cliente.Iban != null && p.Cliente.FechaMandato != null })
            .ToListAsync(ct);
        var con = pagos.Where(p => p.ConCuenta).ToList();
        return new RecibosPrevios(con.Select(p => p.IdCliente).Distinct().Count(), con.Count, con.Sum(p => p.Importe),
            pagos.Where(p => !p.ConCuenta).Select(p => p.Nombre).Distinct().Order().ToList());
    }

    public async Task<FicheroRecibos> GenerarAsync(DateOnly fecha, CancellationToken ct = default)
    {
        Comprobar(fecha);
        var ajustes = await bd.Configuracion.AsNoTracking().Where(c => c.Clave == "sepa_iban" || c.Clave == "sepa_identificador")
            .ToDictionaryAsync(c => c.Clave, c => c.Valor, ct);
        var iban = ajustes.GetValueOrDefault("sepa_iban");
        var identificador = ajustes.GetValueOrDefault("sepa_identificador");
        if (!Iban.EsValido(iban) || !EsIdentificador(identificador))
            throw new ExcepcionNegocio(409, "Faltan los datos de amaSón para el banco. Rellena sepa_iban y sepa_identificador en Ajustes.");
        var titular = await bd.Empresa.AsNoTracking().Where(e => e.Tipo == "propia").Select(e => e.Nombre).FirstAsync(ct);

        await using var transaccion = bd.Database.CurrentTransaction is null ? await bd.Database.BeginTransactionAsync(ct) : null;
        var pagos = await PorCobrar(fecha).AsNoTracking()
            .Where(p => p.IdPedidoNavigation!.IdClienteNavigation.Iban != null && p.IdPedidoNavigation.IdClienteNavigation.FechaMandato != null)
            .Select(p => new { p.IdPago, p.Importe, IdPedido = p.IdPedido!.Value, Cliente = p.IdPedidoNavigation!.IdClienteNavigation })
            .ToListAsync(ct);
        if (pagos.Count == 0) throw new ExcepcionNegocio(409, "No hay ningún recibo que cobrar en esa fecha.");

        // Todos con la misma hora: es lo que une los envíos de un recibo si el banco lo devuelve
        var ahora = DateTime.Now;
        ahora = ahora.AddTicks(-(ahora.Ticks % TimeSpan.TicksPerSecond));
        var ids = pagos.Select(p => p.IdPago).ToList();
        var cobrados = await bd.Pago.Where(p => ids.Contains(p.IdPago) && p.Estado == "pendiente")
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Estado, "pagado").SetProperty(p => p.Fecha, ahora), ct);
        if (cobrados != ids.Count) throw new ExcepcionNegocio(409, "Alguno de los envíos se acaba de cobrar. Vuelve a intentarlo.");
        foreach (var id in pagos.Select(p => p.IdPedido)) await Cobros.CerrarFacturaSiPagadaAsync(bd, id, ct);

        var recibos = pagos.GroupBy(p => p.Cliente.IdCliente).OrderBy(g => g.Key).Select(g =>
        {
            var c = g.First().Cliente;
            return new Recibo(c.IdCliente, c.Nombre, c.Iban!, c.FechaMandato!.Value, g.Sum(p => p.Importe),
                "amaSon envios, pedidos " + string.Join(" ", g.Select(p => p.IdPedido).Order()));
        }).ToList();
        var xml = Xml($"AMASON-{ahora:yyyyMMddHHmmss}", ahora, fecha, titular, iban!, identificador!, recibos);
        if (transaccion is not null) await transaccion.CommitAsync(ct);
        return new FicheroRecibos($"recibos-{fecha:yyyy-MM-dd}.xml", xml);
    }

    /// <summary>El banco ha devuelto el recibo (o no llegó a cobrarse): todos sus envíos vuelven a estar por pagar.</summary>
    public async Task DevolverAsync(int idPago, CancellationToken ct = default)
    {
        var p = await bd.Pago.Include(x => x.IdPedidoNavigation).FirstOrDefaultAsync(x => x.IdPago == idPago, ct)
                ?? throw new ExcepcionNegocio(404, "No se ha encontrado ese pago.");
        if (!PuedeDevolver(p)) throw new ExcepcionNegocio(409, "Solo se pueden devolver los recibos de envíos ya cobrados por el banco.");
        var idCliente = p.IdPedidoNavigation!.IdCliente;
        var delRecibo = await bd.Pago.Where(x => x.Fecha == p.Fecha && x.Estado == "pagado" && x.Metodo == "transferencia"
            && x.IdPedidoNavigation!.Tipo == "envio" && x.IdPedidoNavigation.Estado != "cancelado" && x.IdPedidoNavigation.IdCliente == idCliente).ToListAsync(ct);
        foreach (var x in delRecibo) x.Estado = "pendiente";
        var pedidos = delRecibo.Select(x => x.IdPedido).ToList();
        foreach (var f in await bd.Factura.Where(f => f.Estado == "pagada" && pedidos.Contains(f.IdAlbaranNavigation.IdPedido)).ToListAsync(ct))
            f.Estado = "pendiente";
        await bd.SaveChangesAsync(ct);
    }

    internal static bool PuedeDevolver(Pago p) =>
        p is { Estado: "pagado", Metodo: "transferencia", IdPedidoNavigation: { Tipo: "envio", Estado: not "cancelado" } };

    /// <summary>Los envíos a cuenta que ya tocan en esa fecha, menos los que la empresa puede estar pagando ahora mismo con tarjeta.</summary>
    private IQueryable<Pago> PorCobrar(DateOnly fecha)
    {
        var reciente = DateTime.Now.AddHours(-1);
        return bd.Pago.Where(p => p.Estado == "pendiente" && p.Metodo == "transferencia" && p.FechaPrevista <= fecha
            && p.IdPedidoNavigation!.Tipo == "envio" && p.IdPedidoNavigation.Estado != "cancelado"
            && p.IdPedidoNavigation.IdClienteNavigation.Tipo == "empresa"
            && !p.TransaccionRedsys.Any(t => t.Estado == "iniciada" && t.Fecha > reciente));
    }

    private static void Comprobar(DateOnly fecha)
    {
        if (fecha <= Hoy || fecha > Hoy.AddDays(DiasMaximos))
            throw new ExcepcionNegocio(400, $"Elige una fecha de cobro desde mañana y hasta dentro de {DiasMaximos} días.");
    }

    /// <summary>ES, dos cifras de control, tres del sufijo y el CIF: el control se calcula como en un IBAN, sin contar el sufijo.</summary>
    public static bool EsIdentificador(string? v) =>
        v is not null && Identificador().IsMatch(v) && Iban.Resto(v[7..] + v[..4]) == 1;

    public static string Xml(string mensaje, DateTime creado, DateOnly cobro, string titular, string iban, string identificador, IReadOnlyCollection<Recibo> recibos)
    {
        XNamespace n = "urn:iso:std:iso:20022:tech:xsd:pain.008.001.02";
        XElement E(string nombre, params object[] dentro) => new(n + nombre, dentro);
        string Importe(decimal d) => d.ToString("0.00", CultureInfo.InvariantCulture);
        // El BIC no hace falta en la zona SEPA: el banco lo saca del IBAN
        XElement SinBic(string nombre) => E(nombre, E("FinInstnId", E("Othr", E("Id", "NOTPROVIDED"))));
        var cuantos = recibos.Count.ToString(CultureInfo.InvariantCulture);
        var total = Importe(recibos.Sum(r => r.Importe));
        var documento = E("Document", E("CstmrDrctDbtInitn",
            E("GrpHdr", E("MsgId", mensaje), E("CreDtTm", creado.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture)), E("NbOfTxs", cuantos), E("CtrlSum", total),
                E("InitgPty", E("Nm", Limpio(titular, 70)), E("Id", E("OrgId", E("Othr", E("Id", identificador)))))),
            E("PmtInf", E("PmtInfId", mensaje), E("PmtMtd", "DD"), E("NbOfTxs", cuantos), E("CtrlSum", total),
                E("PmtTpInf", E("SvcLvl", E("Cd", "SEPA")), E("LclInstrm", E("Cd", "CORE")), E("SeqTp", "RCUR")),
                E("ReqdColltnDt", cobro.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                E("Cdtr", E("Nm", Limpio(titular, 70))), E("CdtrAcct", E("Id", E("IBAN", Iban.Limpio(iban)!))), SinBic("CdtrAgt"), E("ChrgBr", "SLEV"),
                E("CdtrSchmeId", E("Id", E("PrvtId", E("Othr", E("Id", identificador), E("SchmeNm", E("Prtry", "SEPA")))))),
                recibos.Select(r => E("DrctDbtTxInf",
                    E("PmtId", E("EndToEndId", $"{mensaje}-{r.IdCliente}")),
                    E("InstdAmt", new XAttribute("Ccy", "EUR"), Importe(r.Importe)),
                    E("DrctDbtTx", E("MndtRltdInf", E("MndtId", $"AMASON-{r.IdCliente}-{r.FechaMandato:yyyyMMdd}"), E("DtOfSgntr", r.FechaMandato.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)))),
                    SinBic("DbtrAgt"), E("Dbtr", E("Nm", Limpio(r.Titular, 70))), E("DbtrAcct", E("Id", E("IBAN", r.Iban))),
                    E("RmtInf", E("Ustrd", Limpio(r.Concepto, 140))))))));
        return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + documento;
    }

    /// <summary>Los bancos solo admiten letras sin acentos, cifras y unos pocos signos.</summary>
    private static string Limpio(string v, int maximo)
    {
        var sinAcentos = string.Concat(v.Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
        var limpio = NoAdmitido().Replace(sinAcentos, " ").Trim();
        return limpio.Length > maximo ? limpio[..maximo].TrimEnd() : limpio;
    }

    [GeneratedRegex(@"[^A-Za-z0-9/\-?:().,'+ ]")]
    private static partial Regex NoAdmitido();

    [GeneratedRegex(@"^ES[0-9]{2}[A-Z0-9]{3}[A-Z0-9]{9}$")]
    private static partial Regex Identificador();
}
