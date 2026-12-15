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

- `ConnectionStrings:AmaSonLectura` contiene la conexión MySQL de clase. Tiene prioridad sobre `AmaSonDb`. Se conserva este nombre por compatibilidad con el esquema del instituto.
- `Datos:Temporales` debe estar en `false` para leer MySQL. En desarrollo, `true` utiliza usuarios y datos ficticios en memoria.

La cuenta MySQL solo tiene permiso sobre su propia base (`1DAM_alumnoXX`). Con otra base el servidor responde `Access denied ... to database`. La dirección del servidor (`HOST`) y el usuario no se escriben aquí porque este repositorio es público: pídelos al grupo.

Para guardar la conexión **sin que la contraseña se vea en pantalla ni quede en el historial**, ejecuta esto en PowerShell desde `app-dotnet` (cambia `HOST`, `1DAM_alumnoXX` y `USUARIO` por los tuyos):

```powershell
$p = Read-Host "Contraseña MySQL" -AsSecureString; $c = [System.Net.NetworkCredential]::new('', $p).Password; $c = "'" + $c.Replace("'", "''") + "'"; dotnet user-secrets set "ConnectionStrings:AmaSonLectura" "Server=HOST;Port=3306;Database=1DAM_alumnoXX;User=USUARIO;Password=$c;" --project src/AmaSonApi; Remove-Variable c, p
```

La contraseña queda entre comillas simples, así que funciona aunque lleve `;`, `=` o `'`. Si al escribirla solo aparece un asterisco, no se ha pegado bien: escríbela a mano.

La conexión al servidor usa TLS sin validar la identidad del servidor. No requiere configurar una huella ni un archivo PEM.

**Diferencias del esquema del instituto** con el provisional de `bdTest` (la API ya las tiene en cuenta con `AmaSonLectura`):

- La columna del punto de recogida en `paquete` es `id_punto` (no `id_punto_recogida`).
- Los estados de `paquete` son `en_preparacion`, `enviado`, `en_reparto`, `en_punto_recogida`, `entregado`, `cancelado` y `devuelto`.
- No hay rol `Administrador`: los roles **Ceo** y **Logistica** entran en la app como administradores. `Repartidor` y `PuntoRecogida` entran con su rol; el resto (`Cliente`, `Compras`, `Contabilidad`, `JefeAdministracion`, `JefeLogistica`) no pueden entrar en la app.
- Las contraseñas están guardadas con **BCrypt**.

Las operaciones disponibles dependen de los permisos de la cuenta MySQL. El login consulta la cuenta y la posición se mantiene en memoria. En desarrollo hay que iniciar sesión de nuevo al reiniciar la API. La cuenta de la aplicación es distinta de la cuenta MySQL.

Desde esta carpeta ejecuta `iniciar.bat` para Windows o `instalar-movil.bat` para Android por USB. Los lanzadores reutilizan la API que esté escuchando en el puerto 5164. Reiníciala si has cambiado el código o la configuración. No ejecutes scripts SQL sobre el servidor compartido.

Para abrir la app de Windows con datos de prueba, haz doble clic en `iniciar-local.bat`. El lanzador abre la API local en el puerto 5165 y dirige la app a ese puerto. Para ver la ruta de Javier López, entra con `javier.lopez@example.com` y la contraseña `1234`. Al terminar, cierra la app y la ventana «amaSon API local».

Para probar la misma ruta en Android, conecta el móvil por USB, acepta la depuración USB y ejecuta `instalar-movil-local.bat`. El lanzador instala y abre la app y conecta el móvil a la API de prueba del PC. Para volver al modo habitual en el móvil, ejecuta `instalar-movil.bat`. El lanzador local compila la app con `-p:ApiLocal=true` para que use la API del PC en vez de la de Render (sección 5.2).

El lanzador de Android usa letras de unidad temporales para acortar las rutas de compilación y evitar el error `APT2265` de AAPT2 cuando hay tildes en la ruta. Las libera al terminar la compilación.

### Base local de pruebas con escritura

Reserva `AmaSonDb` para una instancia de pruebas propia con el esquema provisional. No uses aquí las credenciales del instituto.

La cadena de conexión **no se sube a Git** porque lleva la contraseña de MySQL. Cada uno la guarda en su equipo con **user-secrets**:

