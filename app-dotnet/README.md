# amaSon · App de repartidores (.NET)

Esta parte del proyecto amaSon tiene dos piezas, todo en **C#**:

- **`AmaSonApi`**: API REST con ASP.NET Core. Se conecta a la base de datos **MySQL** del proyecto.
- **`AmaSonReparto`**: app móvil nativa para **Android** hecha con .NET MAUI (C# + XAML). La usan los repartidores y habla con la API; nunca se conecta directamente a MySQL.

La API está **desplegada en Render** (`https://amason-api.onrender.com`) y conectada a la base MySQL del instituto, así que la app funciona desde cualquier red sin tener un portátil encendido:

```
App Android  →  API en Render  →  MySQL del instituto
```

Para desarrollar sigues pudiendo arrancar la API en tu equipo (secciones 4 y 5). El despliegue se explica en la sección 6.

```
app-dotnet/
├── AmaSon.slnx            ← solución (ábrela con VS Code + C# Dev Kit)
├── global.json            ← fija el SDK de .NET 10 para todo el grupo
├── .gitignore
└── src/
    ├── AmaSon.Shared/     ← DTOs comunes a la API y la app (net10.0)
    ├── AmaSonApi/         ← ASP.NET Core Web API + EF Core + MySQL (net10.0)
    └── AmaSonReparto/     ← App .NET MAUI solo Android (net10.0-android)
```

> **¿Por qué hace falta Java si todo es C#?** Las herramientas de Google que empaquetan y firman el `.apk` están hechas en Java. .NET las usa por debajo al compilar para Android, por eso necesita un JDK instalado. Tú no escribes ni una línea de Java.

---

## 1. Requisitos

| Herramienta                            | Versión                                                    | Para qué                                      |
| -------------------------------------- | ----------------------------------------------------------- | ---------------------------------------------- |
| Windows 10/11                          | —                                                          | Las instrucciones están pensadas para Windows |
| Git                                    | cualquiera                                                  | Clonar el repositorio                          |
| .NET SDK                               | **10.0.100 o superior** (10.0.x)                      | Compilar la API y la app                       |
| Workload `maui-android`              | la de .NET 10                                               | Compilar apps MAUI para Android                |
| JDK                                    | **17 o 21** (no 24 ni 27)                             | Lo usa .NET por debajo para compilar Android   |
| Android SDK                            | **API 36** (Android 16), build-tools y platform-tools | Compilar e instalar la app                     |
| Emulador Android o móvil Android 7.0+ | —                                                          | Probar la app                                  |
| Visual Studio Code                     | —                                                          | Editor                                         |
| Acceso a MySQL                         | —                                                          | La BD del proyecto (os la pasa el equipo)      |

Extensiones de VS Code recomendadas: **C# Dev Kit** y **.NET MAUI** (las dos de Microsoft).

---

## 2. Instalación paso a paso (solo la primera vez)

Ejecuta los comandos en **PowerShell**. Los que dicen *(admin)* necesitan PowerShell abierto como administrador.

### 2.1 Instalar el SDK de .NET 10 y el JDK 21

Sáltate lo que ya tengas instalado. Puedes comprobarlo con `dotnet --list-sdks`.

```powershell
winget install Microsoft.DotNet.SDK.10
```

```powershell
winget install Microsoft.OpenJDK.21
```

### 2.2 Instalar el workload de MAUI para Android *(admin)*

```powershell
dotnet workload update
```

```powershell
dotnet workload install maui-android maui-windows
```

(`maui-windows` sirve para probar la app en el propio PC, sin emulador. Mira la sección 5.3.)

Si tienes Visual Studio 2022 instalado y este comando da error, instálalo desde el **Visual Studio Installer**: *Modificar* → marcar **"Desarrollo de interfaz de usuario de aplicaciones multiplataforma de .NET"*.

Para comprobar que ha funcionado, ejecuta lo siguiente. Debe aparecer `maui-android` en la lista.

```powershell
dotnet workload list
```

### 2.3 Instalar el Android SDK

**Opción A (la más sencilla): con Android Studio (No es la mejor opción).**

1. Instala [Android Studio](https://developer.android.com/studio).
2. Ve a *More Actions → SDK Manager* e instala:
   - **SDK Platforms**: Android 16 (API 36).
   - **SDK Tools**: Android SDK Build-Tools, Android SDK Platform-Tools, Android Emulator.
3. Ve a *More Actions → Virtual Device Manager* y crea un emulador (por ejemplo, un Pixel con API 36 e imagen **Google Play**).

El SDK se instala en `%LOCALAPPDATA%\Android\Sdk`.

**Opción B: sin Android Studio.** Ejecuta este comando **después de clonar el repositorio** (paso 3). Descarga el SDK necesario y acepta sus licencias:

```powershell
dotnet build src/AmaSonReparto -t:InstallAndroidDependencies -f net10.0-android -p:AndroidSdkDirectory="$env:LOCALAPPDATA\Android\Sdk" -p:JavaSdkDirectory="$env:JAVA_HOME" -p:AcceptAndroidSDKLicenses=True
```

(Antes tienes que haber configurado `JAVA_HOME`, que se explica en el paso 2.4.)

### 2.4 Variables de entorno

Le indican a .NET qué JDK y qué Android SDK usar. Sin ellas, si tienes varias versiones de Java, puede coger una que no vale.

Busca la ruta de tu JDK 17 o 21. Suele estar en `C:\Program Files\Microsoft\jdk-21...` o en `C:\Program Files\Java\jdk-21`:

```powershell
Get-ChildItem "C:\Program Files\Microsoft", "C:\Program Files\Java" -Filter "jdk-*" -ErrorAction SilentlyContinue | Select-Object FullName
```

Después configura las dos variables, poniendo tu ruta:

```powershell
[Environment]::SetEnvironmentVariable("JAVA_HOME", "C:\Program Files\Java\jdk-21", "User")
```

```powershell
[Environment]::SetEnvironmentVariable("ANDROID_HOME", "$env:LOCALAPPDATA\Android\Sdk", "User")
```

**Cierra y vuelve a abrir VS Code y todas las terminales** para que lean las variables nuevas.

---

## 3. Descargar el proyecto y compilarlo

```powershell
git clone <URL-del-repositorio> amaSon
```

```powershell
cd amaSon
```

```powershell
git checkout rama-dotnet
```

```powershell
cd app-dotnet
```

```powershell
dotnet restore
```

Compila las dos partes. Las dos deben terminar con **"Compilación correcta"**:

```powershell
dotnet build src/AmaSonApi
```

```powershell
dotnet build src/AmaSonReparto -f net10.0-android
```

---

## 4. Configurar la base de datos (cada uno en su equipo)

### Servidor del instituto

Usa User Secrets de `src/AmaSonApi` con las claves siguientes, sin publicar sus valores.

- `ConnectionStrings:AmaSonLectura` contiene la conexión MySQL. Es obligatoria: todos los datos salen de la base y, sin ella, la API no arranca. Se llama «Lectura» por compatibilidad con lo ya configurado, pero la API también escribe con ella.

La cuenta MySQL solo tiene permiso sobre su propia base (`1DAM_alumnoXX`). Con otra base el servidor responde `Access denied ... to database`. La dirección del servidor (`HOST`) y el usuario no se escriben aquí porque este repositorio es público: pídelos al grupo.

Para guardar la conexión **sin que la contraseña se vea en pantalla ni quede en el historial**, ejecuta esto en PowerShell desde `app-dotnet` (cambia `HOST`, `1DAM_alumnoXX` y `USUARIO` por los tuyos):

```powershell
$p = Read-Host "Contraseña MySQL" -AsSecureString; $c = [System.Net.NetworkCredential]::new('', $p).Password; $c = "'" + $c.Replace("'", "''") + "'"; dotnet user-secrets set "ConnectionStrings:AmaSonLectura" "Server=HOST;Port=3306;Database=1DAM_alumnoXX;User=USUARIO;Password=$c;" --project src/AmaSonApi; Remove-Variable c, p
```

La contraseña queda entre comillas simples, así que funciona aunque lleve `;`, `=` o `'`. Si al escribirla solo aparece un asterisco, no se ha pegado bien: escríbela a mano.

La conexión al servidor usa TLS sin validar la identidad del servidor. No requiere configurar una huella ni un archivo PEM.

**El esquema que espera la API** es el del instituto (v11). El provisional de `bdTest` ya no funciona:

- La columna del punto de recogida en `paquete` es `id_punto`.
- Los estados de `paquete` son `en_preparacion`, `enviado`, `en_reparto`, `en_punto_recogida`, `entregado`, `cancelado` y `devuelto`.
- No hay rol `Administrador`: los roles **Ceo** y **Logistica** entran en la app como administradores. `Repartidor` y `PuntoRecogida` entran con su rol; el resto (`Cliente`, `Compras`, `Contabilidad`, `JefeAdministracion`, `JefeLogistica`) no pueden entrar en la app.
- Las contraseñas están guardadas con **BCrypt**.

Las operaciones disponibles dependen de los permisos de la cuenta MySQL. En desarrollo hay que iniciar sesión de nuevo al reiniciar la API. La cuenta de la aplicación es distinta de la cuenta MySQL.

Desde esta carpeta ejecuta `iniciar.bat` para Windows o `instalar-movil.bat` para Android por USB. Los dos usan la API de Render: no hace falta arrancar la API en tu PC ni configurar nada de esta sección. No ejecutes scripts SQL sobre el servidor compartido.

> **Ojo: todo lo que hagas en la app se guarda en la base compartida.** Comenzar una ruta, confirmar una entrega, dar de alta a alguien o simular el recorrido escribe datos de verdad. Para hacer pruebas, usa una copia local (ver más abajo).

Para probar cambios de la API antes de publicarlos, usa `iniciar-local.bat` (Windows) o `instalar-movil-local.bat` (Android): arrancan la API de tu PC en el puerto 5165 y la app se conecta a ella. Los datos son los de la conexión que tengas en los user-secrets. Al terminar, cierra la app y la ventana «amaSon API local». Para volver al modo habitual en el móvil, ejecuta `instalar-movil.bat`.

Para programar, usa `iniciar-dev.bat` (Windows). Abre la API de tu PC y la app, y las deja vigilando `src` con `dotnet watch`: al guardar un cambio se vuelve a compilar y se abre de nuevo lo que haya cambiado. Si el código tiene un error, sale en la ventana y se espera a que lo corrijas. Compila en `%TEMP%\amaSon-dev`, aparte de los demás lanzadores, y usa el puerto 5165, así que no puede estar abierto a la vez que `iniciar-local.bat`. Para terminar, cierra su ventana y la de «amaSon API dev». Si no has guardado la conexión a MySQL en este PC, no arranca la API: abre solo la app, con la API de Render, y los cambios de la API no se ven.

El lanzador de Android usa letras de unidad temporales para acortar las rutas de compilación y evitar el error `APT2265` de AAPT2 cuando hay tildes en la ruta. Las libera al terminar la compilación.

### Base local para hacer pruebas

Para probar sin tocar la base compartida, carga el esquema v11 (`database/` en `rama-ricardo`) en un MySQL de tu equipo y guarda **esa** conexión en el mismo secreto:

```powershell
dotnet user-secrets set "ConnectionStrings:AmaSonLectura" "Server=localhost;Port=3306;Database=amason;User=USUARIO;Password=CLAVE;" --project src/AmaSonApi
```

Con `localhost` no se exige TLS. Si la contraseña lleva `;`, `'` o `"`, escríbela entre comillas simples: `Password='mi;clave';` (y una `'` dentro se pone doble: `''`).

Evita imprimir la lista completa de secretos o compartirla en capturas.

### Clave para el login (JWT)

La API firma los tokens de login con una clave secreta. En desarrollo no hay que hacer nada: crea una al azar en cada arranque, y por eso hay que volver a iniciar sesión al reiniciarla. En el servidor es obligatoria (`Jwt__Key`, sección 6).

### Usuarios de la base real (instituto y Render)

Son las cuentas de la base del instituto con un rol que la app acepta. Es la base que usa la API de Render.

| Email                        | Rol en la base | Entra en la app como |
| ---------------------------- | -------------- | -------------------- |
| `carlos.ruiz@amason.com`     | Ceo            | Administrador        |
| `pablo.sanchez@amason.com`   | Logistica      | Administrador        |
| `david.ortiz@amason.com`     | Logistica      | No entra: cuenta desactivada |
| `javier.lopez@amason.com`    | Repartidor     | Repartidor           |
| `marta.diaz@amason.com`      | Repartidor     | Repartidor           |
| `sergio.navarro@amason.com`  | Repartidor     | Repartidor           |
| 3 cuentas de tiendas (correos externos, no se publican) | PuntoRecogida | Punto de recogida |

**Las contraseñas no se escriben aquí**: en la base solo está su hash (BCrypt o ASP.NET Identity, que es el que usa la web; la app acepta los dos) y este repositorio es público. Pídelas a quien gestiona la base. Ya no hay usuarios de prueba: solo entran las cuentas de la base.

Para probar el login sin la app, arranca la API y abre `src/AmaSonApi/AmaSonApi.http` en VS Code ("Send Request").

### Furgoneta, entregas y recorrido

Entra con la cuenta de un repartidor. **Inicio** enseña su ruta actual: la que tiene en curso o, si no hay, la siguiente planificada. **Comenzar ruta** la pone en curso en la base de datos (solo si es de hoy y su furgoneta está disponible) y pasa a «en reparto» los paquetes ya cargados.

**Pedidos** muestra la matrícula y las entregas y recogidas de la ruta actual, con su estado. Las paradas pendientes conservan el orden del recorrido. Toca una para abrirla en **Mapa**. En Android se usa el GPS para seguir el trayecto y recalcularlo si te desvías.

En **Mapa**, pulsa **Simular** para iniciar el trayecto. **Pausar** mantiene la furgoneta en su posición y **Reanudar** continúa desde ahí. **Reiniciar** vuelve al inicio del trayecto simulado y arranca de nuevo. Durante la simulación también se puede entregar, o pulsar **El cliente no está**: se usa la posición simulada y, al confirmar, la simulación sigue sola hacia la siguiente parada. La entrega se guarda de verdad en la base y, a diferencia de las posiciones, no queda marcada como simulada.

Con la ruta en curso, **Confirmar entrega** pide el QR del paquete y, según el destino:

- **Cliente**: el DNI de quien lo recoge (ocho cifras y letra de control) y su firma en la pantalla (la base no admite una entrega a domicilio sin ellos). El paquete pasa a `entregado`.
- **Punto de recogida**: el QR del punto. El paquete pasa a `en_punto_recogida`.

En el paquete se escanea el QR de su etiqueta, el que crea la web al hacer el pedido (`paquete.codigo_qr`). Si el QR está dañado, vale escribir el número de seguimiento impreso al lado (`AMS000000001`). Los códigos se pueden escribir a mano.

**Escanear paquete**, en Inicio, abre la cámara con la ruta asignada y aplica las mismas reglas que la web (`POST api/reparto/escanear`):

- Antes de salir, cada paquete escaneado queda cargado en la furgoneta (`enviado`). Con la ruta en curso pasa directamente a `en_reparto`.
- Si el paquete ya está en reparto, se abre su entrega en el mapa.
- Si el paquete está entregado y tiene una devolución pendiente en la ruta, la devolución queda recogida.

El escáner sigue abierto para el siguiente paquete. Un QR que sigue delante de la cámara solo cuenta una vez. Cada entrega registra un evento en `evento_seguimiento` con la ubicación y los triggers cambian el estado del paquete. La firma se guarda como un texto corto en `paquete.firma_url` (ver `FirmaCompacta.cs`), no como un archivo: la web todavía no la sabe enseñar. La app no termina la ruta: de momento se hace desde la web.

Con el mapa activo se solicita una lectura GPS cada 500 ms y se envían las posiciones fiables disponibles. **Simular** también envía cada 500 ms en movimiento. El mapa de administración consulta cada 500 ms con vehículos activos. La frecuencia efectiva depende del dispositivo y de la red. Con coordenadas idénticas se espacia el envío a 5 s. **Desviar** se aparta hasta 800 m y **Volver a la ruta** regresa al mismo punto.

Para calcular el recorrido, crea una cuenta en [HeiGIT](https://account.heigit.org/), abre **API Key** y pulsa **Copiar** junto a **Basic Key**. El botón de las flechas regenera la clave. Guarda la clave en los secretos locales de la API. Las rutas salen del almacén de Málaga (la puerta del Colegio San José, en Calle Virgen de las Flores), que ya viene en `appsettings.json` (también vale para Render). Solo hace falta guardar las coordenadas si el almacén es otro.

```powershell
dotnet user-secrets set "OpenRouteService:ApiKey" "<TU_CLAVE>" --project src/AmaSonApi
# Solo si el almacén es otro (estas son las de Málaga):
dotnet user-secrets set "Rutas:Almacen:Latitud" "36.720416" --project src/AmaSonApi
dotnet user-secrets set "Rutas:Almacen:Longitud" "-4.443150" --project src/AmaSonApi
```

Reinicia la API tras configurar los secretos. La clave anterior `Rutas:ApiKey` también funciona. La API envía al geocodificador la calle y el código postal. El mapa marca el destino como aproximado si el geocodificador ubica la calle o estima la posición del portal. Si alguna dirección impide ordenar el recorrido completo, puedes seguir abriendo desde **Pedidos** las entregas que sí se puedan ubicar.

### Direcciones en Málaga

`sql/direcciones_malaga.sql` pasa a calles reales de Málaga las direcciones que estén fuera (clientes, paquetes, puntos, almacén, proveedores y pasos de los paquetes). Para ejecutarlo en la base que usa la API de este PC, haz doble clic en `cambiar-direcciones-malaga.bat`: enseña qué hay fuera, pide confirmación y guarda antes en Documentos un `.sql` con los valores de antes (importándolo se vuelve atrás).

### Mapa del repartidor

**Solo mapa** esconde la indicación y la ficha de la parada para ver el mapa entero; **Mostrar paneles** los devuelve. Vuelven solos al desviarse, al llegar, al perder la señal GPS o si hay un error.

La ficha solo tiene **Navegar** (abre la parada en el navegador del móvil) y **Verificar entrega**. Al tocar la dirección, se copia. El mapa de día, de noche o automático se elige en **Mi cuenta**.

### Si el cliente no está en casa

En la pantalla de la entrega, **El cliente no está** busca el punto de recogida aprobado y activo más cercano al domicilio (en línea recta) y, tras confirmarlo, cambia el destino del paquete (`tipo_entrega` e `id_punto`; `direccion_destino` conserva la del cliente). El mapa pasa a guiar hasta el punto. Se guarda una incidencia `ausente`, que avisa a logística, y al cliente le llegan una alerta en su cuenta y un correo. Cuando el paquete se deja en el punto, recibe otro correo con el código de recogida.

### Entregas de días anteriores

Una ruta de un día anterior sale como **Terminada** o, si le queda algo por entregar o recoger, como **Atrasada**: en el mapa del administrador, en el detalle del pedido y en Inicio y Pedidos del repartidor. Se calcula con la fecha de la ruta.

Los repartos se terminan en el día. Por eso al repartidor le sale la ruta atrasada antes que la de hoy, aunque no llegara a empezarla (si ya está en la calle con la de hoy, primero la acaba). El recorrido se rehace desde el almacén solo con lo que falta, sin el orden del primer día. Al salir con la siguiente, la API cierra la ruta que ya no tiene nada pendiente y deja libre su furgoneta. Cuando la ruta en curso ya no tiene paradas, Inicio enseña **Volver al almacén** y el mapa guía hasta el almacén de la ruta (`GET api/rutas/mia` devuelve `vuelta: true`), desde la posición del GPS o, si aún no la hay, desde la última entrega.

Las devoluciones que pide el cliente en la web quedan pendientes y sin ruta. Mientras el repartidor tiene una ruta en curso, la API le pasa las que nadie va a recoger (sin ruta, o en una ruta ya terminada) y las pone al final de su ruta, antes de la vuelta, mientras quepan en la furgoneta. Si el paquete lo entregó otro repartidor que también está en la calle, se quedan para ese. La app comprueba cada 30 segundos y avisa con una ventana (y en Android, también con una notificación) con la dirección; se recogen escaneando la etiqueta del paquete.

### Qué furgoneta lleva cada pedido

Lo decide **Proponer rutas** en la web de logística (`ServicioRutas` y `PlanificadorReparto`, en `backend/`; ver `docs/decisiones.md`). Ninguna furgoneta pasa de su capacidad, contando también las devoluciones. Las paradas a menos de 300 m en línea recta van siempre en la misma furgoneta, salvo que no quepan por peso. Si ya hay una ruta de ese día sin salir que pasa cerca, el pedido se añade a ella y queda pendiente de revisar. Lo que volvió al almacén sin entregar al terminar una ruta entra de nuevo y sale primero.

### Correo al cliente cuando su paquete llega al punto

Al confirmar una entrega en un punto de recogida, la API escribe al cliente del pedido con la dirección, el horario y el mapa del punto, su código de recogida y el contenido del pedido. El correo sale del buzón activo de `cuenta_correo`, el mismo de la web, y necesita su contraseña de aplicación de Gmail:

```powershell
dotnet user-secrets set "Correo:PasswordApp" "LA_CONTRASEÑA_DE_APLICACION" --project src/AmaSonApi
```

Sin ella, o si el correo falla, la entrega se guarda igual y la API lo anota en su registro. El servidor es `smtp.gmail.com:587`. Se puede cambiar con `Correo:SmtpHost`, `Correo:SmtpPuerto` y, si el usuario no es el propio buzón, `Correo:SmtpUsuario`.

### Administrador

Entra con una cuenta con rol Ceo o Logistica para ver las secciones del administrador (en la cabecera, como en la web):

- **Rutas**: las rutas de un día en un mapa, cada una de un color, con el almacén y las paradas. Al abrirlo sale el día de hoy; con las flechas, o tocando la fecha, se elige otro, y solo se ven las rutas de ese día (planificadas, en curso y terminadas). Hoy salen también las atrasadas, porque se tienen que hacer hoy. Las furgonetas en directo solo salen cuando el día es hoy. **Solo mapa** esconde los paneles y **Mostrar paneles** los devuelve. Las terminadas (también las que tienen todo entregado aunque nadie las haya cerrado) salen en tonos claros y con la línea discontinua. Toca una tarjeta de abajo, o la línea de una ruta en el mapa, para acercarte a ella (la tarjeta otra vez, o **Ver todas**, para volver). Con una ruta elegida, **Ver paquetes** lista los paquetes que lleva su repartidor, por orden de parada (`GET api/admin/rutas/{id}/paquetes`), con un buscador. Al tocar uno se ve el QR de su etiqueta (el mismo que escanea el repartidor), su id, el número de seguimiento, el código del QR y, si va a un punto de recogida, el QR de ese punto; además, el destinatario, la ruta, el repartidor, la furgoneta y su historial (`GET api/admin/paquetes/{id}`). Los cuadrados lima con una tienda son los puntos de recogida aprobados y activos: tócalos para ver la dirección, el horario, el teléfono y cuántos paquetes tienen. Cada chincheta del color de su ruta es un paquete ya dejado (con un ✓ si fue a domicilio o una tienda si fue a un punto de recogida): tócala para ver la dirección, la hora, el destinatario, el repartidor y el código, y abrir su pedido. Si al entregar no se guardó la posición, la marca se pone en la dirección de destino y lo indica. Si una furgoneta se aleja más de 150 m de su recorrido (se cambia con `Rutas:DesvioMetros`), sale un aviso naranja bajo el resumen con el repartidor, la distancia y desde qué hora; su furgoneta lleva un anillo naranja y su tarjeta se marca. Tocar el aviso acerca el mapa a ella. Además, en cualquier pestaña del administrador salta una notificación (en Windows, una ventana) una vez por desvío, mientras la app está abierta. Si alguna dirección no se localiza, se vigila el recorrido con las demás y puede avisar al ir a la parada que falta. Solo en un entorno de pruebas, los botones de velocidad permiten ×1, ×2 y ×4. Las posiciones SIM se envían aproximadamente cada medio segundo en movimiento y las entregas se guardan de verdad. Para probarlo sin moverte, con la ruta en curso pulsa **Simular** y **Desviar** en el mapa del repartidor. Necesita el recorrido calculado (clave de OpenRouteService) y no avisa cuando ya ha hecho todas las entregas y vuelve al almacén. Las líneas necesitan la clave de OpenRouteService, igual que el mapa del repartidor.
- **Repartidores**: la lista con la furgoneta y el progreso de cada uno. Toca **Activos**, **Con ruta** o **De baja** para ver solo ese grupo. **Nuevo** da de alta a un repartidor, con su cuenta `nombre@amason.com` y su ficha de empleado (la contraseña se guarda con BCrypt y debe tener al menos 8 caracteres). **Dar de baja** impide que vuelva a iniciar sesión, pero no borra sus rutas ni sus entregas; **Reactivar** lo deshace.
- **Pedidos**: los pedidos de los clientes, del más reciente al más antiguo, con buscador (cliente o número) y filtro por estado. **Buscar paquete** escanea la etiqueta o busca el número que dicte el repartidor (`AMS000000011`, `AMS11` o solo `11`, que es el id) y abre ese paquete con su QR y todos sus datos (`GET api/admin/paquetes?codigo=`); desde ahí, **Ver el pedido**. Al tocar uno se ven sus productos y cantidades (sin precios: logística no los ve, y la API no los manda), el cliente, la forma de pago y los paquetes en los que se envía.
- **Puntos**: los puntos de recogida con su dirección, su QR y cuántos paquetes tienen en el punto y en camino. **Nuevo** da de alta una tienda o kiosco: sus datos (nombre comercial, CIF, dirección, horario y teléfono) y el email y la contraseña con los que entrará en la app como punto de recogida. Al tocar un punto se abre su ficha: su QR (el mismo de «Mi QR», para imprimirlo o enseñárselo al punto) y todos sus datos.

La API protege todo esto con el rol del token: un repartidor recibe un 403 si llama a `api/admin/...`. En MySQL, los pedidos salen de `pedido`, `linea_pedido`, `producto`, `categoria`, `cliente` y `paquete`; el alta de un punto crea, en una sola transacción, su fila en `usuario` (con el rol de punto de recogida) y la de `punto_colaborador`, ya aprobada.

### Punto de recogida

Entra con la cuenta de un punto de recogida:

- **Paquetes**: los que ya están en el punto esperando al cliente, los que vienen de camino (con la furgoneta y el repartidor que los trae) y los entregados, devueltos o cancelados en los últimos 30 días. Toca uno para ver el QR de su etiqueta (el mismo que escanea el repartidor) y todos sus cambios de estado con su fecha. **Escanear paquete** lee la etiqueta y abre ese envío en la lista. La lista se actualiza sola cada 30 segundos.
- **Mi QR**: el código del punto (por ejemplo, `AMS-PR-0016`), el que escanea el repartidor al dejar un paquete, después del QR del paquete. La app comprueba en el momento que los dos son los correctos: avisa si escanea primero el del punto, el de otro paquete o el de otro punto (y dice a qué punto va). Al confirmarlo, el paquete pasa de "En camino" a "En el punto".

En MySQL, el punto es un usuario con el rol `PuntoRecogida` y su fila en `punto_colaborador`. Igual que en la web, solo puede entrar si está aprobado (`estado = 'aprobada'`) y activo. El historial sale de `evento_seguimiento`. Su código QR es `AMS-PR-` seguido de su `id_usuario` con 4 cifras (por ejemplo, `AMS-PR-0016`). Los paquetes "en camino" son los suyos en estado `en_preparacion`, `enviado` o `en_reparto`, y los que están "en el punto", los de estado `en_punto_recogida`.

---

## 5. Ejecutar

### 5.1 La API

```powershell
dotnet run --project src/AmaSonApi --launch-profile http
```

La API queda escuchando en `http://localhost:5164`.

### 5.2 La app en el emulador o en el móvil

1. Arranca el emulador desde Android Studio, o conecta el móvil por USB con la **depuración USB** activada.
2. Comprueba que aparece el dispositivo:
   ```powershell
   & "$env:ANDROID_HOME\platform-tools\adb.exe" devices
   ```
3. Compila, instala y abre la app:
   ```powershell
   dotnet build src/AmaSonReparto -t:Run -f net10.0-android
   ```

**Cómo llega la app a la API:**

La dirección se decide en `src/AmaSonReparto/Constantes.cs`, en este orden:

1. En **Windows**, si existe la variable de entorno `AMASON_API_LOCAL`, la app usa esa dirección (lo hace `iniciar-local.bat`).
2. Si `UrlServidor` tiene una dirección, la app usa siempre esa. Ahora es **`https://amason-api.onrender.com/`** (Render), tanto en el móvil como en el emulador y en Windows.
3. Si se compila con `-p:ApiLocal=true`, `UrlServidor` queda vacía y la app usa la API de tu equipo: `http://10.0.2.2:5164` en el emulador y `http://localhost:5164` en Windows o en un móvil por cable USB (`instalar-movil-local.bat` redirige el puerto).

Para probar cambios en la API antes de publicarlos, añade `-p:ApiLocal=true` al comando que compila la app. No hace falta cambiar el código.

### 5.3 Probar la app en el PC (Windows), sin emulador

Es la forma más rápida de probar mientras desarrollas. Con el interruptor `-p:EnWindows=true` se compila la app como programa de Windows. **Es solo para probar: la app que se entrega es la de Android.**

**Lo más fácil: doble clic en `iniciar.bat`** (en la carpeta `app-dotnet`). Despierta la API de Render (puede tardar hasta un minuto si llevaba un rato sin uso) y abre la app. No arranca la API en tu PC; para eso está `iniciar-local.bat`.

Si prefieres hacerlo a mano:

```powershell
dotnet run --project src/AmaSonReparto -p:EnWindows=true
```

Se abrirá una ventana con la app. El repartidor entra en Inicio. Comenzar ruta pone la ruta en curso en MySQL y abre el mapa. La campana muestra avisos de planificación y recogidas pendientes. Mientras la app está activa comprueba las devoluciones cada 30 segundos. En Android permite las notificaciones para recibirlas en el sistema. Ver recorrido está debajo del botón de navegación y numera los destinos pendientes. Si falta el trazado se muestran las ubicaciones disponibles. Pedidos incluye las entregas y recogidas pendientes con los mismos números de parada. El historial resume las últimas 50 rutas finalizadas del repartidor. El mapa requiere conexión a internet. Las funciones de móvil (GPS real, cámara para el QR) se tienen que probar en Android.

---

## 6. La API en Render (sin portátil encendido)

La API está publicada en **https://amason-api.onrender.com** con el plan gratuito. Render compila y ejecuta la API a partir de estos archivos:

- [`Dockerfile`](Dockerfile) y `.dockerignore`: compilan la API en Release y la dejan lista para ejecutar.
- [`render.yaml`](../render.yaml), en la raíz del repositorio: define el servicio `amason-api` (Docker, plan gratuito, Frankfurt) y sus variables.

En el servidor la API usa el puerto de la variable `PORT` y funciona en modo `Production`: no carga los user-secrets ni la clave JWT de desarrollo, solo las variables de entorno.

### Variables de entorno (Render → amason-api → Environment)

| Variable                             | Valor                                                                                         |
| ------------------------------------ | --------------------------------------------------------------------------------------------- |
| `ConnectionStrings__AmaSonLectura` | `Server=HOST;Port=3306;Database=1DAM_alumnoXX;User=USUARIO;Password='CLAVE';` |
| `OpenRouteService__ApiKey`         | La clave de OpenRouteService (la misma que en user-secrets)                                  |
| `Jwt__Key`                         | La genera Render. Si cambia, todos tienen que volver a iniciar sesión                        |
| `Correo__PasswordApp`              | Contraseña para avisar por correo al cliente. Opcional. El plan gratuito de Render bloquea el puerto 587: usa un servicio con el 2525 (por ejemplo, Brevo) con `Correo__SmtpHost`, `Correo__SmtpPuerto` y `Correo__SmtpUsuario` |

Los valores se escriben **solo en Render**, nunca en Git. En los nombres, `__` (dos guiones bajos) equivale a `:`.

### Publicar cambios

Render está conectado a la rama **`rama-alfonso`**. Al subir un commit que cambie `src/AmaSonApi`, `src/AmaSon.Shared` o el `Dockerfile`, vuelve a desplegar solo (unos 5-10 minutos). Los cambios que solo afectan a la app no despliegan nada. Mira el estado en **Events** y los errores en **Logs**.

### Comprobar que funciona

- `https://amason-api.onrender.com/salud` responde `"ok"` si la API está viva. La dirección principal (`/`) da **404**: es normal, la API no tiene página de inicio.
- Si falla la base de datos, la API responde 503 sin detalles. En **Logs** queda el número del error de MySQL (por ejemplo, 1045 es usuario o contraseña incorrectos).
- **Se duerme tras unos 15 minutos sin uso.** La primera petición después puede tardar hasta un minuto. Antes de una demostración, abre `/salud` un minuto antes.

### Desplegarla desde cero

1. En [render.com](https://render.com), entra con GitHub y pulsa **New → Blueprint**.
2. Elige el repositorio `alfonso908/amaSon` y la rama `rama-alfonso`. Render encuentra `render.yaml` solo.
3. Rellena las variables de la tabla de arriba y pulsa **Deploy Blueprint**.
4. Pon la dirección que te dé en `UrlServidor` (`src/AmaSonReparto/Constantes.cs`) y vuelve a instalar la app.

---

## 7. Versiones fijadas (no cambiarlas sin avisar al grupo)

| Paquete                                           | Versión | Motivo                                                                                        |
| ------------------------------------------------- | -------- | --------------------------------------------------------------------------------------------- |
| `Pomelo.EntityFrameworkCore.MySql`              | 9.0.0    | Es la última estable. Solo funciona con **EF Core 9**                                  |
| `Microsoft.EntityFrameworkCore.Design`          | 9.0.23   | Tiene que coincidir con EF Core 9 por Pomelo. **No subir a 10**                         |
| `dotnet-ef` (herramienta)                       | 9.0.23   | Igual que el anterior                                                                         |
| `MySqlConnector`                                | 2.6.2    | Fijada para evitar una vulnerabilidad de la 2.4.0                                             |
| `Microsoft.Bcl.Cryptography`                    | 10.0.16  | Fijada para evitar una vulnerabilidad de la 10.0.2                                            |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 10.0.16  | Login con JWT                                                                                 |
| `BCrypt.Net-Next`                               | 4.2.0    | Hash de contraseñas                                                                          |
| `Microsoft.Maui.Controls`                       | 10.0.130 | La 11.x es para .NET 11                                                                       |
| `Mapsui.Maui`                                   | 5.2.0    | Mapa de OpenStreetMap (gratis, sin clave). Necesita `.UseSkiaSharp()` en `MauiProgram.cs` |
| `ZXing.Net.Maui.Controls`                       | 0.10.4   | Lector de códigos QR (escanear paquetes y el QR del punto al entregar)                       |
| `CommunityToolkit.Mvvm`                         | 8.4.2    | MVVM (`ObservableObject`, `RelayCommand`)                                                 |

Herramienta EF opcional. Sirve para generar los modelos a partir de la BD existente con `dotnet ef dbcontext scaffold`:

```powershell
dotnet tool install --global dotnet-ef --version 9.0.23
```

---

## 8. Problemas frecuentes

| Error                                                                      | Solución                                                                                                                   |
| -------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------- |
| `NETSDK1147 ... maui-android`                                            | Falta el workload: ve al paso 2.2                                                                                           |
| `XA0031` / error de versión de Java                                     | `JAVA_HOME` apunta a un JDK que no vale (24, 27…). Ve al paso 2.4 y usa el 17 o el 21                                    |
| `XA5300` / no encuentra el Android SDK                                   | Falta `ANDROID_HOME` o el SDK no tiene API 36. Ve a los pasos 2.3 y 2.4                                                   |
| Errores de EF Core al compilar la API                                      | Alguien ha subido EF Core a 10.x. Pomelo 9 solo funciona con EF Core 9                                                      |
| La app no conecta con la API                                               | En el emulador usa `10.0.2.2`, no `localhost`. En un móvil real, revisa la IP y el firewall                            |
| El SDK usado no es el 10                                                   | `global.json` exige .NET 10: instálalo (paso 2.1)                                                                        |
| `NETSDK1147 ... maui-tizen` (u otro workload raro)                       | Los workloads de .NET 10 se instalaron a medias (pasa si los instaló Visual Studio). Repite el paso 2.2 como administrador |
| `Solo se permite un uso de cada dirección de socket` al arrancar la API | Ya hay otra API abierta en el puerto 5164. Ciérrala: `Stop-Process -Name AmaSonApi`                                      |
| La app tarda mucho la primera vez                                         | Render estaba dormido (plan gratuito). Espera hasta un minuto (sección 6)                                                  |
| El login dice `MySQL: Access denied for user ...`                        | Usuario, contraseña o base incorrectos en la conexión. Recuerda que cada usuario solo entra en su base `1DAM_alumnoXX`    |
| La app sigue usando Render y no mi API                                     | Compila la app con `-p:ApiLocal=true` para usar la API de tu equipo (sección 5.2)                       |

---

## 9. Normas de Git para esta carpeta

- Trabajamos en la rama **`rama-dotnet`**.
- **Nunca** subas contraseñas ni cadenas de conexión. Van en user-secrets (paso 4).
- `bin/`, `obj/` y `*.user` ya están en el `.gitignore`.

---

## 10. Estado del proyecto

- [X] Solución y proyectos creados (API, app Android y librería compartida)
- [X] Paquetes NuGet instalados y con versiones fijadas
- [X] Login de repartidores (JWT) con las cuentas de la base de datos
- [X] Todos los datos en MySQL, sin datos de prueba en memoria
- [ ] Bloquear las demás pantallas de la app si no hay sesión iniciada
- [X] App: matrícula, paquetes pendientes y navegación paso a paso con GPS o simulador
- [X] Comenzar la ruta y confirmar entregas (QR, DNI y firma) guardándolo en MySQL
- [ ] Terminar la ruta desde la app
- [X] Administrador: mapa con todas las rutas, lista de repartidores, altas y bajas
- [X] Punto de recogida: inicio de sesión, paquetes que le llegan y su código QR
- [X] Administrador: pedidos con sus productos y alta de puntos de recogida
- [X] Conexión con la base MySQL del instituto (TLS y esquema real)
- [X] API publicada en Render: la app funciona sin portátil encendido
- [X] Inicio del repartidor, recorrido numerado y avisos de devoluciones

### Justificante de cliente ausente

La API móvil comparte el código de FTPS y de envío de justificantes con la web. Compila el contenedor desde la raíz del repositorio con `docker build -f app-dotnet/Dockerfile -t amason-api .`. Configura `Ftp__Servidor`, `Ftp__Puerto`, `Ftp__Usuario`, `Ftp__Password`, `Correo__SmtpHost`, `Correo__SmtpPuerto`, `Correo__PasswordApp` y `Correo__UrlWeb` en el entorno de la API. El móvil solo recibe la URL de su API. Al desviar un pedido a un punto, se puede elegir un JPEG o PNG de hasta 5 MB.
