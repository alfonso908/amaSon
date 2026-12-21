using AmaSon.Infraestructura.Correo;

namespace AmaSon.Aplicacion.Comun;

/// <summary>Correos que manda la propia aplicación (recuperar la contraseña, enlaces de pago) desde el buzón de empresa.</summary>
public sealed class CorreoSistema(BuzonEmpresa buzon, EnviadorSmtp smtp, DireccionWeb web)
{
    /// <summary>La web con la que se ha entrado (o la configurada), para los enlaces de los correos.</summary>
    public string UrlWeb => web.Base;

    public async Task EnviarAsync(string para, string asunto, string cuerpo, CancellationToken ct)
    {
        var (cuenta, password) = await buzon.ParaGmailAsync(ct);
        await smtp.EnviarAsync(cuenta.Email, password, "amaSón", new CorreoSaliente(asunto, cuerpo, [para]), ct: ct);
    }
}
