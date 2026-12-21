using System.Globalization;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using AmaSon.Api.Middleware;
using AmaSon.Aplicacion.Tienda;
using AmaSon.Infraestructura.Pagos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AmaSon.Api.Controllers;

public sealed record PeticionPagoSimulado(
    string? Ds_SignatureVersion, string? Ds_MerchantParameters, string? Ds_Signature,
    string? Tarjeta, string? Caducidad, string? Cvv, string? Accion);

/// <summary>
/// Pasarela de pruebas que se comporta como el TPV de REDSYS cuando no hay código de comercio ni clave:
/// comprueba la firma del comercio, pide la tarjeta, avisa a la API (como la notificación) y vuelve a la web
/// con la respuesta firmada. No guarda los datos de la tarjeta.
/// </summary>
[ApiController]
[Route("api/tienda/redsys/simulador")]
[AllowAnonymous]
public sealed class RedsysSimuladoController(ClienteRedsys redsys, ServicioPedidos pedidos) : ControllerBase
{
    /// <summary>Tarjeta que el banco simulado siempre deniega, para probar un pago rechazado.</summary>
    public const string TarjetaDenegada = "4000000000000002";

    [HttpPost]
    [Consumes("application/x-www-form-urlencoded")]
    public IActionResult Abrir([FromForm] PeticionPagoSimulado p)
    {
        if (!redsys.Simulado) return NotFound();
        var peticion = redsys.LeerPeticion(p.Ds_SignatureVersion, p.Ds_MerchantParameters, p.Ds_Signature);
        return peticion is null ? Pagina(null, p, "La firma del comercio no es válida. Vuelve a la tienda y repite el pago.") : Pagina(peticion, p, null);
    }

    [HttpPost("pagar")]
    [Consumes("application/x-www-form-urlencoded")]
    [Accion("pago_simulado", "transaccion_redsys")]
    public async Task<IActionResult> Pagar([FromForm] PeticionPagoSimulado p, CancellationToken ct)
    {
        if (!redsys.Simulado) return NotFound();
        var peticion = redsys.LeerPeticion(p.Ds_SignatureVersion, p.Ds_MerchantParameters, p.Ds_Signature);
        if (peticion is null) return Pagina(null, p, "La firma del comercio no es válida. Vuelve a la tienda y repite el pago.");

        string codigo;
        string? autorizacion = null;
        if (p.Accion == "cancelar") codigo = "9915";   // el titular cancela el pago
        else
        {
            var tarjeta = new string((p.Tarjeta ?? "").Where(char.IsDigit).ToArray());
            var error = ErrorTarjeta(tarjeta, p.Caducidad, p.Cvv, DateTime.Today);
            if (error is not null) return Pagina(peticion, p, error);
            if (tarjeta == TarjetaDenegada) codigo = "0190";   // denegada por el banco
            else
            {
                codigo = "0000";
                autorizacion = RandomNumberGenerator.GetInt32(100000, 1000000).ToString(CultureInfo.InvariantCulture);
            }
        }

        var (datos, firma) = redsys.RespuestaSimulada(peticion, codigo, autorizacion);
        // Lo mismo que haría el aviso de REDSYS servidor a servidor; la vuelta del navegador ya no cambia nada
        await pedidos.RegistrarRespuestaAsync("HMAC_SHA256_V1", datos, firma, ct);
        var vuelta = peticion.GetValueOrDefault(codigo == "0000" ? "DS_MERCHANT_URLOK" : "DS_MERCHANT_URLKO") ?? "/";
        return Redirect($"{vuelta}?Ds_SignatureVersion=HMAC_SHA256_V1&Ds_MerchantParameters={Uri.EscapeDataString(datos)}&Ds_Signature={Uri.EscapeDataString(firma)}");
    }

