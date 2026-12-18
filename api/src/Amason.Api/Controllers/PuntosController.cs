using System.ComponentModel.DataAnnotations;
using Amason.Api.Auth;
using Amason.Api.Correo;
using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Amason.Api.Controllers;

// Formulario PÚBLICO (sin iniciar sesión) para que un punto de recogida pida el alta.
// Entra con su correo personal; no tiene cuenta amaSón ni usa el correo interno.
// La cuenta empieza sin validar: no puede entrar hasta que administración la acepte.
[ApiController]
[Route("api/puntos")]
public class PuntosController(
    AmasonDbContext db,
    UserManager<Usuario> usuarios,
    IOptions<OpcionesCuentaEmpresa> cuentaEmpresa) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting(LimitesPeticiones.FormularioPublico)]
    [HttpPost("solicitud")]
    public async Task<IActionResult> Solicitar(SolicitudPuntoDto dto)
    {
        var email = dto.Email.Trim();
        if (!NormalizadorEmail.TryNormalizar(email, out var normalizado))
            return this.Invalido(nameof(dto.Email), "El correo no es válido.");
        if (DireccionesEmpresa.EsDireccionInterna(normalizado) ||
            normalizado == NormalizadorEmail.Normalizar(cuentaEmpresa.Value.Email))
            return this.Invalido(nameof(dto.Email), "Usa tu correo personal: las direcciones de amaSón no sirven para un punto de recogida.");

        // Las reglas de la contraseña se comprueban ANTES de mirar si el correo ya existe,
        // para que la respuesta no dependa de eso.
        var nuevo = new Usuario { UserName = email, Email = email };
        var erroresPassword = new List<IdentityError>();
        foreach (var validador in usuarios.PasswordValidators)
            erroresPassword.AddRange((await validador.ValidateAsync(usuarios, nuevo, dto.Password)).Errors);
        if (erroresPassword.Count > 0)
            return this.ErroresIdentity(IdentityResult.Failed([.. erroresPassword]), nameof(dto.Password));

        var cif = dto.Cif.Trim().ToUpperInvariant();
        bool yaExiste = await db.Usuarios.AnyAsync(u => u.EmailNormalizado == normalizado) ||
                        await db.PuntosColaboradores.AnyAsync(p => p.Cif == cif);

        if (yaExiste)
        {
            // Misma respuesta (y un tiempo parecido: calcular el hash es lo que más tarda) que si
            // fuera nueva. Así el formulario no sirve para averiguar qué correos tienen cuenta.
            usuarios.PasswordHasher.HashPassword(nuevo, dto.Password);
        }
        else
        {
            nuevo.EmailNormalizado = normalizado;
            nuevo.TipoEmail = TipoEmail.Personal;
            nuevo.Rol = Rol.PuntoRecogida;
            nuevo.Nombre = dto.Nombre.Trim();
            nuevo.Activo = true;
            nuevo.Validado = false;              // hasta que administración la acepte
            nuevo.DebeCambiarPassword = false;   // la contraseña la ha elegido él
            nuevo.Punto = new PuntoColaborador
            {
                NombreComercial = dto.NombreComercial.Trim(),
                Cif = cif,
                Direccion = dto.Direccion.Trim(),
                Ciudad = dto.Ciudad.Trim(),
                CodigoPostal = dto.CodigoPostal.Trim(),
                Telefono = string.IsNullOrWhiteSpace(dto.Telefono) ? null : dto.Telefono.Trim(),
                Horario = string.IsNullOrWhiteSpace(dto.Horario) ? null : dto.Horario.Trim()
            };

            var resultado = await usuarios.CreateAsync(nuevo, dto.Password);
            if (!resultado.Succeeded && !resultado.Errors.Any(e => e.Code.StartsWith("Duplicate", StringComparison.Ordinal)))
                return this.ErroresIdentity(resultado, nameof(dto.Email));
        }

        return Accepted(new SolicitudRecibidaDto(
            "Solicitud recibida. Podrás entrar con tu correo y tu contraseña cuando administración la acepte."));
    }
}

public record SolicitudPuntoDto(
    [Required, StringLength(100, MinimumLength = 2)] string Nombre,   // persona de contacto
    [Required, StringLength(150)] string Email,                       // su correo personal
    [Required] string Password,
    [Required, StringLength(150, MinimumLength = 2)] string NombreComercial,
    [Required, RegularExpression("^[A-Za-z0-9]{9}$", ErrorMessage = "El CIF tiene que tener 9 letras o números.")] string Cif,
    [Required, StringLength(255, MinimumLength = 5)] string Direccion,
    [Required, StringLength(100, MinimumLength = 2)] string Ciudad,
    [Required, RegularExpression("^[0-9]{5}$", ErrorMessage = "El código postal tiene que tener 5 números.")] string CodigoPostal,
    [StringLength(20)] string? Telefono,
    [StringLength(100)] string? Horario);

public record SolicitudRecibidaDto(string Mensaje);
