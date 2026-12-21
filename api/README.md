# amaSón · API de control de correos

Web API (ASP.NET Core, .NET 10) del correo de amaSón: login, chat interno y correo externo
controlado por una lista de confianza.

## Cómo funciona el correo

- **Cuentas amaSón** (`usuario@amason.com`): empleados, CEO y repartidores. `amason.com` **no es un
  dominio real**, es solo el usuario con el que se entra. El admin crea la cuenta con una contraseña
  provisional y el empleado tiene que cambiarla en su primer acceso.
- **Puntos de recogida**: entran con su correo personal, después de que el admin acepte su solicitud.
- **Chat interno**: mensajes entre cuentas amaSón con forma de correo. Solo viven en nuestra BD;
  nunca pasan por Gmail. Los puntos de recogida no lo usan.
- **Correo externo**: solo los empleados con permiso, y solo a contactos aprobados en la lista de
  confianza. Todo sale por **una única cuenta de Gmail, `amason.empresa@gmail.com`**, con la etiqueta
  de cada empleado (`amason.empresa+juan@gmail.com`, nombre visible "Juan Pérez · amaSón"). Las
  respuestas llegan a esa misma dirección y la etiqueta dice a quién entregarlas.

## Qué incluye

- **Login** (ASP.NET Core Identity): `POST /api/auth/login` (cookie, para la web), `POST /api/auth/token`
  (JWT, para la app MAUI), `POST /api/auth/logout`, `GET /api/auth/yo` y `POST /api/auth/cambiar-password`.
  El rol del usuario va dentro de la cookie / JWT, así que `[Authorize(Roles = "JefeAdministracion")]`
  funciona igual en los dos casos. Con la contraseña provisional, todo lo demás devuelve 403.
- **Sesiones que se cierran al momento**: en cada petición se comprueba que la cuenta sigue activa y
  que su sello de seguridad no ha cambiado. Al dar de baja a alguien, restablecer o cambiar su
  contraseña o cambiarle el rol, su cookie y su JWT dejan de valer en ese instante.
- **Panel del admin** (solo `JefeAdministracion`), cuentas en `/api/admin/cuentas`:
  - `GET` lista las cuentas (filtros `?tipo=` y `?activo=`). `GET /{id}` da una y `GET /opciones` los roles y departamentos.
  - `POST` da de alta una cuenta amaSón con contraseña provisional.
  - `PATCH /{id}` cambia el nombre, el rol, el departamento o el permiso externo. El email no cambia nunca.
  - `POST /{id}/desactivar`, `/reactivar` y `/restablecer-password`.
  - Las cuentas no se borran, y un usuario que existió no se puede reutilizar.
- **Puntos de recogida**:
  - Piden el alta con el formulario público `POST /api/puntos/solicitud`. No necesita sesión, tiene
    límite de peticiones por IP y responde lo mismo aunque el correo ya exista.
  - El admin los gestiona en `/api/admin/puntos` (`?estado=Pendiente`) con `/{id}/aceptar` y `/{id}/rechazar`.
  - Al aceptar uno, queda propuesto (pendiente) en la lista de confianza.
- **Lista de confianza**:
  - Administración la gestiona en `/api/admin/contactos` (filtros `?estado=` y `?origen=`):
    - `POST` añade un contacto ya aprobado.
    - `/{id}/aprobar`, `/{id}/rechazar` (solo pendientes) y `/{id}/revocar` (solo aprobados).
    - Cada contacto guarda quién lo resolvió y cuándo, quién lo pidió y por qué.
  - Los empleados con permiso de correo externo:
    - ven los contactos aprobados en `GET /api/contactos` (`?buscar=` para el autocompletado),
    - piden que se añada uno en `POST /api/contactos/solicitudes`,
    - y ven solo las suyas en `GET /api/contactos/solicitudes`.
  - Nunca pueden ser contacto las direcciones `@amason.com` ni el buzón de la empresa (con o sin etiqueta).
- **Correo interno** (`/api/interno`, todas las cuentas amaSón; los puntos de recogida no):
  - **Enviar:** `POST /mensajes` (con `respuestaA` para responder en el hilo). Si algún destinatario no es
    una cuenta amaSón activa, no se envía nada y se devuelve `noAutorizados`.
  - **Listas:** `GET /recibidos` (carpetas Entrada, Archivados y Papelera) y `GET /enviados`, por páginas;
    `GET /no-leidos` y `GET /destinatarios` (autocompletado del "Para").
  - **Leer:** `GET /mensajes/{id}` lo marca como leído; `GET /mensajes/{id}/hilo` da la conversación entera.
  - **Carpetas:** `POST /mensajes/{id}/no-leido`, `/archivar` y `/restaurar`, y `DELETE /mensajes/{id}`
    (a la papelera). Cada uno mueve solo su copia; el mensaje no se borra para los demás.
  - Cada usuario solo ve y toca los mensajes en los que participa. Si no participa, la respuesta es 404,
    también para la CEO.
