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
  - **Web**: Angular (la hace el equipo, rama `rama-web`). Incluye el **correo interno**, el
    **correo externo** y el **panel de administración**.
  - **App**: .NET MAUI. La usan repartidores, equipo de logística, jefe de logística y puntos de recogida/envío.
  - Los alumnos de primero hacen el **manual**. La **base de datos** es **MySQL 8**: primero
    entregó la v10 y la adaptamos al diseño del correo en `bd/amason_esquema_v11.sql`
    (cambios explicados en `bd/CAMBIOS_v11.md`, pruebas en `bd/pruebas_v11.sql`).
    **La carpeta `bd/` NO se sube a GitHub** (excluida en `.git/info/exclude`): el alumno se la pasa
    a mano a sus compañeros. Nunca hacer `git add` de `bd/` ni forzarlo. La BD también
    hace cumplir las reglas con triggers (errores `error.xxx` que la API debe traducir).
    De momento la API sigue desarrollándose con **SQLite** y datos de prueba; para MySQL usar el
    proveedor de Oracle `MySql.EntityFrameworkCore` 10.x (Pomelo no llega a .NET 10).
  - `NormalizadorEmail` sigue la misma regla que `email_base` / `fn_correo_base` de la BD:
    minúsculas, sin "+..." en todos los dominios y, en Gmail, sin puntos.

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

## Diseño del correo (decidido en la reunión del 14/12/2026)

### Cuentas
- Empleados (CEO incluido) y repartidores tienen una **cuenta amaSón** `usuario@amason.com` con
  contraseña propia en nuestra BD (`TipoEmail.Amason`). **`amason.com` NO es un dominio real**: es
  solo un identificador. Nunca se envía nada por SMTP a una dirección `@amason.com`.
- **El admin (JefeAdministracion) crea las cuentas** con una contraseña inicial; el empleado
  **tiene que cambiarla en su primer acceso** (`DebeCambiarPassword`). Si la olvida, la restablece el admin.
- **Puntos de recogida**: no tienen cuenta amaSón. Solicitan el alta rellenando un **formulario**
  (endpoint público) con su **correo personal** (`TipoEmail.Personal`); empiezan sin validar
  (`Validado = false`) y no pueden entrar hasta que el admin los acepta. Al validarse, pueden pasar
  a la lista de confianza.

### Correo interno (chat con forma de correo)
- Mensajes entre cuentas amaSón (`juan@amason.com` → `laura@amason.com`). **Solo existen en nuestra
  BD** (`OrigenMensaje.Interno`); nunca pasan por Gmail.
- Lo usan **todas las cuentas amaSón** (repartidores incluidos). **Los puntos de recogida no.**
- Primera versión: varios destinatarios y respuestas en hilo; sin tiempo real ni adjuntos.

### Correo externo
- Solo pueden escribir fuera los empleados con **`PuedeEnviarExterno`** (lo marca el admin al crear
  la cuenta), y solo a contactos **aprobados en la lista de confianza**.
- Todo sale por **una única cuenta de Gmail de la empresa: `amason.empresa@gmail.com`**, con una
  **etiqueta por empleado**: `amason.empresa+juan@gmail.com`, nombre visible "Juan Pérez · amaSón".
  La API añade la etiqueta sola; el empleado nunca la escribe.
- La **etiqueta** (`Usuario.EtiquetaCorreo`) es la parte de usuario del login (`juan@amason.com` →
  `juan`). Es **única, no se cambia y no se reutiliza** cuando alguien se da de baja (los usuarios
  nunca se borran, solo se desactivan), para que las respuestas no lleguen a otra persona.
- La **contraseña de aplicación** de esa cuenta va en `user-secrets` (`CuentaEmpresa:PasswordAplicacion`).
  Nadie entra en gmail.com: si alguien la conociera, podría saltarse la lista de confianza.
- **Recepción por IMAP**: se lee esa única bandeja y cada correo se **entrega según la etiqueta**
  (`PoliticaCorreo.DestinatarioDeEntranteAsync`). Sin etiqueta, con etiqueta desconocida o de un
  empleado sin permiso externo → **pendientes del admin** (`MensajeRetenido` sin destinatario).
  **Lo que llega NO pasa por la lista de confianza** (cambio del product owner, 14/12/2026): con una
  etiqueta válida se entrega aunque el remitente no esté aprobado. La lista solo limita a quién se
  **escribe**: un remitente nuevo entra como Pendiente y no se le puede contestar hasta que el admin lo
  apruebe. Solo se descarta lo de un remitente **Rechazado**.