    /// <summary>Qué falla en los datos de la tarjeta, o null si están bien.</summary>
    public static string? ErrorTarjeta(string tarjeta, string? caducidad, string? cvv, DateTime hoy)
    {
        if (tarjeta.Length is < 13 or > 19 || !Luhn(tarjeta)) return "El número de tarjeta no es válido. Revisa las cifras.";
        if (caducidad is not { Length: 5 } || caducidad[2] != '/'
            || caducidad.AsSpan(0, 2).IndexOfAnyExceptInRange('0', '9') >= 0
            || caducidad.AsSpan(3, 2).IndexOfAnyExceptInRange('0', '9') >= 0
            || !int.TryParse(caducidad.AsSpan(0, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var mes)
            || !int.TryParse(caducidad.AsSpan(3, 2), NumberStyles.None, CultureInfo.InvariantCulture, out var anio)
            || mes is < 1 or > 12)
            return "Escribe la caducidad como MM/AA, por ejemplo 08/29.";
        if (new DateTime(2000 + anio, mes, 1).AddMonths(1) <= hoy) return "La tarjeta está caducada.";
        if (cvv is not { Length: 3 } || !cvv.All(char.IsAsciiDigit)) return "El código de seguridad (CVV) son las 3 cifras de la parte de atrás.";
        return null;
    }

    private static bool Luhn(string numero)
    {
        var suma = 0;
        for (var i = 0; i < numero.Length; i++)
        {
            var d = numero[numero.Length - 1 - i] - '0';
            if (i % 2 == 1 && (d *= 2) > 9) d -= 9;
            suma += d;
        }
        return suma % 10 == 0;
    }

    private ContentResult Pagina(Dictionary<string, string>? peticion, PeticionPagoSimulado p, string? error)
    {
        var h = HtmlEncoder.Default;
        var importe = peticion is not null && long.TryParse(peticion.GetValueOrDefault("DS_MERCHANT_AMOUNT"), out var c)
            ? (c / 100m).ToString("N2", CultureInfo.GetCultureInfo("es-ES")) + " €" : "";
        var cuerpo = peticion is null
            ? $"<p class=\"error\" role=\"alert\">{h.Encode(error ?? "")}</p><p><a href=\"javascript:history.back()\">Volver a la tienda</a></p>"
            : $"""
               <dl>
                 <dt>Comercio</dt><dd>{h.Encode(peticion.GetValueOrDefault("DS_MERCHANT_MERCHANTNAME", "amaSón"))}</dd>
                 <dt>Concepto</dt><dd>{h.Encode(peticion.GetValueOrDefault("DS_MERCHANT_PRODUCTDESCRIPTION", ""))}</dd>
                 <dt>Número de pedido</dt><dd>{h.Encode(peticion["DS_MERCHANT_ORDER"])}</dd>
                 <dt>Importe</dt><dd class="importe">{h.Encode(importe)}</dd>
               </dl>
               {(error is null ? "" : $"<p class=\"error\" role=\"alert\">{h.Encode(error)}</p>")}
               <form method="post" action="/api/tienda/redsys/simulador/pagar">
                 <input type="hidden" name="Ds_SignatureVersion" value="{h.Encode(p.Ds_SignatureVersion ?? "")}">
                 <input type="hidden" name="Ds_MerchantParameters" value="{h.Encode(p.Ds_MerchantParameters ?? "")}">
                 <input type="hidden" name="Ds_Signature" value="{h.Encode(p.Ds_Signature ?? "")}">
                 <label for="tarjeta">Número de tarjeta</label>
                 <input id="tarjeta" name="Tarjeta" inputmode="numeric" autocomplete="off" maxlength="23" value="{h.Encode(p.Tarjeta ?? "")}" required>
                 <div class="fila">
                   <div><label for="caducidad">Caducidad (MM/AA)</label>
                   <input id="caducidad" name="Caducidad" inputmode="numeric" autocomplete="off" maxlength="5" pattern="[0-9][0-9]/[0-9][0-9]" placeholder="MM/AA" value="{h.Encode(p.Caducidad ?? "")}" required></div>
                   <div><label for="cvv">CVV</label>
                   <input id="cvv" name="Cvv" inputmode="numeric" autocomplete="off" maxlength="3" pattern="[0-9][0-9][0-9]" required></div>
                 </div>
                 <button type="submit" name="Accion" value="pagar" class="principal">Pagar {h.Encode(importe)}</button>
                 <button type="submit" name="Accion" value="cancelar" formnovalidate>Cancelar y volver a la tienda</button>
               </form>
               <p class="nota">Pasarela de pruebas: no se cobra nada. Vale cualquier tarjeta con un número correcto (por ejemplo 4111 1111 1111 1111),
               una caducidad futura y un CVV de 3 cifras. La tarjeta 4000 0000 0000 0002 sale siempre denegada.</p>
               """;
        return Content($$"""
            <!DOCTYPE html>
            <html lang="es"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
            <title>Pago con tarjeta (pruebas)</title>
            <style>
              body { margin: 0; font-family: 'Red Hat Display', system-ui, sans-serif; background: #F3F6EF; color: #16241D; }
              header { background: #0F3D2E; color: #FFFFFF; padding: 1rem 1.25rem; font-weight: 700; }
              main { max-width: 28rem; margin: 1.5rem auto; background: #FFFFFF; border: 1px solid #E2E8DE; border-radius: 8px; padding: 1.5rem; }
              h1 { font-size: 1.375rem; margin: 0 0 1rem; }
              dl { display: grid; grid-template-columns: auto 1fr; gap: 0.375rem 1rem; margin: 0 0 1.25rem; }
              dt { color: #5A6B62; } dd { margin: 0; } .importe { font-weight: 700; font-size: 1.25rem; }
              form { display: grid; gap: 0.5rem; } .fila { display: grid; grid-template-columns: 1fr 1fr; gap: 0.75rem; } .fila div { display: grid; gap: 0.5rem; }
              label { font-weight: 600; }
              input { font: inherit; padding: 0.625rem; border: 1px solid #5A6B62; border-radius: 4px; min-height: 44px; box-sizing: border-box; }
              button { font: inherit; min-height: 44px; border-radius: 4px; border: 1px solid #0F3D2E; background: #FFFFFF; color: #0F3D2E; cursor: pointer; margin-top: 0.5rem; }
              button.principal { background: #0F3D2E; color: #FFFFFF; font-weight: 700; }
              :focus-visible { outline: 3px solid #2F7A57; outline-offset: 2px; }
              .error { background: #FFF1EC; border: 1px solid #FF9A76; padding: 0.75rem; border-radius: 4px; }
              .nota { color: #5A6B62; font-size: 0.875rem; margin-top: 1.25rem; }
            </style></head>
            <body><header>Pasarela de pago de pruebas</header>
            <main><h1>Pago con tarjeta</h1>{{cuerpo}}</main>
            <script>
              const soloDigitos = texto => texto.replace(/[^0-9]/g, '');

              function limitarCampo(campo, maximo, conBarra = false) {
                if (!campo) return;
                let valorAnterior = campo.value;

                function formatear(borrarHaciaAtras = false) {
                  const valor = campo.value;
                  let digitos = soloDigitos(valor).slice(0, maximo);
                  let cursor = soloDigitos(valor.slice(0, campo.selectionStart)).length;
                  // Si se borra la barra al final del mes, se borra también la última cifra.
                  if (conBarra && borrarHaciaAtras && valor.length === 2 && valorAnterior === valor + '/') {
                    digitos = digitos.slice(0, 1);
                    cursor = 1;
                  }
                  const nuevoValor = conBarra && digitos.length >= 2
                    ? digitos.slice(0, 2) + '/' + digitos.slice(2)
                    : digitos;
                  if (nuevoValor !== valor) {
                    campo.value = nuevoValor;
                    const pasarBarra = conBarra && (cursor > 2 || cursor === 2 && !borrarHaciaAtras);
                    const posicion = cursor + (pasarBarra ? 1 : 0);
                    campo.setSelectionRange(posicion, posicion);
                  }
                  valorAnterior = nuevoValor;
                }

                campo.addEventListener('input', evento => {
                  formatear(evento.inputType === 'deleteContentBackward');
                });
                campo.addEventListener('paste', evento => {
                  evento.preventDefault();
                  const inicio = campo.selectionStart;
                  const fin = campo.selectionEnd;
                  const restantes = soloDigitos(campo.value.slice(0, inicio) + campo.value.slice(fin));
                  const pegados = soloDigitos(evento.clipboardData.getData('text')).slice(0, maximo - restantes.length);
                  if (pegados.length === 0) return;
                  campo.setRangeText(pegados, inicio, fin, 'end');
                  formatear();
                });

                formatear();
              }

              limitarCampo(document.getElementById('caducidad'), 4, true);
              limitarCampo(document.getElementById('cvv'), 3);
            </script></body></html>
            """, "text/html; charset=utf-8");
    }
}