```powershell
dotnet user-secrets set "ConnectionStrings:AmaSonDb" "Server=HOST;Port=3306;Database=NOMBRE_BD;User=USUARIO;Password=CLAVE;" --project src/AmaSonApi
```

`NOMBRE_BD` es el nombre de tu base local. Si la contraseña lleva `;`, `'` o `"`, escríbela entre comillas simples: `Password='mi;clave';` (y una `'` dentro se pone doble: `''`).

Evita imprimir la lista completa de secretos o compartirla en capturas.

### Clave para el login (JWT) — opcional en desarrollo

La API firma los tokens de login con una clave secreta. Para que funcione nada más clonar, `appsettings.Development.json` ya trae una **clave de prueba, solo para desarrollo**. No tienes que hacer nada para usar el usuario de prueba.

Si quieres tu propia clave (y es **obligatorio** en el servidor real), genérala con estos dos comandos. La de user-secrets tiene prioridad sobre la de prueba:

```powershell
$clave = [Convert]::ToBase64String((1..48 | ForEach-Object { Get-Random -Maximum 256 }))
```

```powershell
dotnet user-secrets set "Jwt:Key" $clave --project src/AmaSonApi
```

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

**Las contraseñas no se escriben aquí**: en la base solo está su hash BCrypt y este repositorio es público. Pídelas a quien gestiona la base. Las cuentas de la tabla siguiente **no** existen en la base real.

### Usuarios de prueba (solo en memoria)

En desarrollo, sin ninguna de las dos conexiones, la API carga usuarios y rutas de prueba en memoria. Los usuarios cortos solo existen en el modo de prueba en memoria.

Si tienes guardada la conexión a MySQL pero quieres seguir con los datos de prueba (por ejemplo, porque el servidor no está encendido), no hace falta borrarla. Activa este interruptor y reinicia la API:

```powershell
dotnet user-secrets set "Datos:Temporales" "true" --project src/AmaSonApi
```

Para volver a usar MySQL: `dotnet user-secrets remove "Datos:Temporales" --project src/AmaSonApi`. Si la API no puede conectar con MySQL, el login lo dice en pantalla ("La API no puede conectar con la base de datos").

El login devuelve el rol de cada cuenta:

| Email                        | Contraseña    | Rol           |
| ---------------------------- | -------------- | ------------- |
| `ernesto.cazzo@amason.com` | `amason1234` | Administrador |
| `ana.lopez@amason.com`     | `amason1234` | Repartidor    |
| `luis.sanchez@amason.com`  | `amason1234` | Repartidor    |
| `admin@amason.es`          | `1234`       | Administrador |
| `repartidor@amason.es`     | `1234`       | Repartidor    |
| `punto@amason.es`          | `1234`       | Punto de recogida |

Para probar el login sin la app, arranca la API y abre `src/AmaSonApi/AmaSonApi.http` en VS Code ("Send Request").

Al usar el SQL de `bdTest`, las contraseñas de prueba con SHA-256 funcionan en el entorno `Development`. Las cuentas de un servidor real deben tener contraseñas guardadas con BCrypt.

### Furgoneta, entregas y recorrido

Entra con `ana.lopez@amason.com` para ver la furgoneta `1234LMN` y los dos paquetes de la ruta de prueba. Entra con `luis.sanchez@amason.com` para ver la furgoneta `5678KJH` con una ruta planificada sin paquetes. En modo de prueba en memoria, también puedes usar `repartidor@amason.es` con `1234` para probar dos entregas de ejemplo en Málaga.

**Pedidos** muestra la matrícula y los paquetes pendientes del repartidor autenticado. **Mapa** abre la primera parada del recorrido. Toca otra entrega en **Pedidos** para navegar a esa dirección. En Android se usa el GPS para seguir el trayecto y recalcularlo si te desvías. En Windows, usa **Simular** para ver las indicaciones y el avance.

En las rutas de demostración, **Confirmar entrega** comprueba el QR del paquete y el DNI o NIE del receptor. Para un punto de recogida, pide el QR del paquete y el QR del punto. Con `repartidor@amason.es`, el paquete `AMS-DEMO-000007` de la Alameda Principal usa el código de punto `AMS-PR-0001`. Puedes introducir los códigos a mano en Windows. Las confirmaciones de demostración aparecen en el mapa y se pierden al reiniciar la API.

