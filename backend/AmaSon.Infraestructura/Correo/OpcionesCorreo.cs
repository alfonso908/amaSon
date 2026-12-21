namespace AmaSon.Infraestructura.Correo;

public sealed class OpcionesCorreo
{
    public string SmtpHost { get; set; } = "smtp.gmail.com";
    public int SmtpPuerto { get; set; } = 587;
    public string? PopHost { get; set; }
    public int PopPuerto { get; set; } = 995;
    public bool LaboratorioLocal { get; set; }
    public string ImapHost { get; set; } = "imap.gmail.com";
    public int ImapPuerto { get; set; } = 993;
    /// <summary>
    /// Contraseña de aplicación de Gmail del buzón de empresa (el activo de cuenta_correo).
    /// Va en user-secrets o en la variable de entorno Correo__PasswordApp, nunca en Git ni en la base de datos.
    /// </summary>
    public string? PasswordApp { get; set; }
    /// <summary>Dirección pública de la web (WEB_URL en el .env), para los enlaces de los correos. Ver <see cref="DireccionWeb"/>.</summary>
    public string UrlWeb { get; set; } = "http://localhost:4200";
}