- **Correo externo** (`/api/externo`, solo empleados con permiso externo):
  - Los mismos endpoints que el interno (`recibidos`, `enviados`, `no-leidos`, `mensajes/{id}`, `hilo`,
    `no-leido`, `archivar`, `restaurar`, `DELETE`).
  - **Enviar:** `POST /mensajes` solo a contactos aprobados (los de `GET /api/contactos`). Sale por la cuenta
    de empresa con la etiqueta del empleado. Si algún destinatario no está aprobado (o es una cuenta
    amaSón), no sale nada y se devuelve `noAutorizados`. Si Gmail no responde: 502 y no se guarda nada.
  - **Recibir:** un `BackgroundService` lee la bandeja por IMAP y entrega cada correo según la etiqueta.
    Lo que llega **no pasa por la lista de confianza**: se entrega aunque el remitente no esté aprobado
    (un remitente nuevo queda pendiente y no se le puede contestar hasta que se apruebe). Solo se
    descarta lo de un remitente rechazado. Sin etiqueta válida → retenido para administración. Un "De:" `@amason.com`
    que llega por IMAP es falso y se ignora.
  - **Privacidad:** el correo externo de un empleado solo lo ve él (ni la CEO ni administración).
- **Retenidos** (`/api/admin/retenidos`, solo administración): listar (`?estado=`, `?sinDestinatario=true`),
  ver, `entregar` a un empleado y `descartar`. Rechazar un contacto descarta sus retenidos.
- **Solo en desarrollo:** `POST /api/dev/correo-entrante` (administración) simula un correo que llega,
  porque Mailpit no tiene IMAP.
- **Errores**:
  - 400 con `errors: { campo: [mensajes] }`, en español.
  - 409 con `detail` si choca con algo que ya existe.
- **Entidades y BD** (EF Core + SQLite): Usuario, PuntoColaborador, ContactoExterno, Mensaje,
  MensajeDestinatario (empleado o contacto, con su carpeta), MensajeRetenido (con su estado).
- **Datos de prueba** que se cargan solos al arrancar: una copia de los de la BD MySQL (ver tabla).
- **NormalizadorEmail**: pasa cualquier email a su forma canónica (en Gmail quita puntos y el "+...").
- **DireccionesEmpresa**: crea y lee las direcciones con etiqueta (`amason.empresa+juan@gmail.com`).
- **PoliticaCorreo**: decide si un destinatario es Interno, ExternoAprobado o NoAutorizado, si un
  usuario puede escribirle, y a quién se entrega un correo que llega. **Siempre contra la BD.**
- **EnvioCorreoSmtp** (MailKit): envía el correo externo por la cuenta de empresa con la etiqueta del
  remitente. En desarrollo apunta a Mailpit; con Gmail, a smtp.gmail.com.
- **LectorImap + ServicioImap** (MailKit): leen la bandeja por IMAP (desactivado por defecto) y pasan cada
  correo a **RecepcionCorreo**, que lo entrega, lo retiene o lo descarta.
- **Endpoint** `GET /api/webmail/destinatario?email=...`: dice qué es esa dirección y si el usuario
  autenticado puede escribirle.
- **Tests xUnit** de todo lo anterior.

## Requisitos

- .NET 10 SDK
- (Opcional) Docker para Mailpit

## Arrancar

En Visual Studio: doble clic en `Amason.sln`, F5 para arrancar la API y
*Prueba → Explorador de pruebas* para los tests.

Desde terminal:

```powershell
dotnet test                                # pasa los tests
dotnet run --project src/Amason.Api --launch-profile https
```

Al arrancar, abrid `https://localhost:7001/scalar` para probar la API desde el navegador,
o usad el fichero `src/Amason.Api/Amason.Api.http` desde Visual Studio / Rider.

## Usuarios de prueba

Al arrancar en desarrollo se cargan **los mismos datos que la BD MySQL del equipo** (`1DAM_alumno03`),
copiados en `Data/DatosBaseDatos.cs`. Todos con la contraseña `Amason2026!` (solo desarrollo):

| Usuario | Rol | Puede entrar | Puede escribir fuera |
|---|---|---|---|
| laura.martin@amason.com | JefeAdministracion (la admin) | Sí | Sí |
| carlos.ruiz@amason.com | Ceo | Sí | Sí |
| elena.gomez@amason.com | JefeLogistica | Sí | Sí |
| ana.torres@amason.com | Compras | Sí, pero tiene que cambiar la contraseña | Sí |
| pablo.sanchez@amason.com | Logistica | Sí, pero tiene que cambiar la contraseña | No |
| javier.lopez@amason.com, marta.diaz@amason.com, sergio.navarro@amason.com | Repartidor | Sí, pero tienen que cambiar la contraseña | No |
| raul.moreno@amason.com | Contabilidad | Sí, pero tiene que cambiar la contraseña | No |
| david.ortiz@amason.com | Logistica (dado de baja) | No | — |
| papeleriasol@gmail.com, kioscoluna.mad@gmail.com | PuntoRecogida (aceptados) | Sí | No (ni chat interno) |
| estancoperez@hotmail.com | PuntoRecogida (solicitud pendiente) | No | — |

