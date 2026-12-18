using System.Net;
using System.Net.Mail;
using System.Text;
using AmaSonApi.Repositories;

namespace AmaSonApi.Services;

// Avisa por correo al cliente cuando el repartidor deja su paquete en el punto de recogida,
// y antes, si no estaba en casa y se lo lleva allí (enCamino).
// Sale del buzón de la empresa (el activo de cuenta_correo), igual que los correos de la web.
// La contraseña va en "Correo:PasswordApp" (user-secrets o variable de entorno), nunca en Git.
public sealed class CorreoPunto(IPuntoRecogidaRepository puntos, IConfiguration config, ILogger<CorreoPunto> log)
{
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(30);

    // En segundo plano: el repartidor no espera al correo y, si falla, la entrega sigue siendo válida.
    public void Avisar(string codigoPaquete, bool enCamino = false) =>
        _ = Task.Run(() => EnviarAsync(codigoPaquete, enCamino));

    private async Task EnviarAsync(string codigoPaquete, bool enCamino)
    {
        try
        {
            var password = config["Correo:PasswordApp"]?.Replace(" ", ""); // Google la muestra en grupos de 4
            if (string.IsNullOrEmpty(password))
            {
                log.LogWarning("No se avisa al cliente por correo: falta Correo:PasswordApp");
                return;
            }

            using var limite = new CancellationTokenSource(Limite);
            var buzon = await puntos.BuzonEmpresaAsync(limite.Token);
            var aviso = await puntos.BuscarAvisoAsync(codigoPaquete, limite.Token);
            if (buzon is null || aviso is null)
            {
                log.LogWarning("No se avisa al cliente por correo: {Motivo}",
                    buzon is null ? "no hay un buzón de empresa activo" : "el paquete no tiene correo del cliente");
                return;
            }

            using var mensaje = new MailMessage(new MailAddress(buzon, "amaSón", Encoding.UTF8), new MailAddress(aviso.Email))
            {
                Subject = aviso.Asunto(enCamino),
                SubjectEncoding = Encoding.UTF8,
                Body = aviso.Cuerpo(enCamino),
                BodyEncoding = Encoding.UTF8
            };
            var servidor = config["Correo:SmtpHost"] ?? "smtp.gmail.com";
            using var smtp = new SmtpClient(servidor, config.GetValue("Correo:SmtpPuerto", 587))
            {
                // Cifrado obligatorio, salvo con un servidor de pruebas de este mismo equipo
                EnableSsl = servidor is not ("localhost" or "127.0.0.1"),
                // Con Gmail el usuario es el propio buzón; otros servicios (Brevo) dan uno distinto
                Credentials = new NetworkCredential(config["Correo:SmtpUsuario"] ?? buzon, password)
            };
            await smtp.SendMailAsync(mensaje, limite.Token);
            log.LogInformation("Cliente avisado por correo: paquete {Paquete} {Motivo}",
                aviso.NumeroSeguimiento, enCamino ? "desviado a un punto de recogida" : "en el punto de recogida");
        }
        catch (Exception error)
        {
            // Sin el mensaje de la excepción: puede llevar la dirección del cliente
            log.LogError("No se pudo avisar al cliente por correo ({Tipo} {Codigo})",
                error.GetType().Name, (error as SmtpException)?.StatusCode);
        }
    }
}
