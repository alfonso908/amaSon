using AmaSon.Aplicacion.CajaNegra;
using AmaSon.Aplicacion.Comun;
using AmaSon.Aplicacion.Permisos;
using AmaSon.Dominio.Entidades;
using AmaSon.Infraestructura.Datos;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AmaSon.Aplicacion.Autenticacion;

public sealed record PeticionLogin(string Usuario, string Password);
public sealed record PeticionRefresh(string TokenRefresh);
public sealed record PeticionRecuperar(string Email);
public sealed record PeticionRestablecer(string Token, string Password);

public sealed record PerfilUsuario(
    int Id, string Nombre, string? Apellidos, string? Email, string? NombreUsuario, string Rol,
    bool EsEmpleado, string? Departamento, string? EstadoPunto, int? IdCliente, List<PermisoUsuario> Permisos, string? Idioma = null,
    bool EsEmpresa = false);

/// <summary>Con una contraseña provisional no hay sesión: solo TokenCambioPassword, para ponerse una propia en /restablecer.</summary>
public sealed record RespuestaSesion(string TokenAcceso, DateTime ExpiraAcceso, string TokenRefresh, PerfilUsuario Perfil, string? TokenCambioPassword = null);

public sealed class ServicioAutenticacion(
    AmasonContext bd,
    IPasswordHasher<Usuario> hasher,
    ServicioTokens tokens,
    ServicioPermisos permisos,
    ServicioCajaNegra cajaNegra,
    IServiceScopeFactory scopes,
    AmaSon.Infraestructura.Correo.DireccionWeb web,
    ILogger<ServicioAutenticacion> log)
{
    public const int LongitudMinimaPassword = 8;
    private const string MensajeLoginIncorrecto = "Usuario o contraseña incorrectos.";
    // Hash de una contraseña cualquiera: se comprueba aunque el usuario no exista, para que el tiempo de respuesta no lo delate
    private static readonly string HashFicticio = new PasswordHasher<Usuario>().HashPassword(new Usuario(), Guid.NewGuid().ToString());

    /// <summary>Lo que tarda como poco un acceso fallido o pedir una contraseña nueva: si no, el tiempo delata qué cuentas existen.</summary>
    private static readonly TimeSpan TiempoMinimo = TimeSpan.FromMilliseconds(600);

    /// <summary>Entra con email o con nombre de usuario y la contraseña de la aplicación.</summary>
    public async Task<RespuestaSesion> IniciarSesionAsync(PeticionLogin p, CancellationToken ct = default)
    {
        var inicio = TimeProvider.System.GetTimestamp();
        try
        {
            return await ComprobarYEntrarAsync(p, ct);
        }
        catch (ExcepcionNegocio)
        {
            await EsperarAsync(inicio, ct);
            throw;
        }
    }

    private static Task EsperarAsync(long inicio, CancellationToken ct) =>
        TiempoMinimo - TimeProvider.System.GetElapsedTime(inicio) is { Ticks: > 0 } falta ? Task.Delay(falta, ct) : Task.CompletedTask;

    private async Task<RespuestaSesion> ComprobarYEntrarAsync(PeticionLogin p, CancellationToken ct)
    {
        var texto = p.Usuario?.Trim() ?? "";
        if (texto.Length == 0 || string.IsNullOrEmpty(p.Password))
            throw new ExcepcionNegocio(400, "Escribe tu usuario o correo y tu contraseña.");

        var u = await bd.Usuario.Include(x => x.IdRolNavigation)
            .FirstOrDefaultAsync(x => x.Email == texto || x.NombreUsuario == texto, ct);

        if (u is null)
        {
            hasher.VerifyHashedPassword(new Usuario(), HashFicticio, p.Password);
            throw new ExcepcionNegocio(401, MensajeLoginIncorrecto);
        }

        if (u.BloqueadoHasta > DateTime.Now)
            throw new ExcepcionNegocio(429, BloqueoTexto(u.BloqueadoHasta.Value));

        var verificacion = hasher.VerifyHashedPassword(u, u.PasswordHash, p.Password);
        if (verificacion == PasswordVerificationResult.Failed || u.Activo == false)
        {
            // Demasiados intentos seguidos: el trigger bloquea la cuenta un rato (configuracion: intentos_login_maximos, minutos_bloqueo_login)
            u.IntentosFallidos = (sbyte)Math.Min(u.IntentosFallidos + 1, sbyte.MaxValue);
            await bd.SaveChangesAsync(ct);
            await bd.Entry(u).ReloadAsync(ct);
            throw new ExcepcionNegocio(u.BloqueadoHasta > DateTime.Now ? 429 : 401,
                u.BloqueadoHasta > DateTime.Now ? BloqueoTexto(u.BloqueadoHasta.Value) : MensajeLoginIncorrecto);
        }

        // Un punto de recogida entra cuando la empresa aprueba su solicitud (el trigger pone validado)
        if (!u.Validado && u.IdRolNavigation.Nombre == "PuntoRecogida")
            throw new ExcepcionNegocio(403, "Tu solicitud como punto de recogida todavía no está aprobada. Te avisaremos por correo cuando lo esté.");

        if (verificacion == PasswordVerificationResult.SuccessRehashNeeded)
            u.PasswordHash = hasher.HashPassword(u, p.Password);
        u.UltimoAcceso = DateTime.Now;
        u.IntentosFallidos = 0;
        u.BloqueadoHasta = null;
        await bd.SaveChangesAsync(ct);

        if (u.DebeCambiarPassword)
        {
            var cambio = tokens.CrearRecuperacion(u.IdUsuario, u.PasswordHash);
            await GuardarTokenAsync(u.IdUsuario, "recuperacion_password", cambio, ct);
            return new RespuestaSesion("", DateTime.MinValue, "", await PerfilAsync(u, ct), cambio.Token);
        }
        return await SesionAsync(u, ct);
    }

    /// <summary>Cada token de refresco sirve una sola vez: se revoca y se da uno nuevo.</summary>
    public async Task<RespuestaSesion> RefrescarAsync(PeticionRefresh p, CancellationToken ct = default)
    {
        var validado = string.IsNullOrWhiteSpace(p.TokenRefresh) ? null : await tokens.ValidarAsync(p.TokenRefresh, PropositoToken.Refresh);
        var guardado = validado is null ? null : await TokenGuardadoAsync(p.TokenRefresh, "refresco", ct);
        var u = guardado is null ? null : await bd.Usuario.Include(x => x.IdRolNavigation).FirstOrDefaultAsync(x => x.IdUsuario == validado!.IdUsuario, ct);
        if (u is null || u.Activo == false || validado!.Sello != ServicioTokens.Sello(u.PasswordHash))
            throw new ExcepcionNegocio(401, "La sesión ha caducado. Vuelve a iniciar sesión.");
        // Se gasta en una sola orden: si llega varias veces a la vez, solo entra una
        if (await bd.TokenUsuario.Where(t => t.IdTokenUsuario == guardado!.IdTokenUsuario && !t.Revocado)
                .ExecuteUpdateAsync(t => t.SetProperty(x => x.Revocado, true), ct) == 0)
            throw new ExcepcionNegocio(401, "La sesión ha caducado. Vuelve a iniciar sesión.");
        return await SesionAsync(u, ct);
    }

    /// <summary>Cierra la sesión en este dispositivo: su token de refresco deja de valer.</summary>
    /// <summary>Devuelve de quién era la sesión, para la caja negra: al salir puede que ya no tenga un token de acceso válido.</summary>
    public async Task<int?> CerrarSesionAsync(PeticionRefresh p, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(p.TokenRefresh)) return null;
        var hash = ServicioTokens.Hash(p.TokenRefresh);
        var sesion = bd.TokenUsuario.Where(t => t.TokenHash == hash && t.Tipo == "refresco");
        var id = await sesion.Select(t => (int?)t.IdUsuario).FirstOrDefaultAsync(ct);
        await sesion.ExecuteUpdateAsync(t => t.SetProperty(x => x.Revocado, true), ct);
        return id;
    }

    /// <summary>Un token de acceso deja de valer en cuanto se desactiva la cuenta o cambia la contraseña, sin esperar a que caduque.</summary>
    public async Task<bool> SigueValiendoAsync(int idUsuario, string? sello, CancellationToken ct = default) =>
        await bd.Usuario.Where(u => u.IdUsuario == idUsuario && u.Activo != false).Select(u => u.PasswordHash).FirstOrDefaultAsync(ct) is { } hash
        && sello == ServicioTokens.Sello(hash);

    public async Task<PerfilUsuario> PerfilAsync(int idUsuario, CancellationToken ct = default)
    {
        var u = await bd.Usuario.Include(x => x.IdRolNavigation).FirstOrDefaultAsync(x => x.IdUsuario == idUsuario, ct)
            ?? throw new ExcepcionNegocio(401, "La sesión ha caducado. Vuelve a iniciar sesión.");
        return await PerfilAsync(u, ct);
    }

    /// <summary>
    /// Envía un enlace para cambiar la contraseña. Responde igual exista o no la cuenta.
    /// Los trabajadores no la recuperan así: se la cambia el administrador.
    /// </summary>
    public async Task SolicitarRecuperacionAsync(PeticionRecuperar p, CancellationToken ct = default)
    {
        var emailBase = CorreoBase(p.Email);
        if (emailBase is null)
            throw new ExcepcionNegocio(400, "Escribe un correo válido.");

        var inicio = TimeProvider.System.GetTimestamp();
        var u = await bd.Usuario.FirstOrDefaultAsync(x => x.EmailBase == emailBase && x.Activo != false, ct);
        if (u is not null && !await bd.Empleado.AnyAsync(e => e.IdUsuario == u.IdUsuario, ct))
            await PrepararRecuperacionAsync(u, ct);
        await EsperarAsync(inicio, ct);
    }

    private async Task PrepararRecuperacionAsync(Usuario u, CancellationToken ct)
    {

        var token = tokens.CrearRecuperacion(u.IdUsuario, u.PasswordHash);
        await GuardarTokenAsync(u.IdUsuario, "recuperacion_password", token, ct);
        var enlace = $"{web.Restablecer}?token={Uri.EscapeDataString(token.Token)}";
        // El correo sale aparte, sin que la respuesta lo espere: lo que tarda el servidor de correo también delataría la cuenta
        _ = Task.Run(() => EnviarRecuperacionAsync(u, enlace), CancellationToken.None);
    }

    private async Task EnviarRecuperacionAsync(Usuario u, string enlace)
    {
        try
        {
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<CorreoSistema>().EnviarAsync(u.Email!,
                "Cambia tu contraseña de amaSón",
                $"Hola, {u.Nombre}:\n\nPara elegir una contraseña nueva, abre este enlace (caduca en 30 minutos):\n\n{enlace}\n\n" +
                "Si no lo has pedido tú, ignora este correo: tu contraseña no cambia.\n\namaSón", CancellationToken.None);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "No se ha podido enviar el correo de recuperación al usuario {Id}", u.IdUsuario);
            await cajaNegra.RegistrarAsync(new EntradaCajaNegra(u.IdUsuario, "enviar_recuperacion", "usuario", u.IdUsuario,
                "No se ha podido enviar el correo de recuperación", false));
        }
    }

    /// <summary>Cambia la contraseña con el enlace de recuperación. Devuelve el id del usuario.</summary>
    public async Task<int> RestablecerAsync(PeticionRestablecer p, CancellationToken ct = default)
    {
        ValidarPassword(p.Password);
        var validado = string.IsNullOrWhiteSpace(p.Token) ? null : await tokens.ValidarAsync(p.Token, PropositoToken.Recuperacion);
        var guardado = validado is null ? null : await TokenGuardadoAsync(p.Token, "recuperacion_password", ct);
        var u = guardado is null ? null : await bd.Usuario.FirstOrDefaultAsync(x => x.IdUsuario == validado!.IdUsuario, ct);
        if (u is null || u.Activo == false || validado!.Sello != ServicioTokens.Sello(u.PasswordHash))
            throw new ExcepcionNegocio(400, "El enlace no es válido o ha caducado. Pide uno nuevo.");

        if (hasher.VerifyHashedPassword(u, u.PasswordHash, p.Password) != PasswordVerificationResult.Failed)
            throw new ExcepcionNegocio(400, "La contraseña nueva tiene que ser distinta de la anterior.");
        u.PasswordHash = hasher.HashPassword(u, p.Password);
        u.DebeCambiarPassword = false;
        u.IntentosFallidos = 0;
        u.BloqueadoHasta = null;
        guardado!.FechaUso = DateTime.Now;
        // Con la contraseña nueva, las sesiones abiertas con la antigua se cierran
        await bd.TokenUsuario.Where(t => t.IdUsuario == u.IdUsuario && t.Tipo == "refresco" && !t.Revocado)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.Revocado, true), ct);
        await bd.SaveChangesAsync(ct);
        return u.IdUsuario;
    }

    public static void ValidarPassword(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < LongitudMinimaPassword
            || !password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            throw new ExcepcionNegocio(400, $"La contraseña debe tener al menos {LongitudMinimaPassword} caracteres, con letras y números.");
    }

    /// <summary>Igual que fn_correo_base: sin "+algo", en minúsculas y, en Gmail, sin puntos. Null si no parece un correo.</summary>
    public static string? CorreoBase(string? email)
    {
        var e = email?.Trim().ToLowerInvariant();
        var arroba = e?.IndexOf('@') ?? -1;
        if (e is null || arroba <= 0 || arroba != e.LastIndexOf('@') || arroba == e.Length - 1)
            return null;
        var local = e[..arroba];
        var mas = local.IndexOf('+');
        if (mas >= 0) local = local[..mas];
        var dominio = e[(arroba + 1)..];
        return dominio is "gmail.com" or "googlemail.com" ? local.Replace(".", "") + "@gmail.com" : local + "@" + dominio;
    }

    private async Task<RespuestaSesion> SesionAsync(Usuario u, CancellationToken ct)
    {
        var acceso = tokens.CrearAcceso(u.IdUsuario, u.Nombre, u.IdRolNavigation.Nombre, u.PasswordHash);
        var refresh = tokens.CrearRefresh(u.IdUsuario, u.PasswordHash);
        await GuardarTokenAsync(u.IdUsuario, "refresco", refresh, ct);
        return new RespuestaSesion(acceso.Token, acceso.Expira, refresh.Token, await PerfilAsync(u, ct));
    }

    /// <summary>token_usuario guarda solo el hash: con la base de datos no se puede usar ningún token.</summary>
    private async Task GuardarTokenAsync(int idUsuario, string tipo, TokenEmitido token, CancellationToken ct)
    {
        bd.TokenUsuario.Add(new TokenUsuario
        {
            IdUsuario = idUsuario, Tipo = tipo, TokenHash = ServicioTokens.Hash(token.Token),
            FechaCreacion = DateTime.Now, FechaCaducidad = token.Expira.ToLocalTime(),
        });
        await bd.SaveChangesAsync(ct);
    }

    private Task<TokenUsuario?> TokenGuardadoAsync(string token, string tipo, CancellationToken ct)
    {
        var hash = ServicioTokens.Hash(token);
        return bd.TokenUsuario.FirstOrDefaultAsync(t => t.TokenHash == hash && t.Tipo == tipo && !t.Revocado
                                                         && t.FechaUso == null && t.FechaCaducidad > DateTime.Now, ct);
    }

    private static string BloqueoTexto(DateTime hasta) =>
        $"Has fallado la contraseña demasiadas veces. Vuelve a intentarlo a partir de las {hasta:HH:mm}.";

    private async Task<PerfilUsuario> PerfilAsync(Usuario u, CancellationToken ct)
    {
        var departamento = await bd.Empleado.Where(e => e.IdUsuario == u.IdUsuario)
            .Select(e => e.IdDepartamentoNavigation.Nombre).FirstOrDefaultAsync(ct);
        var esEmpleado = departamento is not null;
        var estadoPunto = await bd.PuntoColaborador.Where(pc => pc.IdUsuario == u.IdUsuario).Select(pc => pc.Estado).FirstOrDefaultAsync(ct);
        var cliente = await bd.Cliente.Where(c => c.IdUsuario == u.IdUsuario).Select(c => new { c.IdCliente, c.Tipo }).FirstOrDefaultAsync(ct);
        var lista = esEmpleado ? await permisos.DeUsuarioAsync(u.IdUsuario, ct) : [];
        var idioma = u.IdIdioma is null ? null : await bd.Idioma.Where(i => i.IdIdioma == u.IdIdioma).Select(i => i.Codigo).FirstOrDefaultAsync(ct);

        return new PerfilUsuario(u.IdUsuario, u.Nombre, u.Apellidos, u.Email, u.NombreUsuario, u.IdRolNavigation.Nombre.ToLowerInvariant(),
            esEmpleado, departamento, estadoPunto, cliente?.IdCliente, lista, idioma, cliente?.Tipo == "empresa");
    }
}