- Un mensaje externo **no mezcla** destinatarios internos y externos. Si algún destinatario no está
  autorizado, **se rechaza el mensaje entero** y se devuelve `noAutorizados[]`.
- **Privacidad**: los correos externos de un empleado **solo los ve él**. El admin solo ve los retenidos.
- **MailKit para todo**: SMTP para enviar (`smtp.gmail.com:587`, STARTTLS) e IMAP para leer
  (`imap.gmail.com:993`, SSL). Decidido: no usar `System.Net.Mail`.
- En desarrollo, el envío va a **Mailpit** (`localhost:1025`, web en `localhost:8025`).
- **Probado con la cuenta real (15/12/2026)**: Gmail **reescribe el `From`** y quita la `+etiqueta`
  (sale como "Elena Gómez Prieto · amaSón" <amason.empresa@gmail.com>), pero respeta el nombre visible y el
  **`Reply-To` con la etiqueta**: la respuesta llegó por IMAP a la etiqueta, se entregó a Elena y quedó en
  el mismo hilo (`In-Reply-To`). Por eso el `Reply-To` es imprescindible: no quitarlo.

## Funcionalidades a construir

1. **Login** (hecho): cookie para la web, JWT para MAUI, cambio de contraseña obligatorio.
2. **El admin gestiona cuentas**: alta de cuentas amaSón (contraseña inicial, rol, departamento,
   permiso externo), desactivar, restablecer contraseña; formulario público de solicitud de
   puntos de recogida y aceptar / rechazar.
3. **El admin gestiona la lista de confianza**: aprobar / rechazar / revocar.
   Los empleados pueden solicitar que se añada un cliente.
4. **Correo interno**: enviar, bandeja, enviados, leer, responder (hilos), eliminar.
5. **Correo externo**: enviar por la cuenta de empresa con etiqueta; `BackgroundService` de IMAP
   que entrega por etiqueta (o retiene si no hay etiqueta válida); al rechazar un remitente, se descartan.

## Reglas que NO se pueden romper

1. **Nunca decidir si nos fiamos de alguien por la forma del email** (`@amason.com`, `+algo`).
   Todo se decide con `PoliticaCorreo`, contra la BD. La etiqueta `+juan` **solo sirve para saber a
   quién entregar** un correo que llega, nunca para confiar en el remitente.
2. Comparar emails siempre con `NormalizadorEmail` (en Gmail quita puntos y el "+...").
3. **Lo que llega por IMAP es externo**, aunque el "De:" diga una dirección interna (se puede falsificar).
4. El remitente de un correo es **siempre el usuario autenticado**, nunca un campo del formulario.
5. Todas las comprobaciones en la API. En Angular / MAUI solo avisos visuales.
6. **Comprobar propiedad**: un usuario solo puede leer / borrar sus propios mensajes (evitar IDOR).
   Cada endpoint así necesita un test.
7. **DTOs** en las respuestas, nunca entidades (`Usuario` jamás debe salir tal cual en un JSON).
8. **Ningún secreto en Git**: la contraseña de aplicación de Gmail y `Jwt:Clave` de producción en
   `dotnet user-secrets` o variables de entorno. La clave de `appsettings.Development.json` es solo de pruebas.
9. En Angular, nunca `[innerHTML]` ni `bypassSecurityTrustHtml` con contenido de correos.
10. **Nunca enviar por SMTP a una dirección `@amason.com`** (no es un dominio nuestro).

## Autenticación (implementada)

- `Usuario : IdentityUser<int>`; `AmasonDbContext : IdentityUserContext<Usuario, int>`.
- El rol es `Usuario.Rol` (enum `Rol`: Ceo, JefeAdministracion, JefeLogistica, Logistica,
  Repartidor, PuntoRecogida) y se añade como claim (`FabricaClaimsUsuario` / `ClaimsUsuario`).
  No se usan las tablas de roles de Identity.
- Esquema mixto `CookieOJwt`: con cabecera `Bearer` se valida JWT; si no, la cookie `amason_sesion`
  (HttpOnly, SameSite=Strict, Secure). Sin sesión → 401, sin permiso → 403 (nada de redirecciones).
- Endpoints: `POST /api/auth/login` (cookie), `POST /api/auth/token` (JWT), `POST /api/auth/logout`,
  `GET /api/auth/yo`, `POST /api/auth/cambiar-password`.
- Login: se busca por `EmailNormalizado`; no entran usuarios inactivos ni sin validar;
  bloqueo tras 5 intentos; siempre el mismo 401.
