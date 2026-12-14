using AmaSon.Infraestructura.Correo;
using AmaSon.Infraestructura.Datos;
using AmaSon.Infraestructura.Seguridad;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AmaSon.Aplicacion.Comun;

/// <summary>Correos que manda la propia aplicación (recuperar la contraseña, enlaces de pago) desde la cuenta de la empresa.</summary>
public sealed class CorreoSistema(AmasonContext bd, CifradoCorreo cifrado, EnviadorSmtp smtp, IOptions<OpcionesCorreo> opciones)
{
    public string UrlWeb => opciones.Value.UrlWeb.TrimEnd('/');

    public async Task EnviarAsync(string para, string asunto, string cuerpo, CancellationToken ct)
    {
        var cuentaSistema = opciones.Value.CuentaSistema;
        var cuenta = await bd.CuentaCorreo.FirstOrDefaultAsync(c => c.Email == cuentaSistema && c.Activa != false, ct)
                     ?? throw new InvalidOperationException($"No hay una cuenta de correo activa para {cuentaSistema}.");
        await smtp.EnviarAsync(cuenta.Email, cifrado.Descifrar(cuenta.PasswordAppCifrada), "amaSón", new CorreoSaliente(asunto, cuerpo, [para]), ct);
    }
}