Para calcular el recorrido, crea una cuenta en [HeiGIT](https://account.heigit.org/), abre **API Key** y pulsa **Copiar** junto a **Basic Key**. El botón de las flechas regenera la clave. Guarda la clave en los secretos locales de la API. Las rutas salen del almacén de Málaga (Avenida de Velázquez 100, polígono de Guadaljaire), que ya viene en `appsettings.json` (también vale para Render). Solo hace falta guardar las coordenadas si el almacén es otro.

```powershell
dotnet user-secrets set "OpenRouteService:ApiKey" "<TU_CLAVE>" --project src/AmaSonApi
# Solo si el almacén es otro (estas son las de Málaga):
dotnet user-secrets set "Rutas:Almacen:Latitud" "36.691985" --project src/AmaSonApi
dotnet user-secrets set "Rutas:Almacen:Longitud" "-4.456094" --project src/AmaSonApi
```

Reinicia la API tras configurar los secretos. La clave anterior `Rutas:ApiKey` también funciona. La API envía al geocodificador la calle y el código postal. El mapa marca el destino como aproximado si el geocodificador ubica la calle o estima la posición del portal. Si alguna dirección impide ordenar el recorrido completo, puedes seguir abriendo desde **Pedidos** las entregas que sí se puedan ubicar.

### Administrador

Entra con `admin@amason.es` (`1234`) o `ernesto.cazzo@amason.com` para ver la barra del administrador:

- **Rutas**: las rutas actuales de todos los repartidores en un mapa, cada una de un color, con el almacén y las paradas. Toca una tarjeta de abajo para acercarte a esa ruta (y otra vez, o **Ver todas las rutas**, para volver). Si una furgoneta se aleja más de 150 m de su recorrido (se cambia con `Rutas:DesvioMetros`), sale un aviso naranja bajo el resumen con el repartidor, la distancia y desde qué hora; su furgoneta lleva un anillo naranja y su tarjeta se marca. Tocar el aviso acerca el mapa a ella. Necesita el recorrido calculado (clave de OpenRouteService) y no avisa cuando ya ha hecho todas las entregas y vuelve al almacén. Las líneas necesitan la clave de OpenRouteService, igual que el mapa del repartidor.
- **Repartidores**: la lista con la furgoneta y el progreso de cada uno. **+ Nuevo** da de alta a un repartidor (la contraseña se guarda con BCrypt y debe tener al menos 8 caracteres). **Dar de baja** impide que vuelva a iniciar sesión, pero no borra sus rutas ni sus entregas; **Reactivar** lo deshace.
- **Pedidos**: los pedidos de los clientes, del más reciente al más antiguo, con buscador (cliente o número) y filtro por estado. Al tocar uno se ven sus productos (cantidad, precio e importe), los totales, el cliente, la forma de pago y los paquetes en los que se envía.
- **Puntos**: los puntos de recogida con su dirección, su QR y cuántos paquetes tienen en el punto y en camino. **+ Nuevo** da de alta una tienda o kiosco: sus datos (nombre comercial, CIF, dirección, horario y teléfono) y el email y la contraseña con los que entrará en la app como punto de recogida.

La API protege todo esto con el rol del token: un repartidor recibe un 403 si llama a `api/admin/...`. En MySQL, los pedidos salen de `pedido`, `linea_pedido`, `producto`, `categoria`, `cliente` y `paquete`; el alta de un punto crea, en una sola transacción, su fila en `usuario` (con el rol de punto de recogida) y la de `punto_colaborador`, ya aprobada. Con los datos de prueba en memoria, las altas y bajas se pierden al reiniciar la API.

### Punto de recogida

Entra con `punto@amason.es` (`1234`), el **Kiosco Alameda** de las rutas de demostración:

- **Paquetes**: los que ya están en el punto esperando al cliente y los que vienen de camino (con la furgoneta y el repartidor que los trae).
- **Mi QR**: el código del punto (`AMS-PR-0001`), el que escanea el repartidor al dejar un paquete. Cuando `repartidor@amason.es` confirma `AMS-DEMO-000007` con ese QR, el paquete pasa de "En camino" a "En el punto".

En MySQL, el punto es un usuario con el rol `punto_colaborador` (o `PuntoRecogida`) y su fila en `punto_colaborador`. Su código QR es `AMS-PR-` seguido de su `id_usuario` con 4 cifras (por ejemplo, `AMS-PR-0016`). Los paquetes "en camino" son los suyos en estado `registrado`, `enviado` o `en_reparto`, y los que están "en el punto", los de estado `en_punto` o `en_punto_recogida` (según el esquema).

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
3. Si se compila con `-p:ApiLocal=true`, `UrlServidor` queda vacía y la app usa la API de tu equipo: `http://10.0.2.2:5164` en el emulador y `http://localhost:5164` en Windows o en un móvil por cable USB (`instalar-movil.bat` redirige el puerto).

Para probar cambios en la API antes de publicarlos, añade `-p:ApiLocal=true` al comando que compila la app. No hace falta cambiar el código.

### 5.3 Probar la app en el PC (Windows), sin emulador

Es la forma más rápida de probar mientras desarrollas. Con el interruptor `-p:EnWindows=true` se compila la app como programa de Windows. **Es solo para probar: la app que se entrega es la de Android.**

**Lo más fácil: doble clic en `iniciar.bat`** (en la carpeta `app-dotnet`). Arranca la API en otra ventana (si no lo estaba ya), espera a que responda y abre la app. Para cerrarlo todo, cierra la app y la ventana "amaSon API".

Si prefieres hacerlo a mano: con la API arrancada (5.1), en otra terminal:

```powershell
dotnet run --project src/AmaSonReparto -p:EnWindows=true
```

Se abrirá una ventana con la app. El repartidor entra en Inicio. Comenzar ruta abre el mapa y recuerda el inicio de navegación en el dispositivo. No cambia la ruta en MySQL. La campana muestra avisos de planificación y recogidas pendientes. Mientras la app está activa comprueba las devoluciones cada 30 segundos. En Android permite las notificaciones para recibirlas en el sistema. Ver recorrido está debajo del botón de navegación y numera los destinos pendientes. Si falta el trazado se muestran las ubicaciones disponibles. Pedidos incluye las entregas y recogidas pendientes con los mismos números de parada. El historial resume las últimas 50 rutas finalizadas del repartidor con datos existentes de solo lectura. El mapa requiere conexión a internet. Las funciones de móvil (GPS real, cámara para el QR) se tienen que probar en Android.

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

Los valores se escriben **solo en Render**, nunca en Git. En los nombres, `__` (dos guiones bajos) equivale a `:`.

### Publicar cambios

Render está conectado a la rama **`rama-alfonso`**. Al subir un commit que cambie `src/AmaSonApi`, `src/AmaSon.Shared` o el `Dockerfile`, vuelve a desplegar solo (unos 5-10 minutos). Los cambios que solo afectan a la app no despliegan nada. Mira el estado en **Events** y los errores en **Logs**.

### Comprobar que funciona

- `https://amason-api.onrender.com/salud` responde `"ok"` si la API está viva. La dirección principal (`/`) da **404**: es normal, la API no tiene página de inicio.
- Si falla la base de datos, la API responde 503 con la causa que da MySQL (por ejemplo, `Access denied for user ...`), sin mostrar nunca la contraseña.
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
| `ZXing.Net.Maui.Controls`                       | 0.10.4   | Lector de códigos QR                                                                         |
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
- [X] Login de repartidores (JWT) con usuarios de prueba en memoria
- [X] Login y lectura de la ruta asignada desde MySQL cuando se configura la conexión
- [ ] Bloquear las demás pantallas de la app si no hay sesión iniciada
- [X] App: matrícula, paquetes pendientes y navegación paso a paso con GPS o simulador
- [X] Confirmación de entrega por QR en rutas de demostración
- [ ] Guardar confirmaciones de entrega en MySQL
- [X] Administrador: mapa con todas las rutas, lista de repartidores, altas y bajas
- [X] Punto de recogida: inicio de sesión, paquetes que le llegan y su código QR
- [X] Administrador: pedidos con sus productos y alta de puntos de recogida
- [X] Conexión con la base MySQL del instituto (TLS y esquema real)
- [X] API publicada en Render: la app funciona sin portátil encendido
- [X] Inicio del repartidor, recorrido numerado y avisos de devoluciones
