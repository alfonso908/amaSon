using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Amason.Api.Correo;

public enum TipoDestinatario
{
    Interno,          // cuenta amaSón activa (chat interno)
    ExternoAprobado,  // está en la lista de confianza como Aprobado
    NoAutorizado      // cualquier otro caso
}

// El corazón del control de correos. NUNCA decide si nos fiamos de alguien por la forma
// del email ("@amason.com" o el "+"), siempre consulta la base de datos.
public class PoliticaCorreo(AmasonDbContext db, IOptions<OpcionesCuentaEmpresa> cuentaEmpresa)
{
    public async Task<TipoDestinatario> ClasificarAsync(string? email, CancellationToken ct = default)
    {
        if (!NormalizadorEmail.TryNormalizar(email, out var normalizado))
            return TipoDestinatario.NoAutorizado;

        bool esInterno = await db.Usuarios.AnyAsync(u =>
            u.EmailNormalizado == normalizado &&
            u.TipoEmail == TipoEmail.Amason &&
            u.Activo, ct);
        if (esInterno) return TipoDestinatario.Interno;

        // Una dirección @amason.com que no es una cuenta activa no es nada: no es un dominio real
        // y nunca se envía por SMTP (aunque alguien la metiera en la lista de confianza).
        // La propia cuenta de empresa tampoco es un contacto al que escribir.
        if (DireccionesEmpresa.EsDireccionInterna(normalizado) ||
            normalizado == NormalizadorEmail.Normalizar(cuentaEmpresa.Value.Email))
            return TipoDestinatario.NoAutorizado;

        bool esAprobado = await db.ContactosExternos.AnyAsync(c =>
            c.EmailNormalizado == normalizado &&
            c.Estado == EstadoContacto.Aprobado, ct);

        return esAprobado ? TipoDestinatario.ExternoAprobado : TipoDestinatario.NoAutorizado;
    }

    // Para enviar: ¿puede ESTE usuario (el autenticado) escribir a este destinatario?
    // - Chat interno: cualquier cuenta amaSón activa (los puntos de recogida no).
    // - Correo externo: solo con PuedeEnviarExterno y a contactos aprobados.
    public async Task<bool> PuedeEscribirAsync(Usuario remitente, string? destinatario, CancellationToken ct = default)
    {
        if (!remitente.Activo || remitente.TipoEmail != TipoEmail.Amason)
            return false;

        return await ClasificarAsync(destinatario, ct) switch
        {
            TipoDestinatario.Interno => true,
            TipoDestinatario.ExternoAprobado => remitente.PuedeEnviarExterno && remitente.EtiquetaCorreo is not null,
            _ => false
        };
    }

    // Para recibir por IMAP: ¿se entrega o va a retenidos?
    // Ojo: lo que llega por IMAP viene de fuera, aunque el "De:" diga una dirección interna
    // (se puede falsificar). Por eso un remitente "interno" por IMAP NO se acepta aquí.
    public async Task<bool> AceptarRemitenteExternoAsync(string? remitente, CancellationToken ct = default)
        => await ClasificarAsync(remitente, ct) == TipoDestinatario.ExternoAprobado;

    // Para recibir por IMAP: ¿a quién se entrega un correo que llegó a esta dirección?
    // amason.empresa+juan@gmail.com -> Juan, si está activo y puede usar el correo externo.
    // Null (sin etiqueta, etiqueta desconocida o sin permiso) -> pendientes del admin.
    public async Task<Usuario?> DestinatarioDeEntranteAsync(string? direccionPara, CancellationToken ct = default)
    {
        var etiqueta = DireccionesEmpresa.ExtraerEtiqueta(cuentaEmpresa.Value.Email, direccionPara);
        if (etiqueta is null) return null;

        return await db.Usuarios.FirstOrDefaultAsync(u =>
            u.EtiquetaCorreo == etiqueta &&
            u.TipoEmail == TipoEmail.Amason &&
            u.Activo &&
            u.PuedeEnviarExterno, ct);
    }
}
