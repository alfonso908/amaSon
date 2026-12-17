namespace AmaSon.Infraestructura.Correo;

public sealed class OpcionesCorreo
{
    public string SmtpHost { get; set; } = "smtp.gmail.com";
    public int SmtpPuerto { get; set; } = 587;
    public string ImapHost { get; set; } = "imap.gmail.com";
    public int ImapPuerto { get; set; } = 993;
    /// <summary>
    /// Contraseña de aplicación de Gmail del buzón de empresa (el activo de cuenta_correo).
    /// Va en user-secrets o en la variable de entorno Correo__PasswordApp, nunca en Git ni en la base de datos.
    /// </summary>
    public string? PasswordApp { get; set; }
    /// <summary>Página del frontend que recibe el enlace de recuperación (se le añade ?token=...).</summary>
    public string UrlRestablecer { get; set; } = "http://localhost:4200/restablecer";
    /// <summary>Dirección de la web, para los enlaces de los correos (por ejemplo, el enlace de pago).</summary>
    public string UrlWeb { get; set; } = "http://localhost:4200";
}
