# amaSón · API de control de correos

Contexto para Claude Code. Responde siempre en **español**. El usuario es estudiante (product owner
del proyecto): explica las decisiones con claridad, sin dar nada por sabido, y da los comandos
listos para copiar en **PowerShell (Windows)**.

## El proyecto

- Proyecto de clase: somos una empresa de software ficticia; el cliente ficticio es **amaSón**
  (paquetería y logística), que pide un software de gestión a medida.
- Equipo con **Scrum**: sprints de 2 días, daily por la mañana. Unas dos semanas de plazo (desde el 10-11/12/2026).
- Los profesores esperan que usemos la IA a fondo.
- Partes del sistema:
  - **API**: ASP.NET Core Web API (.NET 10) + EF Core. Es esta carpeta. La consumen la web y la app.
  - **Web**: Angular (la hace el equipo, rama `rama-web`). Incluye el **webmail** y el **panel de administración**.
  - **App**: .NET MAUI. La usan repartidores, equipo de logística, jefe de logística y puntos de recogida/envío.
  - Los alumnos de primero hacen el **manual**. La **base de datos** definitiva está pendiente
    (se pidió a primero con plazo hasta el 17/12/2026; falta confirmar el motor: SQL Server, MySQL…).
    Mientras tanto desarrollamos con **SQLite** y datos de prueba.

## Ramas de Git (repo `alfonso908/amaSon`)

```
main                      ← rama del grupo. NUNCA trabajar ni hacer PR directamente aquí
 └── api
      └── api-correo
           └── api-correo-pruebas   ← aquí se trabaja
```

- Trabajar y hacer commits en `api-correo-pruebas`.
- Cuando algo funcione: Pull Request con **base `api-correo`** ← compare `api-correo-pruebas`.
  (Ya pasó una vez que un PR se fusionó en `main` por error y hubo que revertirlo.)
- Usuario de GitHub del alumno: `chanche0`. Las ramas `rama-adri`, `rama-alfonso`, `rama-dotnet`
  y `rama-web` son de compañeros: no tocarlas.
- Commits pequeños y con mensaje en español.

## Funcionalidades a construir

1. **Login** (hecho, pendiente de verificar): cookie para la web, JWT para MAUI.
2. **El admin (JefeAdministracion) acepta usuarios del correo interno**: alta, aprobar, desactivar,
   asignar rol y departamento, guardar la contraseña de aplicación de Gmail cifrada.
3. **El admin acepta clientes** en la lista de confianza: aprobar / rechazar / revocar.
   Los empleados pueden solicitar que se añada un cliente.
4. **Webmail**: empleados y jefes envían correos a internos y a externos aprobados; bandeja,
   enviados, leer, responder (hilos), eliminar.
5. **Recepción por IMAP**: un `BackgroundService` lee las cuentas; los remitentes aprobados van a
   la bandeja, los demás a `MensajeRetenido` (pendientes para el admin). Al aprobar, se entregan.

## Diseño del correo

- Cada empleado con correo tiene una **cuenta de Gmail gratuita propia** con estructura
  `nombre.amason@gmail.com`. La del CEO es `amason.empresa@gmail.com`. El "+departamento" en la
  dirección es solo estético.
- **Las cuentas las crea la empresa a mano** (Gmail no permite crearlas por API) y **los empleados
  nunca conocen la contraseña de Gmail**: entran en el webmail con su usuario de nuestra BD. Si la
  conocieran, podrían saltarse el webmail y la lista de confianza entrando en gmail.com.
- Cada cuenta usa una **contraseña de aplicación** de Google, guardada **cifrada** en `CuentaCorreo`
  con `ProtectorCredenciales` (ASP.NET Core Data Protection).
- **MailKit para todo**: SMTP para enviar (`smtp.gmail.com:587`, STARTTLS) e IMAP para leer
  (`imap.gmail.com:993`, SSL). Decidido: no usar `System.Net.Mail`.
- En desarrollo, el envío va a **Mailpit** (`localhost:1025`, web en `localhost:8025`).
- Los repartidores no tienen Gmail: entran en la app con un usuario de la BD.
- Los puntos de recogida se registran con su correo personal (`TipoEmail.Personal`), empiezan sin
  validar y, al validarse, pueden pasar a la lista de confianza.

## Reglas que NO se pueden romper

1. **Nunca decidir nada por la forma del email** (`.amason`, `+algo`). Cualquiera puede registrar
   `pepe.amason@gmail.com`. Todo se decide con `PoliticaCorreo`, contra la BD.
