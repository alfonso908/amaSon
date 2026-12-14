using System.ComponentModel.DataAnnotations;
using Amason.Api.Auth;
using Amason.Api.Correo;
using Amason.Api.Data;
using Amason.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Amason.Api.Controllers;

// Panel de administración: cuentas amaSón (empleados) y, para dar de baja o restablecer la
// contraseña, también las de los puntos de recogida. Solo el jefe de administración.
// Las cuentas nunca se borran: se desactivan (su etiqueta de correo queda reservada).
[ApiController]
[Route("api/admin/cuentas")]
[Authorize(Roles = nameof(Rol.JefeAdministracion))]
public class AdminCuentasController(AmasonDbContext db, UserManager<Usuario> usuarios) : ControllerBase
{
    // Para los desplegables del formulario de alta.
    [HttpGet("opciones")]
    public OpcionesCuentaDto Opciones() => new(
        Enum.GetValues<Rol>().Where(r => r != Rol.PuntoRecogida).ToList(),
        Departamentos.Todos);

    // Filtros opcionales: ?tipo=Amason|Personal  ?activo=true|false
    [HttpGet]
    public async Task<List<CuentaDto>> Listar([FromQuery] TipoEmail? tipo, [FromQuery] bool? activo)
    {
        var consulta = db.Usuarios.AsNoTracking();
        if (tipo is not null) consulta = consulta.Where(u => u.TipoEmail == tipo);
        if (activo is not null) consulta = consulta.Where(u => u.Activo == activo);

        var lista = await consulta.OrderBy(u => u.Nombre).ToListAsync();
        return lista.Select(CuentaDto.Desde).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CuentaDto>> Obtener(int id)
    {
        var usuario = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        return usuario is null ? NotFound() : CuentaDto.Desde(usuario);
    }

    // Alta de una cuenta amaSón. "usuario" es la parte de delante: "juan.perez" (o "juan.perez@amason.com").
    // La cuenta empieza con contraseña provisional: el empleado tiene que cambiarla al entrar.
    [HttpPost]
    public async Task<ActionResult<CuentaDto>> Crear(CrearCuentaDto dto)
    {
        var etiqueta = dto.Usuario.Trim().ToLowerInvariant();
        var sufijo = "@" + DireccionesEmpresa.DominioInterno;
        if (etiqueta.EndsWith(sufijo, StringComparison.Ordinal))
            etiqueta = etiqueta[..^sufijo.Length];

        if (!DireccionesEmpresa.EsEtiquetaValida(etiqueta))
            return this.Invalido(nameof(dto.Usuario),
                "El usuario solo puede tener letras minúsculas sin tildes, números, puntos, guiones y guiones bajos (y las cuentas amaSón siempre son @amason.com).");
        if (dto.Rol == Rol.PuntoRecogida)
            return this.Invalido(nameof(dto.Rol),
                "Los puntos de recogida no tienen cuenta amaSón: se dan de alta con el formulario de solicitud.");
        var departamento = Departamentos.Buscar(dto.Departamento);
        if (departamento is null)
            return this.Invalido(nameof(dto.Departamento), "Ese departamento no existe.");

        var email = etiqueta + sufijo;
        // También las cuentas dadas de baja: una etiqueta no se reutiliza nunca (las respuestas
        // a los correos de la persona anterior llegarían a la nueva).
        if (await db.Usuarios.AnyAsync(u => u.EtiquetaCorreo == etiqueta || u.EmailNormalizado == email))
            return this.Conflicto("Ese usuario ya existe o existió y no se puede reutilizar. Elige otro (por ejemplo, con el apellido).");

        var usuario = new Usuario
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            EmailNormalizado = NormalizadorEmail.Normalizar(email),
            TipoEmail = TipoEmail.Amason,
            Nombre = dto.Nombre.Trim(),
            Rol = dto.Rol!.Value,
            Departamento = departamento,
            EtiquetaCorreo = etiqueta,
            PuedeEnviarExterno = dto.PuedeEnviarExterno,
            DebeCambiarPassword = true,
            Activo = true,
            Validado = true
        };

        var resultado = await usuarios.CreateAsync(usuario, dto.PasswordInicial);
        if (!resultado.Succeeded)
            return this.ErroresIdentity(resultado, nameof(dto.PasswordInicial));

        return CreatedAtAction(nameof(Obtener), new { id = usuario.Id }, CuentaDto.Desde(usuario));
    }