- **Contraseña provisional**: con `DebeCambiarPassword` la sesión lleva el claim
  `debe_cambiar_password` y `MiddlewarePasswordProvisional` devuelve 403 en todo salvo los
  endpoints marcados con `[PermitirConPasswordProvisional]` (`yo`, `logout`, `cambiar-password`).
- **Sesión válida**: la cookie y el JWT llevan el sello de seguridad (`ClaimsUsuario.SelloSeguridad`).
  `MiddlewareSesionValida` comprueba en cada petición que la cuenta sigue activa y validada y que el
  sello coincide; si no, la petición sigue como anónima (401 en lo protegido). Por eso, al
  desactivar, rechazar un punto, cambiar o restablecer la contraseña o **cambiar el rol**, hay que
  cambiar el sello (`UpdateSecurityStampAsync`; `ChangePasswordAsync` / `ResetPasswordAsync` ya lo hacen).
- Errores de Identity en español (`ErroresIdentityEs`). Respuestas de error con
  `RespuestasError`: 400 `ValidationProblem` por campo, 409 `Problem` con `detail`.

## Panel del admin y puntos de recogida (paso 2, hecho)

- `/api/admin/cuentas` y `/api/admin/puntos`: solo `[Authorize(Roles = nameof(Rol.JefeAdministracion))]`
  (la CEO tampoco). El admin no puede desactivarse, cambiarse el rol ni restablecer su propia contraseña.
- Alta: `usuario` → `usuario@amason.com`, etiqueta = usuario, contraseña provisional. Etiquetas
  usadas (también de bajas) → 409. Departamentos: lista fija `Departamentos.Todos` (= tabla de la BD).
- `POST /api/puntos/solicitud`: público, con límite por IP (`LimitesPeticiones.FormularioPublico`,
  `FormularioPublico:SolicitudesPorHora`). Responde siempre 202 aunque el correo o el CIF ya existan
  (no revela qué correos tienen cuenta). Crea `Usuario` (Personal, sin validar) + `PuntoColaborador`.
- Aceptar un punto: `Validado = true` y su correo se propone (Pendiente) en la lista de confianza.

## Lista de confianza (paso 3, hecho)

- Reglas en `Correo/ListaConfianza` (las mismas que la BD):
  - `ProblemaConEmail` rechaza las direcciones `@amason.com` y el buzón de la empresa, con o sin etiqueta.
  - `PuedePasarA` define los cambios de estado permitidos:
    - aprobar desde cualquier estado distinto de Aprobado;
    - rechazar solo uno Pendiente;
    - revocar solo uno Aprobado;
    - nunca volver a Pendiente.
- `/api/admin/contactos` (solo JefeAdministracion): listar (`?estado=`, `?origen=`), añadir (queda
  Aprobado, `Origen = Manual`), aprobar, rechazar y revocar. Se guarda quién lo resolvió y cuándo.
- `/api/contactos` (solo cuentas amaSón con `PuedeEnviarExterno`; si no, 403):
  - `GET` contactos aprobados (solo correo y nombre, `?buscar=`).
  - `POST /solicitudes` pide uno (Pendiente, `SolicitadoPorId` = usuario autenticado, motivo obligatorio).
  - `GET /solicitudes` solo las suyas.
- `ContactoExterno.Origen` (`OrigenContacto`) = campo `origen` de la BD.
- `ListaConfianza.CambiarEstadoAsync`: al rechazar descarta los retenidos del remitente
  (`Retenidos.AlRechazarAsync`), en el mismo `SaveChanges`. Al aprobar no hay nada que entregar.

## Correo interno (paso 4, hecho)

- Bandejas, leer, hilos y carpetas están en `Controllers/ControladorBuzon` (base de
  `CorreoInternoController` y `CorreoExternoController`); lo común de los servicios, en `Correo/Buzon`.
- Reglas en `Correo/CorreoInterno`:
  - `PuedeUsarlo` exige una cuenta amaSón activa.
  - `Visibles(usuarioId)` es el punto de partida de **toda** consulta de mensajes de un usuario, para evitar el IDOR.
  - `EnviarAsync` comprueba cada destinatario con `PoliticaCorreo`. Si alguno falla no envía nada y
    devuelve `noAutorizados`. Respuestas solo a mensajes visibles (si no, 404) e internos (si no, 400).
  - `HiloAsync` sube por `RespuestaAId` hasta el primero y baja por las respuestas; devuelve solo los visibles.
- `/api/interno`: `destinatarios`, `recibidos?carpeta=`, `enviados?carpeta=`, `no-leidos`,
  `POST mensajes`, `GET mensajes/{id}` (marca leído), `mensajes/{id}/hilo`, `no-leido`, `archivar`,
  `restaurar`, `DELETE` (a la papelera). Listas paginadas con `PaginaDto` (máximo 100).
