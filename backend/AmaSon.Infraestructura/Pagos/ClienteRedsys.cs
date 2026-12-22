using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace AmaSon.Infraestructura.Pagos;

/// <summary>Datos del comercio en REDSYS. La clave va en user-secrets o variables de entorno, nunca en Git.</summary>
public sealed class OpcionesRedsys
{
    public string CodigoComercio { get; set; } = "";
    public string Terminal { get; set; } = "1";
    public string Clave { get; set; } = "";
    public string Moneda { get; set; } = "978";   // euros
    public string UrlPago { get; set; } = "https://sis-t.redsys.es:25443/sis/realizarPago";
    public string UrlRest { get; set; } = "https://sis-t.redsys.es:25443/sis/rest/trataPeticionREST";
    /// <summary>Aviso servidor a servidor. En local REDSYS no llega, y basta con la vuelta del navegador (también firmada).</summary>
    public string? UrlNotificacion { get; set; }
    /// <summary>Pasarela de pruebas de la propia API, que se usa cuando no hay código de comercio ni clave.</summary>
    public string UrlSimulador { get; set; } = "/api/tienda/redsys/simulador";
}

/// <summary>Formulario que el navegador envía a REDSYS para pagar.</summary>
public sealed record FormularioRedsys(string Url, string Ds_SignatureVersion, string Ds_MerchantParameters, string Ds_Signature);

/// <summary>Respuesta de REDSYS ya comprobada: la firma es buena.</summary>
public sealed record RespuestaRedsys(string Orden, string? CodigoRespuesta, string? CodigoAutorizacion, string Json)
{
    /// <summary>Ds_Response de 0000 a 0099: pago autorizado; 0900: devolución o confirmación aceptada.</summary>
    public bool Autorizada => int.TryParse(CodigoRespuesta, out var c) && c is >= 0 and <= 99 or 900;
}

/// <summary>
/// Firma HMAC_SHA256_V1 de REDSYS: la clave del comercio se diversifica cifrando el número de pedido con 3DES
/// y con esa clave se calcula el HMAC-SHA256 de los parámetros en Base64.
/// </summary>
public class ClienteRedsys(IOptions<OpcionesRedsys> opciones, HttpClient http)
{
    private const string Version = "HMAC_SHA256_V1";
    private OpcionesRedsys O => opciones.Value;

