namespace AmaSon.Infraestructura.Correo;

public sealed class OpcionesCorreo
{
    public string SmtpHost { get; set; } = "smtp.gmail.com";
    public int SmtpPuerto { get; set; } = 587;
    public string ImapHost { get; set; } = "imap.gmail.com";
    public int ImapPuerto { get; set; } = 993;
    /// <summary>Cuenta de la que salen los correos de la aplicación (recuperar contraseña).</summary>
    public string CuentaSistema { get; set; } = "amason.empresa@gmail.com";
    /// <summary>Página del frontend que recibe el enlace de recuperación (se le añade ?token=...).</summary>
    public string UrlRestablecer { get; set; } = "http://localhost:4200/restablecer";
    /// <summary>Dirección de la web, para los enlaces de los correos (por ejemplo, el enlace de pago).</summary>
    public string UrlWeb { get; set; } = "http://localhost:4200";
}