- Carpetas como en la BD:
  - `MensajeDestinatario.Carpeta` (`CarpetaRecibido`: Entrada, Archivados, Papelera).
  - `Mensaje.CarpetaRemitente` (`CarpetaEnviado`: Enviados, Archivados, Papelera).
  - Cada usuario solo mueve **su** copia; un mensaje nunca se borra de la BD.

## Correo externo, IMAP y retenidos (paso 5, hecho y probado con la cuenta real)

- Modelo como la BD: `Mensaje.ContactoExternoId` (remitente de un Entrante); `MensajeDestinatario` es
  un empleado **o** un contacto (`CK_Destinatario_Uno`) con `DireccionEnvio`; `MensajeRetenido.Estado`
  (`EstadoRetenido`: Retenido, Entregado, Descartado) y `MensajeId`. `MessageIdSmtp` único en los dos.
- `Correo/CorreoExterno`:
  - `PuedeUsarlo` = cuenta amaSón activa + `PuedeEnviarExterno` + etiqueta (como `fn_puede_correo_externo`).
  - `Visibles` = mensajes no internos en los que participa. **Privacidad**: ni la CEO ni el admin ven los de otro.
  - `EnviarAsync`: cada destinatario tiene que ser `ExternoAprobado` (si no, nada y `noAutorizados`).
    Se escribe a la dirección aprobada. Primero SMTP y luego se guarda; si SMTP falla → 502 y no se guarda.
    Responder a un externo pone `In-Reply-To` con su `MessageIdSmtp`.
- `Correo/RecepcionCorreo.ProcesarAsync(CorreoRecibido)` → `ResultadoRecepcion`:
  - Message-ID repetido → Duplicado.
  - Remitente que `ListaConfianza.ProblemaConEmail` rechaza (`@amason.com`, buzón propio) → Ignorado.
  - Remitente desconocido → contacto Pendiente con `Origen = CorreoRecibido`.
  - Destinatario: la primera dirección de `Para` cuya etiqueta da un empleado (`DestinatarioDeEntranteAsync`).
  - Con destinatario y remitente no Rechazado (esté o no aprobado) → Mensaje Entrante (con `RespuestaAId`
    si `In-Reply-To` es de un correo suyo).
  - Sin destinatario → `MensajeRetenido` sin destinatario (lo reparte el admin). De un contacto
    Rechazado se guarda ya Descartado (con su destinatario, para que conste).
- `Correo/Retenidos`: `Entregar` (remitente no rechazado) y `AlRechazarAsync`. No guardan: guarda quien los llama.
- `Correo/LectorImap` (`ILectorCorreo`): MailKit IMAP, `Convertir(MimeMessage)` (Delivered-To, To, Cc;
  el HTML se pasa a texto) y marca `\Seen` solo si se procesó bien. `ServicioImap` (BackgroundService)
  cada `Imap:IntervaloSegundos`, un scope por correo. Solo con `Imap:Activo = true` (en desarrollo, false).
- `/api/externo`: lo mismo que `/api/interno` (sin `destinatarios`; los contactos, en `/api/contactos`).
- `/api/admin/retenidos` (solo JefeAdministracion): listar (`?estado=`, `?sinDestinatario=`), ver,
  `entregar {usuarioId}` (remitente no rechazado y empleado con correo externo; si no, 409 / 400), `descartar`.
- `POST /api/dev/correo-entrante` (JefeAdministracion, **solo Development**): simula un correo que llega.
- Tests: `FabricaApi.EnvioFalso` sustituye al SMTP (`Fallar = true` simula Gmail caído) y
  `FabricaApi.RecibirAsync` hace como si llegara un correo por IMAP.

## Estructura del código

