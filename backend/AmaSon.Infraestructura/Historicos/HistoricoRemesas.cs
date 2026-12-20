using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AmaSon.Infraestructura.Historicos;

public sealed record ReciboRemesa(string Titular, decimal Importe, string Concepto);

/// <param name="Recibos">Los que encajan con la búsqueda, o todos si no se busca nada.</param>
public sealed record Remesa(string Id, DateTime Creada, DateOnly Cobro, decimal Total, List<ReciboRemesa> Recibos);

/// <summary>
/// Guarda los ficheros de recibos para el banco en BaseX, una base de datos nativa XML, y busca dentro de ellos con XQuery.
/// Se habla con ella por su API REST. Es opcional: sin BaseX:Url, la aplicación funciona igual.
/// </summary>
public sealed partial class HistoricoRemesas
{
    private static readonly XNamespace Rest = "http://basex.org/rest";
    private readonly HttpClient http;
    private readonly ILogger<HistoricoRemesas> log;
    private readonly string coleccion;

    public HistoricoRemesas(HttpClient http, IConfiguration config, ILogger<HistoricoRemesas> log)
    {
        this.http = http;
        this.log = log;
        coleccion = config["BaseX:Coleccion"] ?? "remesas";
        if (config["BaseX:Url"] is not { Length: > 0 } url) return;
        http.BaseAddress = new Uri(url.TrimEnd('/') + "/rest/");
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes("admin:" + config["BaseX:Password"])));
    }

    public bool Configurado => http.BaseAddress is not null;

    /// <summary>Nunca falla: los recibos ya están preparados. Si no se ha podido guardar, devuelve false y lo apunta en el registro.</summary>
    public async Task<bool> GuardarAsync(string xml, CancellationToken ct = default)
    {
        if (!Configurado) return false;
        try
        {
            var id = XDocument.Parse(xml).Descendants().First(e => e.Name.LocalName == "MsgId").Value;
            if (!EsId(id)) throw new FormatException("El fichero no lleva un identificador de amaSón.");
            await ConsultarAsync("""
                declare variable $bd external; declare variable $ruta external; declare variable $xml external;
                if (db:exists($bd)) then db:put($bd, parse-xml($xml), $ruta) else db:create($bd, parse-xml($xml), $ruta)
                """, ct, ("ruta", id + ".xml"), ("xml", xml));
            return true;
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogWarning(e, "No se ha guardado en el histórico el fichero de recibos");
            return false;
        }
    }

    /// <summary>Las 50 remesas más recientes con algún recibo que lleve ese texto en el titular, el concepto o el IBAN.</summary>
    public async Task<List<Remesa>> BuscarAsync(string? texto, CancellationToken ct = default)
    {
        if (!Configurado) return [];
        // En el fichero los nombres van sin acentos, porque los bancos no los admiten
        var sinAcentos = string.Concat((texto ?? "").Trim().Normalize(NormalizationForm.FormD).Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark));
        var xml = await ConsultarAsync("""
            declare variable $bd external; declare variable $texto external;
            <remesas>{ subsequence(
              for $d in (if (db:exists($bd)) then db:get($bd) else ())
              let $recibos := $d//*:DrctDbtTxInf[contains(
                lower-case(string-join((*:Dbtr/*:Nm, *:RmtInf/*:Ustrd, *:DbtrAcct//*:IBAN), ' ')), lower-case($texto))]
              where exists($recibos)
              order by string($d//*:CreDtTm) descending
              return <remesa id="{ $d//*:MsgId }" creada="{ $d//*:CreDtTm }" cobro="{ $d//*:ReqdColltnDt }" total="{ $d//*:GrpHdr/*:CtrlSum }">{
                for $r in $recibos return <recibo titular="{ $r/*:Dbtr/*:Nm }" importe="{ $r/*:InstdAmt }" concepto="{ $r/*:RmtInf/*:Ustrd }"/>
              }</remesa>, 1, 50)
            }</remesas>
            """, ct, ("texto", sinAcentos));
        static decimal Importe(XAttribute? a) => decimal.Parse(a!.Value, CultureInfo.InvariantCulture);
        return XElement.Parse(xml).Elements("remesa").Select(r => new Remesa(r.Attribute("id")!.Value,
            DateTime.Parse(r.Attribute("creada")!.Value, CultureInfo.InvariantCulture), DateOnly.Parse(r.Attribute("cobro")!.Value, CultureInfo.InvariantCulture),
            Importe(r.Attribute("total")), r.Elements("recibo").Select(x =>
                new ReciboRemesa(x.Attribute("titular")!.Value, Importe(x.Attribute("importe")), x.Attribute("concepto")!.Value)).ToList())).ToList();
    }

    /// <summary>El fichero entero, para volver a descargarlo; null si no está.</summary>
    public async Task<string?> LeerAsync(string id, CancellationToken ct = default)
    {
        if (!Configurado || !EsId(id)) return null;
        // Con un GET, BaseX contesta 200 y una lista vacía si el fichero no está
        var xml = await ConsultarAsync("""
            declare variable $bd external; declare variable $ruta external;
            if (db:exists($bd, $ruta)) then db:get($bd, $ruta) else ()
            """, ct, ("ruta", id + ".xml"));
        return xml.Length == 0 ? null : "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + xml;
    }

    /// <summary>Los datos van siempre como variables, nunca dentro de la consulta: así nadie puede colar XQuery en una búsqueda.</summary>
    private async Task<string> ConsultarAsync(string xquery, CancellationToken ct, params (string Nombre, string Valor)[] variables)
    {
        var cuerpo = new XElement(Rest + "query", new XElement(Rest + "text", xquery),
            variables.Prepend(("bd", coleccion)).Select(v => new XElement(Rest + "variable", new XAttribute("name", v.Item1), new XAttribute("value", v.Item2))));
        using var r = await EnviarAsync(() => http.PostAsync("", new StringContent(cuerpo.ToString(SaveOptions.DisableFormatting), Encoding.UTF8, "application/xml"), ct), ct);
        return await r.Content.ReadAsStringAsync(ct);
    }

    private static async Task<HttpResponseMessage> EnviarAsync(Func<Task<HttpResponseMessage>> enviar, CancellationToken ct)
    {
        try
        {
            var r = await enviar();
            if (r.IsSuccessStatusCode) return r;
            using (r) throw new HttpRequestException($"BaseX ha contestado {(int)r.StatusCode}: {await r.Content.ReadAsStringAsync(ct)}", null, r.StatusCode);
        }
        catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException && !ct.IsCancellationRequested) { throw new HistoricoNoDisponibleException(e); }
    }

    private static bool EsId(string id) => Identificador().IsMatch(id);

    [GeneratedRegex(@"\AAMASON-[0-9]{14}\z")]
    private static partial Regex Identificador();
}
