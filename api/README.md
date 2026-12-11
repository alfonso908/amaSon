# amaSón · API de control de correos

Esqueleto de la Web API (ASP.NET Core, .NET 10) con la lógica de la lista de confianza.

## Qué incluye

- **Login** (ASP.NET Core Identity): `POST /api/auth/login` (cookie, para la web), `POST /api/auth/token` (JWT, para la app MAUI), `POST /api/auth/logout` y `GET /api/auth/yo`. El rol del usuario va dentro de la cookie / JWT, así que `[Authorize(Roles = "JefeAdministracion")]` funciona igual en los dos casos.

- **Entidades y BD** (EF Core + SQLite): Usuario, CuentaCorreo, ContactoExterno, Mensaje, MensajeDestinatario, MensajeRetenido.
- **Datos de prueba** que se cargan solos al arrancar (CEO, jefa de administración, un empleado activo, uno dado de baja, un punto de recogida y tres contactos externos: aprobado, pendiente y revocado).
- **NormalizadorEmail**: pasa cualquier email a su forma canónica (en Gmail quita puntos y el "+...").
- **PoliticaCorreo**: decide si un destinatario es Interno, ExternoAprobado o NoAutorizado. **Siempre contra la BD, nunca por la forma del email.**
- **EnvioCorreoSmtp** (MailKit): envía por SMTP. En desarrollo apunta a Mailpit; con Gmail, a smtp.gmail.com.
- **Endpoint** `GET /api/webmail/destinatario?email=...` para probar la política.
- **Tests xUnit** de la normalización y de la política.

## Requisitos

- .NET 10 SDK
- (Opcional) Docker para Mailpit

## Arrancar

En Visual Studio: doble clic en `Amason.sln`, F5 para arrancar la API y
*Prueba → Explorador de pruebas* para los tests.

Desde terminal:

```bash
dotnet test                                # pasa los tests
dotnet run --project src/Amason.Api --launch-profile https
```

Al arrancar, abrid `https://localhost:7001/scalar` para probar la API desde el navegador,
o usad el fichero `src/Amason.Api/Amason.Api.http` desde Visual Studio / Rider.

## Usuarios de prueba

Todos con la contraseña `Amason123!` (solo desarrollo):

| Email | Rol | Puede entrar |
|---|---|---|
| amason.empresa@gmail.com | Ceo | Sí |
| laura.amason@gmail.com | JefeAdministracion | Sí |
| juan.amason@gmail.com | Logistica | Sí |
| antiguo.amason@gmail.com | Logistica (dado de baja) | No |
| punto.centro@example.com | PuntoRecogida (sin validar) | No |

**Si cambia el modelo de datos, borrad `src/Amason.Api/amason.db`** y se volverá a crear al arrancar.

## Mailpit (para probar envíos sin mandar correos reales)

```bash
docker run -d -p 8025:8025 -p 1025:1025 axllent/mailpit
```
Sin Docker: descargad `mailpit.exe` de las releases de GitHub (axllent/mailpit) y ejecutadlo.
Los correos "enviados" se ven en http://localhost:8025

## Pasar a Gmail (solo para la demo)

Con user-secrets, sin tocar `appsettings.json`:

```bash
cd src/Amason.Api
dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"
dotnet user-secrets set "Smtp:Puerto" "587"
dotnet user-secrets set "Smtp:UsarStartTls" "true"
dotnet user-secrets set "Smtp:SinAutenticacion" "false"
```

En producción, la clave del JWT también va por user-secrets o variable de entorno:
`dotnet user-secrets set "Jwt:Clave" "una-clave-larga-y-aleatoria-de-al-menos-32-caracteres"`
Las contraseñas de aplicación de cada cuenta se guardan **cifradas** en la tabla CuentaCorreo
(con `ProtectorCredenciales.Cifrar`), nunca en texto plano ni en Git.

## Reglas del equipo

1. Nunca decidir por la forma del email (`.amason`, `+departamento`). Siempre `PoliticaCorreo`.
2. Lo que llega por IMAP es externo aunque el "De:" diga una dirección interna.
3. Todas las comprobaciones en la API. En Angular, solo avisos visuales.
4. En Angular, nada de `[innerHTML]` con contenido de correos.
5. Ninguna contraseña en el repositorio.

## Siguientes pasos

1. ~~Login con Identity (cookie + JWT)~~ ✔
2. Admin: aceptar / dar de alta / desactivar usuarios internos.
3. Admin: lista de confianza (aprobar / rechazar / revocar clientes).
4. Endpoints del webmail: enviar, bandeja, enviados, leer.
5. `BackgroundService` de IMAP: leer cuentas, entregar a aprobados, retener el resto.
6. Cuando el modelo esté estable: cambiar `EnsureCreated` por migraciones de EF Core.