```
Amason.sln
src/Amason.Api/
  Auth/          Jwt.cs (OpcionesJwt, GeneradorJwt), ClaimsUsuario.cs, PasswordProvisional.cs,
                 SesionValida.cs, ErroresIdentityEs.cs, LimitesPeticiones.cs
  Controllers/   AuthController, WebmailController (GET /api/webmail/destinatario),
                 AdminCuentasController, AdminPuntosController, PuntosController (formulario público),
                 AdminContactosController, ContactosController, ControladorBuzon (base),
                 CorreoInternoController, CorreoExternoController, AdminRetenidosController,
                 DesarrolloController (solo Development), RespuestasError
  Correo/        NormalizadorEmail, DireccionesEmpresa (etiquetas), PoliticaCorreo, ListaConfianza,
                 Buzon, CorreoInterno, CorreoExterno, RecepcionCorreo, Retenidos,
                 IEnvioCorreo / ILectorCorreo, EnvioCorreoSmtp, LectorImap + ServicioImap
  Data/          AmasonDbContext, DatosBaseDatos (copia de los datos de MySQL, al desarrollar),
                 DatosPrueba (los de los tests: FabricaApi pone DatosPrueba:Conjunto = Tests)
  Domain/        Entidades (Usuario, PuntoColaborador, ContactoExterno, Mensaje, MensajeDestinatario,
                 MensajeRetenido), Enums, Departamentos
  Amason.Api.http   peticiones de prueba (lanzar primero la del token)
tests/Amason.Api.Tests/
  NormalizadorEmailTests, DireccionesEmpresaTests, EnvioCorreoSmtpTests,
  PoliticaCorreoTests (BD en memoria), AuthTests + WebmailTests + AdminCuentasTests +
  PuntosRecogidaTests + ListaConfianzaTests + SolicitudesContactoTests + CorreoInternoTests +
  CorreoExternoTests + RecepcionCorreoTests + DatosBaseDatosTests (FabricaApiBaseDatos) + FabricaApi (WebApplicationFactory con SQLite temporal;
  ayudas ClienteWebAsync, ClienteAppAsync, ConBd, EnvioFalso, RecibirAsync; SolicitudesPorHora para probar el límite)
```

- Nombres de clases, métodos, variables y tests **en español**, como el código existente.
- **Al desarrollar** (`DatosBaseDatos`, copia de la BD MySQL `1DAM_alumno03`; contraseña `Amason2026!`;
  mismos ids que en MySQL):
  - laura.martin (JefeAdministracion, la admin), carlos.ruiz (Ceo) y elena.gomez (JefeLogistica): pueden
    escribir fuera y ya cambiaron la contraseña. ana.torres (Compras, escribe fuera), pablo.sanchez (Logistica),
    javier.lopez / marta.diaz / sergio.navarro (Repartidor) y raul.moreno (Contabilidad): contraseña provisional.
    david.ortiz: de baja. Puntos: papeleriasol@gmail.com y kioscoluna.mad@gmail.com (aceptados),
    estancoperez@hotmail.com (pendiente). Roles `Compras` y `Contabilidad` añadidos al enum por esta BD.
  - No se copian clientes, borradores ni adjuntos. Los retenidos de la BD subida se cargan con la regla de
    recepción nueva (los que llevaban etiqueta, entregados).
- **En los tests** (`DatosPrueba`, contraseña `Amason123!`):
  - elena@amason.com (Ceo), laura@amason.com (JefeAdministracion) y juan@amason.com (Logistica):
    pueden escribir fuera.
  - ana@amason.com (Logistica, sin permiso externo), pedro@amason.com (Repartidor),
    nuevo@amason.com (tiene que cambiar la contraseña), antiguo@amason.com (dado de baja).
  - punto.norte@example.com (punto aceptado), punto.centro@example.com (solicitud pendiente).
  - Contactos: cliente.aprobado@example.com, desconocido@example.com (pendiente), revocado@example.com,
    proveedor@example.com (pendiente, lo pidió juan).
  - Correo externo: Juan tiene un hilo con cliente.aprobado (Message-ID `pregunta-1234@example.com`);
    Juan también tiene uno de desconocido (pendiente: no le puede contestar); retenido: uno sin
    etiqueta del cliente aprobado.

## Comandos

```powershell
dotnet test                                              # siempre antes de hacer commit
dotnet run --project src/Amason.Api --launch-profile https   # https://localhost:7001/scalar
```
- Si cambia el modelo de datos, borrar `src/Amason.Api/amason.db` (se usa `EnsureCreated`;
  migraciones de EF Core cuando el modelo esté estable).

## Estado y siguiente paso

- Hecho: esqueleto, normalizador, política de correo, envío SMTP por la cuenta de empresa con
  etiqueta, login con Identity y cambio de contraseña obligatorio, paso 2 (admin gestiona cuentas
  y puntos de recogida; sesiones que se cierran al momento), paso 3 (lista de confianza),
  paso 4 (correo interno), paso 5 (correo externo, IMAP y retenidos).
- Probado con Gmail real: envío por SMTP y respuesta por IMAP entregada por etiqueta (ver "Correo externo").
- Siguiente: contador de no leídos en la web, adjuntos y pasar la API a MySQL; migraciones de EF Core
  cuando el modelo esté estable.
- Conexión con Angular: en desarrollo, usar un proxy de Angular (`proxy.conf.json` → `https://localhost:7001`)
  para que la cookie `SameSite=Strict` funcione sin CORS.