    // Cambiar nombre, rol, departamento o permiso de correo externo. Solo se cambia lo que venga.
    // El email (y su etiqueta) no se puede cambiar nunca.
    [HttpPatch("{id:int}")]
    public async Task<ActionResult<CuentaDto>> Modificar(int id, ModificarCuentaDto dto)
    {
        var usuario = await db.Usuarios.FindAsync(id);
        if (usuario is null) return NotFound();

        bool esPunto = usuario.TipoEmail != TipoEmail.Amason;
        if (esPunto && (dto.Rol is not null || dto.Departamento is not null || dto.PuedeEnviarExterno is not null))
            return this.Invalido(nameof(dto.Rol), "A un punto de recogida solo se le puede cambiar el nombre.");

        bool cambiaRol = dto.Rol is not null && dto.Rol != usuario.Rol;
        if (cambiaRol)
        {
            if (dto.Rol == Rol.PuntoRecogida)
                return this.Invalido(nameof(dto.Rol), "Una cuenta amaSón no puede ser punto de recogida.");
            if (EsYo(usuario))
                return this.Invalido(nameof(dto.Rol), "No puedes cambiarte tu propio rol (perderías el acceso al panel).");
        }

        string? departamento = null;
        if (dto.Departamento is not null && (departamento = Departamentos.Buscar(dto.Departamento)) is null)
            return this.Invalido(nameof(dto.Departamento), "Ese departamento no existe.");

        if (dto.Nombre is not null) usuario.Nombre = dto.Nombre.Trim();
        if (cambiaRol) usuario.Rol = dto.Rol!.Value;
        if (departamento is not null) usuario.Departamento = departamento;
        if (dto.PuedeEnviarExterno is not null) usuario.PuedeEnviarExterno = dto.PuedeEnviarExterno.Value;

        // El rol viaja dentro de la cookie / el JWT. Al cambiarlo se cambia el sello de seguridad:
        // sus sesiones abiertas dejan de valer y, al volver a entrar, tendrá los permisos nuevos.
        if (cambiaRol)
            await usuarios.UpdateSecurityStampAsync(usuario);
        else
            await usuarios.UpdateAsync(usuario);

        return CuentaDto.Desde(usuario);
    }

    // Dar de baja: no puede entrar y sus sesiones abiertas (web y app) se cierran al momento.
    [HttpPost("{id:int}/desactivar")]
    public async Task<ActionResult<CuentaDto>> Desactivar(int id)
    {
        var usuario = await db.Usuarios.FindAsync(id);
        if (usuario is null) return NotFound();
        if (EsYo(usuario))
            return this.Invalido("id", "No puedes darte de baja a ti mismo.");

        usuario.Activo = false;
        await usuarios.UpdateSecurityStampAsync(usuario); // guarda también Activo
        return CuentaDto.Desde(usuario);
    }

    [HttpPost("{id:int}/reactivar")]
    public async Task<ActionResult<CuentaDto>> Reactivar(int id)
    {
        var usuario = await db.Usuarios.FindAsync(id);
        if (usuario is null) return NotFound();

        usuario.Activo = true;
        await usuarios.UpdateAsync(usuario);
        return CuentaDto.Desde(usuario);
    }

    // Si alguien olvida su contraseña: el admin le pone una provisional que tendrá que cambiar al entrar.
    // Cierra sus sesiones abiertas y quita el bloqueo por intentos fallidos.
    [HttpPost("{id:int}/restablecer-password")]
    public async Task<ActionResult<CuentaDto>> RestablecerPassword(int id, RestablecerPasswordDto dto)
    {
        var usuario = await db.Usuarios.FindAsync(id);
        if (usuario is null) return NotFound();
        if (EsYo(usuario))
            return this.Invalido("id", "Para cambiar tu propia contraseña usa /api/auth/cambiar-password.");

        // Identity comprueba las reglas de la contraseña y cambia el sello de seguridad.
        var codigo = await usuarios.GeneratePasswordResetTokenAsync(usuario);
        var resultado = await usuarios.ResetPasswordAsync(usuario, codigo, dto.PasswordNueva);
        if (!resultado.Succeeded)
            return this.ErroresIdentity(resultado, nameof(dto.PasswordNueva));

        usuario.DebeCambiarPassword = true;
        usuario.LockoutEnd = null;
        usuario.AccessFailedCount = 0;
        await usuarios.UpdateAsync(usuario);
        return CuentaDto.Desde(usuario);
    }

    private bool EsYo(Usuario usuario) => ClaimsUsuario.IdUsuario(User) == usuario.Id;
}

public record OpcionesCuentaDto(List<Rol> Roles, IReadOnlyList<string> Departamentos);

public record CrearCuentaDto(
    [Required, StringLength(64)] string Usuario,
    [Required, StringLength(100, MinimumLength = 2)] string Nombre,
    // Nullable + Required: si no viene, 400 (si no, valdría Ceo, el primer valor del enum)
    [Required] Rol? Rol,
    [Required] string Departamento,
    bool PuedeEnviarExterno,
    [Required] string PasswordInicial);

public record ModificarCuentaDto(
    [StringLength(100, MinimumLength = 2)] string? Nombre,
    Rol? Rol,
    string? Departamento,
    bool? PuedeEnviarExterno);

public record RestablecerPasswordDto([Required] string PasswordNueva);

// Lo que ve el admin de cada cuenta (nunca la entidad Usuario: tiene el hash de la contraseña).
public record CuentaDto(
    int Id,
    string Nombre,
    string Email,
    TipoEmail Tipo,
    Rol Rol,
    string? Departamento,
    string? EtiquetaCorreo,
    bool PuedeEnviarExterno,
    bool DebeCambiarPassword,
    bool Activo,
    bool Validado,
    bool Bloqueada)
{
    public static CuentaDto Desde(Usuario u) => new(
        u.Id, u.Nombre, u.Email ?? "", u.TipoEmail, u.Rol, u.Departamento, u.EtiquetaCorreo,
        u.PuedeEnviarExterno, u.DebeCambiarPassword, u.Activo, u.Validado,
        u.LockoutEnd is not null && u.LockoutEnd > DateTimeOffset.UtcNow);
}
