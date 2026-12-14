using AmaSon.Infraestructura.Correo;
using Microsoft.Extensions.Options;

namespace AmaSon.Aplicacion.Comun;

/// <summary>Correos que manda la propia aplicación (recuperar la contraseña, enlaces de pago) desde el buzón de empresa.</summary>
public sealed class CorreoSistema(BuzonEmpresa buzon, EnviadorSmtp smtp, IOptions<OpcionesCorreo> opciones)
{
    public string UrlWeb => opciones.Value.UrlWeb.TrimEnd('/');

    public async Task EnviarAsync(string para, string asunto, string cuerpo, CancellationToken ct)
    {
        var (cuenta, password) = await buzon.ParaGmailAsync(ct);
        await smtp.EnviarAsync(cuenta.Email, password, "amaSón", new CorreoSaliente(asunto, cuerpo, [para]), ct: ct);
    }
}
