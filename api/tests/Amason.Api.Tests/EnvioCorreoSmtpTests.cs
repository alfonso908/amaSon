using Amason.Api.Correo;
using Amason.Api.Domain;
using MimeKit;

namespace Amason.Api.Tests;

// Prueba cómo se construye el correo externo, sin necesidad de un servidor SMTP.
public class EnvioCorreoSmtpTests
{
    private static readonly OpcionesCuentaEmpresa Cuenta = new();

    private static Usuario Juan() => new()
    {
        Nombre = "Juan Pérez",
        Email = "juan@amason.com",
        EtiquetaCorreo = "juan",
        PuedeEnviarExterno = true,
        Activo = true
    };

    private static MimeMessage Construir(Usuario remitente, params string[] para) =>
        EnvioCorreoSmtp.ConstruirMensaje(Cuenta, remitente, para, "Asunto", "Cuerpo");

    [Fact]
    public void Sale_por_la_cuenta_de_empresa_con_la_etiqueta_del_empleado()
    {
        var msg = Construir(Juan(), "cliente.aprobado@example.com");

        var de = Assert.Single(msg.From.Mailboxes);
        Assert.Equal("amason.empresa+juan@gmail.com", de.Address);
        Assert.Equal("Juan Pérez · amaSón", de.Name);

        // Por si Gmail reescribe el From, las respuestas vuelven igualmente a la etiqueta.
        Assert.Equal("amason.empresa+juan@gmail.com", Assert.Single(msg.ReplyTo.Mailboxes).Address);
        Assert.Equal("cliente.aprobado@example.com", Assert.Single(msg.To.Mailboxes).Address);
    }

    [Fact]
    public void Una_respuesta_mantiene_el_hilo()
    {
        var msg = EnvioCorreoSmtp.ConstruirMensaje(Cuenta, Juan(), ["cliente.aprobado@example.com"],
            "Re: Asunto", "Cuerpo", enRespuestaA: "abc@mail.example.com");

        Assert.Equal("abc@mail.example.com", msg.InReplyTo);
        Assert.Contains("abc@mail.example.com", msg.References);
    }

    [Fact]
    public void Nunca_se_envia_a_una_direccion_amason()
        => Assert.Throws<ArgumentException>(() => Construir(Juan(), "cliente.aprobado@example.com", "ana@amason.com"));

    [Fact]
    public void Sin_destinatarios_no_se_envia()
        => Assert.Throws<ArgumentException>(() => Construir(Juan()));

    [Fact]
    public void Sin_permiso_externo_no_se_envia()
    {
        var ana = Juan();
        ana.PuedeEnviarExterno = false;
        Assert.Throws<InvalidOperationException>(() => Construir(ana, "cliente.aprobado@example.com"));
    }

    [Fact]
    public void Sin_etiqueta_no_se_envia()
    {
        var sinEtiqueta = Juan();
        sinEtiqueta.EtiquetaCorreo = null;
        Assert.Throws<InvalidOperationException>(() => Construir(sinEtiqueta, "cliente.aprobado@example.com"));
    }
}