Lista de confianza: ventas@distribucionesiberia.es, lucia.fernandez@gmail.com, consultas@gestoriavalle.es y
papeleriasol@gmail.com (aprobados); soporte@transportesrapidos.es (pendiente, lo pidió Elena) y
kioscoluna.mad@gmail.com (pendiente); info@publicidadmasiva.com (rechazado); pedidos@proveedorviejo.es (revocado).

Correo: Carlos, Elena y Pablo tienen el hilo interno "Rutas de la semana"; Ana, un hilo con Distribuciones
Iberia y el correo de la gestoría; Laura, un hilo con Lucía y el "Cambio de dirección" que le entregó
administración; Elena, la propuesta de Transportes Rápidos (pendiente: le llega, pero no puede contestar).
La publicidad para Carlos está descartada. No queda ningún retenido por repartir.

No se copian los clientes (no usan el correo), los borradores ni los adjuntos.

Los **tests** usan otros datos, los de `Data/DatosPrueba.cs` (juan, laura, ana... con `Amason123!`).

**Si cambia el modelo de datos, borrad `src/Amason.Api/amason.db`** y se volverá a crear al arrancar.

## Mailpit (para probar envíos sin mandar correos reales)

```powershell
docker run -d -p 8025:8025 -p 1025:1025 axllent/mailpit
```
Sin Docker: descargad `mailpit.exe` de las releases de GitHub (axllent/mailpit) y ejecutadlo.
Los correos "enviados" se ven en http://localhost:8025

## Pasar a Gmail (solo para la demo)

Con user-secrets, sin tocar `appsettings.json`. La contraseña de aplicación de
`amason.empresa@gmail.com` **solo** va aquí, nunca en Git:

```powershell
cd src/Amason.Api
dotnet user-secrets set "Smtp:Host" "smtp.gmail.com"
dotnet user-secrets set "Smtp:Puerto" "587"
dotnet user-secrets set "Smtp:UsarStartTls" "true"
dotnet user-secrets set "Smtp:SinAutenticacion" "false"
dotnet user-secrets set "CuentaEmpresa:PasswordAplicacion" "la-contraseña-de-aplicación"
dotnet user-secrets set "Imap:Activo" "true"
```

Con `Imap:Activo` la API lee la bandeja de Gmail cada minuto. Los correos que procesa quedan marcados
como leídos en Gmail; nadie debe entrar en gmail.com a leerlos (se saltaría la lista de confianza).

En producción, la clave del JWT también va por user-secrets o variable de entorno:
`dotnet user-secrets set "Jwt:Clave" "una-clave-larga-y-aleatoria-de-al-menos-32-caracteres"`

Probado con la cuenta real (15/12/2026): Gmail quita la `+etiqueta` del `From` (el destinatario ve
"Nombre · amaSón" <amason.empresa@gmail.com>), pero respeta el `Reply-To` con la etiqueta. Las respuestas
llegan a la etiqueta, la API las entrega al empleado correcto y quedan en el mismo hilo.

## Conectar con Angular

En desarrollo, usad un proxy de Angular (`proxy.conf.json` que mande `/api` a `https://localhost:7001`).
Así la cookie de sesión (`SameSite=Strict`) funciona sin configurar CORS.

## Reglas del equipo

1. Nunca decidir si nos fiamos de alguien por la forma del email (`@amason.com`, `+etiqueta`). Siempre `PoliticaCorreo`.
2. Lo que llega por IMAP es externo aunque el "De:" diga una dirección interna.
3. Todas las comprobaciones en la API. En Angular, solo avisos visuales.
4. En Angular, nada de `[innerHTML]` con contenido de correos.
5. Ninguna contraseña en el repositorio.
6. Nunca enviar por SMTP a una dirección `@amason.com`.

## Siguientes pasos

1. ~~Login con Identity (cookie + JWT) y cambio de contraseña obligatorio~~ ✔
2. ~~Admin: alta de cuentas amaSón (rol, departamento, permiso externo), desactivar, restablecer
   contraseña; solicitudes de puntos de recogida~~ ✔
3. ~~Admin: lista de confianza (aprobar / rechazar / revocar clientes); los empleados piden contactos~~ ✔
4. ~~Chat interno: enviar, bandeja, enviados, leer, responder, eliminar~~ ✔
5. ~~Correo externo: enviar y `BackgroundService` de IMAP (entregar por etiqueta, retener el resto);
   al rechazar un remitente, descartar sus retenidos~~ ✔ (probado con la cuenta real). Desde el 14/12/2026
   lo que llega se entrega aunque el remitente no esté aprobado.
6. Cuando el modelo esté estable: cambiar `EnsureCreated` por migraciones de EF Core.