2. Comparar emails siempre con `NormalizadorEmail` (en Gmail quita puntos y el "+...").
3. **Lo que llega por IMAP es externo**, aunque el "De:" diga una dirección interna (se puede falsificar).
4. El remitente de un correo es **siempre el usuario autenticado**, nunca un campo del formulario.
5. Todas las comprobaciones en la API. En Angular / MAUI solo avisos visuales.
6. **Comprobar propiedad**: un usuario solo puede leer / borrar sus propios mensajes (evitar IDOR).
   Cada endpoint así necesita un test.
7. **DTOs** en las respuestas, nunca entidades (`CuentaCorreo` jamás debe salir en un JSON).
8. **Ningún secreto en Git**: contraseñas de aplicación y `Jwt:Clave` de producción en
   `dotnet user-secrets` o variables de entorno. La clave de `appsettings.Development.json` es solo de pruebas.
9. En Angular, nunca `[innerHTML]` ni `bypassSecurityTrustHtml` con contenido de correos.

## Autenticación (ya implementada)

- `Usuario : IdentityUser<int>`; `AmasonDbContext : IdentityUserContext<Usuario, int>`.
- El rol es `Usuario.Rol` (enum `Rol`: Ceo, JefeAdministracion, JefeLogistica, Logistica,
  Repartidor, PuntoRecogida) y se añade como claim (`FabricaClaimsUsuario` / `ClaimsUsuario`).
  No se usan las tablas de roles de Identity.
- Esquema mixto `CookieOJwt`: con cabecera `Bearer` se valida JWT; si no, la cookie `amason_sesion`
  (HttpOnly, SameSite=Strict, Secure). Sin sesión → 401, sin permiso → 403 (nada de redirecciones).
- Endpoints: `POST /api/auth/login` (cookie), `POST /api/auth/token` (JWT), `POST /api/auth/logout`,
  `GET /api/auth/yo`.
- Login: se busca por `EmailNormalizado`; no entran usuarios inactivos ni sin validar;
  bloqueo tras 5 intentos; siempre el mismo 401.

## Estructura del código

```
Amason.sln
src/Amason.Api/
  Auth/          Jwt.cs (OpcionesJwt, GeneradorJwt), ClaimsUsuario.cs
  Controllers/   AuthController, WebmailController (GET /api/webmail/destinatario)
  Correo/        NormalizadorEmail, PoliticaCorreo, IEnvioCorreo / ILectorCorreo, EnvioCorreoSmtp
  Data/          AmasonDbContext, DatosPrueba (solo en Development)
  Domain/        Entidades (Usuario, CuentaCorreo, ContactoExterno, Mensaje,
                 MensajeDestinatario, MensajeRetenido), Enums
  Amason.Api.http   peticiones de prueba (lanzar primero la del token)
tests/Amason.Api.Tests/
  NormalizadorEmailTests, PoliticaCorreoTests (BD en memoria),
  AuthTests + FabricaApi (WebApplicationFactory con SQLite temporal)
```

- Nombres de clases, métodos, variables y tests **en español**, como el código existente.
- Usuarios de prueba (contraseña `Amason123!`): amason.empresa@gmail.com (Ceo),
  laura.amason@gmail.com (JefeAdministracion), juan.amason@gmail.com (Logistica),
  antiguo.amason@gmail.com (dado de baja), punto.centro@example.com (punto sin validar).
  Contactos: cliente.aprobado@example.com, desconocido@example.com (pendiente), revocado@example.com.

## Comandos

```powershell
dotnet test                                              # siempre antes de hacer commit
dotnet run --project src/Amason.Api --launch-profile https   # https://localhost:7001/scalar
```
- Si cambia el modelo de datos, borrar `src/Amason.Api/amason.db` (se usa `EnsureCreated`;
  migraciones de EF Core cuando el modelo esté estable).

## Estado y siguiente paso

- Hecho: esqueleto, normalizador, política de correo, envío SMTP, login con Identity.
- **El código del login se escribió sin compilar**: lo primero es `dotnet build` + `dotnet test`
  y corregir lo que falle.
- Siguiente: paso 2 (admin gestiona usuarios internos), luego 3 (lista de confianza),
  4 (webmail enviar/leer) y 5 (IMAP).
- Pendiente de decidir: si un destinatario no está autorizado, ¿se rechaza el mensaje entero?
  (propuesta: sí, y devolver `noAutorizados[]`).
