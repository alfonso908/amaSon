using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Correo;

public enum TipoDestinatario
{
    Interno,          // empleado con cuenta corporativa activa
    ExternoAprobado,  // está en la lista de confianza como Aprobado
    NoAutorizado      // cualquier otro caso
}

// El corazón del control de correos. NUNCA decide por la forma del email
// (".amason" o el "+"), siempre consulta la base de datos.
public class PoliticaCorreo(AmasonDbContext db)
{
    public async Task<TipoDestinatario> ClasificarAsync(string? email, CancellationToken ct = default)
    {
        if (!NormalizadorEmail.TryNormalizar(email, out var normalizado))
            return TipoDestinatario.NoAutorizado;

        bool esInterno = await db.Usuarios.AnyAsync(u =>
            u.EmailNormalizado == normalizado &&
            u.TipoEmail == TipoEmail.Corporativo &&
            u.Activo, ct);
        if (esInterno) return TipoDestinatario.Interno;

        bool esAprobado = await db.ContactosExternos.AnyAsync(c =>
            c.EmailNormalizado == normalizado &&
            c.Estado == EstadoContacto.Aprobado, ct);

        return esAprobado ? TipoDestinatario.ExternoAprobado : TipoDestinatario.NoAutorizado;
    }

    // Para enviar: ¿se puede escribir a este destinatario?
    public async Task<bool> PuedeEnviarAsync(string? destinatario, CancellationToken ct = default)
        => await ClasificarAsync(destinatario, ct) != TipoDestinatario.NoAutorizado;

    // Para recibir por IMAP: ¿se entrega o va a pendientes?
    // Ojo: lo que llega por IMAP viene de fuera, aunque el "De:" diga una dirección interna
    // (se puede falsificar). Por eso un remitente "interno" por IMAP NO se acepta aquí.
    public async Task<bool> AceptarRemitenteExternoAsync(string? remitente, CancellationToken ct = default)
        => await ClasificarAsync(remitente, ct) == TipoDestinatario.ExternoAprobado;
}
