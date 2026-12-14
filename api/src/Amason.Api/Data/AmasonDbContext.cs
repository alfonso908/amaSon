using Amason.Api.Domain;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Data;

// IdentityUserContext: tablas de usuarios de Identity (sin tablas de roles: el rol
// es el campo Usuario.Rol y se añade como claim al iniciar sesión).
public class AmasonDbContext(DbContextOptions<AmasonDbContext> options)
    : IdentityUserContext<Usuario, int>(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<PuntoColaborador> PuntosColaboradores => Set<PuntoColaborador>();
    public DbSet<ContactoExterno> ContactosExternos => Set<ContactoExterno>();
    public DbSet<Mensaje> Mensajes => Set<Mensaje>();
    public DbSet<MensajeDestinatario> MensajeDestinatarios => Set<MensajeDestinatario>();
    public DbSet<MensajeRetenido> MensajesRetenidos => Set<MensajeRetenido>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        base.OnModelCreating(mb); // configuración de las tablas de Identity

        mb.Entity<Usuario>(e =>
        {
            e.HasIndex(u => u.EmailNormalizado).IsUnique();
            e.HasIndex(u => u.EtiquetaCorreo).IsUnique(); // permite varios null (puntos de recogida)
            e.Property(u => u.Rol).HasConversion<string>();
            e.Property(u => u.TipoEmail).HasConversion<string>();
        });

        mb.Entity<PuntoColaborador>(e =>
        {
            e.HasKey(p => p.UsuarioId);
            e.HasOne(p => p.Usuario).WithOne(u => u.Punto).HasForeignKey<PuntoColaborador>(p => p.UsuarioId);
            e.HasOne(p => p.ResueltoPor).WithMany().HasForeignKey(p => p.ResueltoPorId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(p => p.Cif).IsUnique();
            e.Property(p => p.Estado).HasConversion<string>();
        });

        mb.Entity<ContactoExterno>(e =>
        {
            e.HasIndex(c => c.EmailNormalizado).IsUnique();
            e.Property(c => c.Estado).HasConversion<string>();
            e.Property(c => c.Origen).HasConversion<string>();
            e.HasOne(c => c.SolicitadoPor).WithMany().HasForeignKey(c => c.SolicitadoPorId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(c => c.ResueltoPor).WithMany().HasForeignKey(c => c.ResueltoPorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<Mensaje>(e =>
        {
            e.Property(m => m.Origen).HasConversion<string>();
            e.Property(m => m.CarpetaRemitente).HasConversion<string>();
            e.Property(m => m.Asunto).HasMaxLength(200);
            e.HasIndex(m => new { m.RemitenteId, m.CarpetaRemitente });
            e.HasOne(m => m.Remitente).WithMany().HasForeignKey(m => m.RemitenteId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(m => m.RespuestaA).WithMany().HasForeignKey(m => m.RespuestaAId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<MensajeDestinatario>(e =>
        {
            e.HasOne(d => d.Mensaje).WithMany(m => m.Destinatarios).HasForeignKey(d => d.MensajeId);
            e.Property(d => d.Carpeta).HasConversion<string>();
            e.HasIndex(d => new { d.UsuarioId, d.Carpeta });
            e.HasOne(d => d.Usuario).WithMany().HasForeignKey(d => d.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<MensajeRetenido>(e =>
        {
            e.HasOne(r => r.ContactoExterno).WithMany().HasForeignKey(r => r.ContactoExternoId);
            e.HasOne(r => r.Destinatario).WithMany().HasForeignKey(r => r.DestinatarioId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