    /// <summary>Clave de la pasarela simulada: nueva en cada arranque; no sale de este proceso ni va a Git.</summary>
    private static readonly string ClaveSimulada = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24));

    /// <summary>Sin código de comercio o sin clave se paga en la pasarela simulada de la propia API.</summary>
    public bool Simulado => string.IsNullOrWhiteSpace(O.Clave) || string.IsNullOrWhiteSpace(O.CodigoComercio);

    public void ComprobarConfiguracion(bool produccion)
    {
        if (produccion && Simulado)
            throw new InvalidOperationException("En producción hacen falta Redsys:CodigoComercio y Redsys:Clave (variables de entorno): sin ellos nadie pagaría de verdad.");
    }

    private string Clave => Simulado ? ClaveSimulada : O.Clave;
    private string Comercio => Simulado ? "000000000" : O.CodigoComercio;

    /// <param name="vuelta">Página de la web a la que vuelve el navegador al terminar.</param>
    public FormularioRedsys FormularioPago(string orden, decimal importe, string descripcion, string vuelta)
    {
        var parametros = new Dictionary<string, string>
        {
            ["DS_MERCHANT_AMOUNT"] = Centimos(importe),
            ["DS_MERCHANT_ORDER"] = orden,
            ["DS_MERCHANT_MERCHANTCODE"] = Comercio,
            ["DS_MERCHANT_CURRENCY"] = O.Moneda,
            ["DS_MERCHANT_TRANSACTIONTYPE"] = "0",
            ["DS_MERCHANT_TERMINAL"] = O.Terminal,
            ["DS_MERCHANT_PRODUCTDESCRIPTION"] = descripcion,
            ["DS_MERCHANT_MERCHANTNAME"] = "amaSón",
            ["DS_MERCHANT_URLOK"] = vuelta,
            ["DS_MERCHANT_URLKO"] = vuelta,
            ["DS_MERCHANT_CONSUMERLANGUAGE"] = "001",   // español
        };
        if (!string.IsNullOrWhiteSpace(O.UrlNotificacion))
            parametros["DS_MERCHANT_MERCHANTURL"] = O.UrlNotificacion;
        var (datos, firma) = Firmar(orden, parametros);
        return new FormularioRedsys(Simulado ? O.UrlSimulador : O.UrlPago, Version, datos, firma);
    }

    /// <summary>Comprueba la firma de una respuesta. Null si no es de REDSYS o la han cambiado.</summary>
    public RespuestaRedsys? Comprobar(string? version, string? parametrosBase64, string? firma)
    {
        if (version != Version || string.IsNullOrEmpty(parametrosBase64) || string.IsNullOrEmpty(firma)) return null;
        string json;
        Dictionary<string, JsonElement>? datos;
        try
        {
            json = Encoding.UTF8.GetString(Convert.FromBase64String(ABase64(parametrosBase64)));
            datos = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
        }
        catch (Exception e) when (e is FormatException or JsonException)
        {
            return null;
        }
        var orden = Valor(datos, "Ds_Order");
        if (orden is null) return null;
        var esperada = Hmac(orden, parametrosBase64);
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(ABase64(esperada)), Encoding.ASCII.GetBytes(ABase64(firma))))
            return null;
        return new RespuestaRedsys(orden, Valor(datos, "Ds_Response"), Valor(datos, "Ds_AuthorisationCode"), json);
    }

    /// <summary>Devuelve el dinero de un pago autorizado (operación 3, por la API REST de REDSYS).</summary>
    public virtual async Task<RespuestaRedsys> DevolverAsync(string orden, decimal importe, CancellationToken ct = default)
    {
        if (Simulado)
            return new RespuestaRedsys(orden, "0900", RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture),
                JsonSerializer.Serialize(new { Ds_Order = orden, Ds_Amount = Centimos(importe), Ds_Response = "0900", Simulado = true }));
        var (datos, firma) = Firmar(orden, new Dictionary<string, string>
        {
            ["DS_MERCHANT_AMOUNT"] = Centimos(importe),
            ["DS_MERCHANT_ORDER"] = orden,
            ["DS_MERCHANT_MERCHANTCODE"] = O.CodigoComercio,
            ["DS_MERCHANT_CURRENCY"] = O.Moneda,
            ["DS_MERCHANT_TRANSACTIONTYPE"] = "3",
            ["DS_MERCHANT_TERMINAL"] = O.Terminal,
        });
        using var respuesta = await http.PostAsJsonAsync(O.UrlRest,
            new { Ds_SignatureVersion = Version, Ds_MerchantParameters = datos, Ds_Signature = firma }, ct);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<Dictionary<string, JsonElement>>(ct);
        var comprobada = Comprobar(Valor(cuerpo, "Ds_SignatureVersion"), Valor(cuerpo, "Ds_MerchantParameters"), Valor(cuerpo, "Ds_Signature"));
        // Si REDSYS rechaza la petición, contesta solo con un código de error (errorCode) y sin firma
        return comprobada ?? new RespuestaRedsys(orden, Valor(cuerpo, "errorCode") ?? "error", null, JsonSerializer.Serialize(cuerpo));
    }

    /// <summary>Parámetros de un formulario de pago firmado por este comercio. Null si la firma no es buena.</summary>
    public Dictionary<string, string>? LeerPeticion(string? version, string? parametrosBase64, string? firma)
    {
        if (version != Version || string.IsNullOrEmpty(parametrosBase64) || string.IsNullOrEmpty(firma)) return null;
        Dictionary<string, string>? datos;
        try
        {
            datos = JsonSerializer.Deserialize<Dictionary<string, string>>(Encoding.UTF8.GetString(Convert.FromBase64String(ABase64(parametrosBase64))));
        }
        catch (Exception e) when (e is FormatException or JsonException)
        {
            return null;
        }
        if (datos is null || !datos.TryGetValue("DS_MERCHANT_ORDER", out var orden)) return null;
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hmac(orden, parametrosBase64)), Encoding.ASCII.GetBytes(ABase64(firma)))
            ? datos : null;
    }

    /// <summary>Respuesta firmada como la que da REDSYS al volver el navegador (para la pasarela simulada).</summary>
    public (string Datos, string Firma) RespuestaSimulada(Dictionary<string, string> peticion, string codigoRespuesta, string? autorizacion)
    {
        var orden = peticion["DS_MERCHANT_ORDER"];
        var datos = new Dictionary<string, string>
        {
            ["Ds_Date"] = DateTime.Now.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
            ["Ds_Hour"] = DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture),
            ["Ds_Amount"] = peticion.GetValueOrDefault("DS_MERCHANT_AMOUNT", "0"),
            ["Ds_Currency"] = peticion.GetValueOrDefault("DS_MERCHANT_CURRENCY", O.Moneda),
            ["Ds_Order"] = orden,
            ["Ds_MerchantCode"] = Comercio,
            ["Ds_Terminal"] = O.Terminal,
            ["Ds_Response"] = codigoRespuesta,
            ["Ds_TransactionType"] = "0",
            ["Ds_SecurePayment"] = "1",
            ["Ds_AuthorisationCode"] = autorizacion ?? "",
        };
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(datos)));
        return (base64, Hmac(orden, base64));
    }

    public static string Centimos(decimal importe) => ((long)Math.Round(importe * 100, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture);

    private (string Datos, string Firma) Firmar(string orden, Dictionary<string, string> parametros)
    {
        var datos = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(parametros)));
        return (datos, Hmac(orden, datos));
    }

    private string Hmac(string orden, string datosBase64)
    {
        using var tdes = TripleDES.Create();
        tdes.Key = Convert.FromBase64String(Clave);
        var bloque = new byte[(Encoding.UTF8.GetByteCount(orden) + 7) / 8 * 8];   // relleno con ceros hasta múltiplo de 8
        Encoding.UTF8.GetBytes(orden, bloque);
        var claveDiversificada = tdes.EncryptCbc(bloque, new byte[8], PaddingMode.None);
        return Convert.ToBase64String(HMACSHA256.HashData(claveDiversificada, Encoding.UTF8.GetBytes(datosBase64)));
    }

    /// <summary>REDSYS a veces usa Base64 "URL" (- y _ en lugar de + y /).</summary>
    private static string ABase64(string valor) => valor.Replace('-', '+').Replace('_', '/');

    private static string? Valor(Dictionary<string, JsonElement>? datos, string clave) =>
        datos is null ? null
        : datos.FirstOrDefault(d => string.Equals(d.Key, clave, StringComparison.OrdinalIgnoreCase)).Value switch
        {
            { ValueKind: JsonValueKind.String } v => v.GetString(),
            { ValueKind: JsonValueKind.Number } v => v.GetRawText(),
            _ => null,
        };
}
