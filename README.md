# amaSón
Aplicación de amaSón: paquetería y tienda web propia.

| Carpeta | Contenido |
|---|---|
| `backend/` | API REST en ASP.NET Core (.NET 10) por capas: Api, Aplicación, Dominio e Infraestructura |
| `frontend/` | Web en Angular: tienda, área de clientes, empresas y puntos, y área de empleado |
| `app-dotnet/` | App Android para repartidores, administradores y puntos de recogida, con su propia API en C#. Tiene su [guía completa](app-dotnet/README.md) |
| `database/` | Esquema (`amason_esquema_v11.sql`), datos de prueba (`datos_prueba.sql`) y textos de las pantallas en español e inglés (`textos.sql`) |
| `docs/` | Enunciado, esquema, paleta y [decisiones](docs/decisiones.md) |

## Requisitos

- Docker Desktop
- SDK de .NET 10
- Node.js compatible con Angular CLI (22.22.3+, 24.15.0+ o 26+) y Google Chrome (para las pruebas de Angular)

## 1. Base de datos

```powershell
Copy-Item .env.example .env
```

Cambia las contraseñas de `.env` (no se sube a Git) y arranca MySQL:

```powershell
docker compose up -d
```

La primera vez se cargan el esquema y los datos de prueba. Para empezar de cero:

```powershell
docker compose down -v
```

### Usar una base de datos que ya existe

Si la base de datos ya está en un servidor, no hace falta Docker: rellena en `.env` los datos `BD_SERVIDOR`, `BD_PUERTO`, `BD_NOMBRE`, `BD_USUARIO` y `BD_PASSWORD` y reinicia la API. Si están rellenos, mandan sobre `ConnectionStrings:Amason`; si están vacíos, se usa esa cadena (apartado 2). `Jwt:Clave` hace falta en los dos casos. Las pruebas no leen nunca estos datos.

Si el servidor es MariaDB, pon también `BD_VERSION` con su versión (por ejemplo `11.8.8-mariadb`); sin ella se da por hecho MySQL 8.4.

Para crear pedidos, la base de datos necesita al menos una empresa `propia` con productos activos y con stock, y una tarifa activa de tipo `paquete`.

Para probar la aplicación en una base de datos que ya tiene el esquema v11 y sus datos oficiales, carga en este orden `database/datos_servidor.sql` y `database/textos.sql`:

```
mysql --default-character-set=utf8mb4 -h SERVIDOR -u USUARIO -p BASE_DE_DATOS < database/datos_servidor.sql
mysql --default-character-set=utf8mb4 -h SERVIDOR -u USUARIO -p BASE_DE_DATOS < database/textos.sql
```

Solo añaden datos y se pueden volver a cargar. Las cuentas que ya había no cambian de contraseña; las nuevas usan `Amason2026!`:

| Departamento | Correo | Notas |
|---|---|---|
| Dirección | direccion.prueba@amason.com | Todos los permisos |
| Administración | administracion.prueba@amason.com | Todos los permisos |
| Logística | logistica.prueba@amason.com | Jefatura de logística |
| Reparto | reparto.prueba@amason.com | Disponible |
| Compras | compras.prueba@amason.com | |
| Contabilidad | contabilidad.prueba@amason.com | Facturas, pagos e informes |
| Ventas | ventas.prueba@amason.com | |
| Ventas sin permisos | sinpermisos.prueba@amason.com | Solo ve el aviso |
| Cliente particular | cliente.prueba@example.com | Un pedido pendiente y otro entregado sin facturar |
| Empresa colaboradora | empresa.prueba@example.com | Cobro acumulado el día 5, tres paquetes sin ruta |
| Punto colaborador | punto.prueba@example.com | Aprobado |

También da todos los permisos a `carlos.ruiz@amason.com` y añade 14 productos, los ajustes que faltan y tres solicitudes.

## 2. Secretos del backend

Los secretos no van en Git: se guardan con `user-secrets` (o en variables de entorno). Usa el usuario y la contraseña de MySQL de tu `.env`:

```powershell
cd backend/AmaSon.Api
```

```powershell
dotnet user-secrets set "ConnectionStrings:Amason" "Server=localhost;Port=3306;Database=amason;User=amason_app;Password=TU_PASSWORD"
```

```powershell
dotnet user-secrets set "Jwt:Clave" "una-clave-aleatoria-de-al-menos-32-caracteres"
```

Pago con tarjeta (REDSYS, entorno de pruebas). El código de comercio y la clave de pruebas los da REDSYS en su documentación para desarrolladores:

```powershell
dotnet user-secrets set "Redsys:CodigoComercio" "TU_CODIGO_DE_COMERCIO"
```

```powershell
dotnet user-secrets set "Redsys:Clave" "TU_CLAVE_SHA256_EN_BASE64"
```

Sin estos dos datos se paga en una pasarela simulada de la propia API (`/api/tienda/redsys/simulador`), que funciona como la de REDSYS: pide la tarjeta, firma la respuesta y vuelve a la tienda. Vale cualquier número de tarjeta correcto (por ejemplo 4111 1111 1111 1111) con una caducidad futura; la 4000 0000 0000 0002 sale siempre denegada y "Cancelar" deja el pago como fallido. No se cobra nada ni se guarda la tarjeta.

Las claves con las que se cifran las contraseñas de Gmail se crean solas la primera vez en `%LOCALAPPDATA%\amason\claves` (fuera del repositorio). Se puede cambiar la carpeta con `DataProtection:Carpeta`.

## 3. Arrancar la API

```powershell
dotnet run --project backend/AmaSon.Api --launch-profile http
```

La API queda en `http://localhost:5065`.

## 3b. Arrancar la web (Angular)

En Windows, abre `iniciar-web.bat` desde la raíz del repositorio. Si hace falta, inicia Docker Desktop, arranca MySQL y espera a que responda. Después arranca o reutiliza la API en modo local en el puerto 5065, instala las dependencias si falta Angular y abre la web en el navegador.

Para este lanzador, el `.env` debe tener `BD_SERVIDOR=127.0.0.1`, `BD_PUERTO=3306` y `BD_NOMBRE=amason`. Configura `BD_USUARIO` y `BD_PASSWORD` con los mismos valores que `MYSQL_USER` y `MYSQL_PASSWORD`, y guarda `Jwt:Clave` en los secretos del backend. El contenedor publica MySQL solo en el equipo y conserva los datos en un volumen de Docker.

Para arrancar solo la API con su configuración habitual, abre `iniciar-api-web.bat`. Si esa API ocupa el puerto 5065, ciérrala antes de usar el lanzador local. Al cerrar las consolas se detienen Angular y la API que hayas iniciado. MySQL sigue disponible en Docker Desktop.

Para trabajar con la base remota, abre `iniciar-web-remota.bat`. La web usa el puerto 4201 y su propia API el 5067. Configura `ConnectionStrings:AmasonRemota` en los secretos de `backend/AmaSon.Api`. La API usa TLS y las acciones de la web se aplican a la base remota con los permisos de la cuenta configurada. Si la versión remota difiere de MariaDB 11.8, configura también `BaseDatosRemota:Version`.

Los lanzadores usan la carpeta del BAT y las instalaciones de .NET y Node.js que estén en el `PATH`. Si ya tienes Angular instalado y cambia el fichero `frontend/package-lock.json`, ejecuta `npm ci --prefix frontend` desde la raíz. Puedes ejecutar `.\iniciar-web.bat --sin-navegador` para dejar la web disponible sin abrir una pestaña.

Para arrancar Angular manualmente, con la API arrancada, ejecuta en otra terminal:

```powershell
cd frontend
npm install
npx ng serve
```

La web queda en `http://localhost:4200` y pasa las llamadas a `/api` a la API (ver `frontend/proxy.conf.json`). Las pruebas de Angular se ejecutan con `npx ng test --watch=false --browsers=ChromeHeadless`.

## 3c. Abrir la web en el móvil y en el portátil

`iniciar-web-red.bat` (doble clic) arranca la API y la web por HTTPS abierta a la red (`ng serve --host 0.0.0.0 --ssl`), y muestra la dirección que hay que abrir: `https://IP-DE-ESTE-PC:4200`. Ábrela con esa misma dirección en el móvil y en el portátil, no con `localhost`: la sesión se guarda por dirección y el pago con tarjeta vuelve a ella. El .bat arranca la API con los enlaces de los correos apuntando a esa IP. Angular necesita Node 22.22 o más nuevo: el .bat usa el de `C:\Program Files\nodejs` si está instalado.

HTTPS hace falta para la cámara del móvil (escáner de QR). El certificado lo crea Angular para pruebas, así que el navegador avisa de que no es seguro: pulsa Avanzado › Continuar.

La primera vez, abre el puerto 4200 en el firewall de Windows (pide permiso de administrador):

```powershell
Start-Process powershell -Verb RunAs -ArgumentList '-NoProfile -Command New-NetFirewallRule -DisplayName ''amaSon web 4200'' -Direction Inbound -Protocol TCP -LocalPort 4200 -Action Allow -Profile Any; pause'
```

La IP puede cambiar al reconectar la wifi: si cambia, vuelve a abrir el .bat. Muchas wifis de centros (la del instituto también) no dejan que los dispositivos se vean entre sí. En ese caso, enciende en el portátil la zona wifi de Windows (Configuración › Red e Internet › Zona con cobertura inalámbrica móvil), conecta el móvil a esa red y abre el .bat: detecta la zona wifi y da la dirección `https://192.168.137.1:4200`. Otra opción es compartir datos desde un móvil y conectar a esa red el portátil y el otro móvil.

### Desde internet, con la IP pública o un túnel

1. En el `.env`, pon en `WEB_URL` la dirección con la que se entra desde fuera, por ejemplo `WEB_URL=http://83.45.10.20:4200`, y reinicia la API. Es la que llevan los enlaces de los correos. Sin ella funciona todo menos cambiar la contraseña olvidada desde fuera: ese enlace iría a `localhost`, para que nadie pueda hacer que apunte a su propia web.
2. Arranca la web abierta a la red:

```powershell
npm start --prefix frontend -- --host 0.0.0.0
```

3. Con la IP pública, abre el puerto 4200 en el router hacia este ordenador. Abre solo ese: el 3306 (MySQL), el 2121 (FTP) y el 5065 (API) no hacen falta. Con un túnel o un dominio no hay que abrir nada, pero Angular pide autorizar el nombre: añade `--allowed-hosts nombre.del.tunel`.

La web se queda siempre en la dirección con la que se ha entrado, también al volver de pagar. Es para enseñarla y probarla: `ng serve` no está pensado para tener la web publicada de forma permanente, y los datos de prueba llevan una contraseña conocida.

## 4. Cuentas de correo (Gmail)

Cada trabajador tiene una cuenta amaSón (`nombre@amason.com`). Con ella entra en la aplicación y se escribe con sus compañeros: ese correo interno se queda en la base de datos y no pasa por Gmail.

El correo de fuera sale y entra por un único buzón de Gmail de la empresa (el activo de `cuenta_correo`, `amason.empresa@gmail.com` en los datos de prueba). Cada trabajador tiene en él su dirección con etiqueta, `amason.empresa+nombre@gmail.com`: es la que ven los de fuera y por la que la API sabe a quién va lo que llega.

1. En la cuenta de Google del buzón, activa la verificación en dos pasos y crea una **contraseña de aplicación**.
2. Guárdala en los secretos de la API (nunca en Git ni en la base de datos):

```powershell
dotnet user-secrets set "Correo:PasswordApp" "LA_CONTRASEÑA_DE_APLICACION" --project backend/AmaSon.Api
```

Sin ella, el correo interno funciona, pero no sale ni entra nada de fuera. El mismo buzón envía los correos de recuperar contraseña y los enlaces de pago.

La API revisa el correo nuevo del buzón cada `minutos_revision_imap` minutos (`configuracion`); la bandeja se actualiza sola cada 15 segundos con lo que haya llegado, y también se puede pedir al momento con "Revisar correo nuevo". Para no hacerlo en local, pon `Correo:RevisarImap` a `false`. Los adjuntos se guardan fuera del repositorio, en `Adjuntos:Carpeta` (por defecto, `%LOCALAPPDATA%\amason\adjuntos`).

## 4a. Ficheros por FTP

Los adjuntos del correo, los documentos, las reclamaciones y las firmas de entrega se guardan en un servidor FTP, siempre cifrado (FTPS). `docker compose up -d` arranca uno (`amason-ftp`, puerto 2121 y 30000-30059 para las transferencias). Sus datos van en el `.env`: `FTP_SERVIDOR`, `FTP_PUERTO`, `FTP_USUARIO`, `FTP_PASSWORD` y `FTP_CERTIFICADO_PROPIO=true`, este último solo para el de docker, que usa un certificado hecho por él mismo. Si `FTP_SERVIDOR` está vacío, los ficheros se guardan en una carpeta de este ordenador, como antes.

Para subir al FTP los ficheros que ya estaban en esa carpeta (con la misma ruta, así se siguen abriendo):

```powershell
dotnet run --project backend/AmaSon.Api -- subir-ficheros-ftp
```

### Correo entre trabajadores

Los correos de una cuenta amaSón a otra pasan por un servidor propio (Mailpit, en `docker compose`): salen por SMTP y se recogen por POP3, sin salir a internet. Copia de `.env.example` a tu `.env` las tres líneas `CORREO_INTERNO_*`, cambia la contraseña y arráncalo:

```powershell
docker compose up -d correo
```

Se ven en http://localhost:8025 con ese usuario y contraseña. Con `CORREO_INTERNO_SERVIDOR` vacío, ese correo solo se guarda en la base de datos.

### Ver la base de datos y los ficheros en el navegador

Los navegadores no abren MySQL ni FTP, así que `docker compose up -d` arranca también dos páginas, solo accesibles desde este ordenador:

| Qué | Dirección | Cómo se entra |
|---|---|---|
| Base de datos (phpMyAdmin) | http://localhost:8080 | Servidor `mysql`, usuario y contraseña `MYSQL_USER` / `MYSQL_PASSWORD` del `.env`. Para la del centro, su IP y sus datos `BD_` |
| Ficheros del FTP | http://localhost:8081 | Sin contraseña; solo lectura |

Si el FTP ya estaba creado con los puertos 30000-30009, `docker compose up -d ftp` lo vuelve a crear con 30 conexiones en vez de 5. Los ficheros no se pierden: están en el volumen `ftp-datos`.

### Históricos de rutas y de recibos (opcional)

Dos bases de datos más, aparte de MySQL: PostgreSQL guarda cómo quedó cada ruta al terminar y BaseX guarda los ficheros de recibos para el banco. Sin ellas todo funciona igual y esas dos listas no aparecen. Para usarlas, rellena en el `.env` `PG_SERVIDOR=localhost`, `PG_PUERTO=5433`, `BASEX_URL=http://localhost:8984` y dos contraseñas inventadas, `PG_PASSWORD` y `BASEX_PASSWORD`. Después:

```powershell
docker compose --profile historicos up -d
```

Y reinicia la API. Las contraseñas se ponen la primera vez que arrancan: cambiarlas luego en el `.env` no las cambia dentro. Solo se guardan las rutas y los recibos hechos desde entonces. Las dos bases solo son accesibles desde este ordenador.

### Copias de seguridad

Hay que guardar las dos cosas a la vez, la base de datos y los ficheros: una sin la otra deja documentos que no se abren. Con las de docker:

```powershell
docker exec amason-mysql sh -c 'MYSQL_PWD=$MYSQL_ROOT_PASSWORD mysqldump -uroot --single-transaction --routines --triggers $MYSQL_DATABASE > /tmp/amason.sql'
```

```powershell
docker cp amason-mysql:/tmp/amason.sql copia-amason.sql
```

```powershell
docker exec amason-ftp tar czf /tmp/ficheros.tgz -C /home/ftpusers/amason .
```

```powershell
docker cp amason-ftp:/tmp/ficheros.tgz copia-ficheros.tgz
```

Si usas los históricos:

```powershell
docker exec amason-postgres pg_dump -U amason -f /tmp/rutas.sql amason
```

```powershell
docker cp amason-postgres:/tmp/rutas.sql copia-rutas.sql
```

```powershell
docker cp amason-basex:/opt/basex/data copia-recibos
```

Guárdalas en otro ordenador y fuera de Git: llevan datos personales.

### Comprobar que todo responde

`http://localhost:5065/salud` contesta 200 si funcionan la base de datos y los archivos, y 503 si falla alguno. Sirve para un programa de vigilancia.

Los intentos de entrar se limitan a 10 por minuto y dirección IP. En una oficina todos salen con la misma, así que si a primera hora aparece "Demasiados intentos", súbelo con `Limites:SesionPorMinuto`.

También hay límite en el seguimiento público (`Limites:ConsultaPorMinuto`, 60) y en los códigos de recogida (`Limites:CodigoPorMinuto`, 10). Con la web detrás de un proxy, tiene que estar en el mismo equipo que la API y añadir `X-Forwarded-For`; si no, todos cuentan como una sola IP.

En producción (`ASPNETCORE_ENVIRONMENT=Production`) la API no arranca sin `Redsys:CodigoComercio` y `Redsys:Clave`.

Para el FTP con un programa (FileZilla Client): `localhost`, puerto 2121, "Requiere FTP explícito sobre TLS", usuario `FTP_USUARIO` y contraseña `FTP_PASSWORD`.

## 4b. Actualizar una base de datos que ya existe

En una base de datos con el esquema v11 que ya esté en uso, ejecuta en este orden `database/marketplace.sql`, `database/envios.sql`, `database/domiciliacion.sql` y `database/flota_y_servicios.sql` **antes** de arrancar la API: sin ellos, la tienda, las rutas, los puntos y las cuentas de los clientes no cargan. No borran ni cambian datos y se pueden repetir. Después, ejecuta `database/textos.sql` para los textos. Las instalaciones nuevas no lo necesitan.

## 4c. Vincular una empresa colaboradora

Una empresa se registra sola en la web, pero no ve los paquetes que amaSón reparte por ella hasta que la oficina la aprueba en **Ventas > Empresas vendedoras** (permiso de empresas). Quien puede aprobarla recibe un aviso en su campana. Comprueba antes que la cuenta es suya: verá los datos de todos los destinatarios. También se puede hacer con un comando:

```powershell
dotnet run --project backend/AmaSon.Api -- vincular-empresa CIF_DE_LA_EMPRESA
```

## 5. Pruebas

```powershell
cd backend
```

```powershell
$env:AMASON_TEST_BD = "Server=localhost;Port=3306;Database=amason;User=amason_app;Password=TU_PASSWORD"; dotnet test
```

Sin `AMASON_TEST_BD` solo se ejecutan las pruebas que no necesitan la base de datos; las demás aparecen como omitidas. Las pruebas de la base de datos escriben en la caja negra, así que conviene usar la base de datos de Docker con los datos de prueba. Las de los históricos necesitan además `AMASON_TEST_PG` y `AMASON_TEST_BASEX`, con las contraseñas de esos dos servidores; usan una base y una colección propias, que borran al acabar.

## Usuarios de prueba

Todos tienen la contraseña **`Amason2026!`** (solo para desarrollo). Se entra con el correo o con el nombre de usuario.

| Rol | Usuario | Correo | Notas |
|---|---|---|---|
| Director general | `direccion` | rosa@amason.com | Todos los permisos |
| Administrador | `laura` | laura@amason.com | Todos los permisos, lista de confianza |
| Ventas | `carlos` | carlos@amason.com | Puede escribir fuera |
| Compras | `marta` | marta@amason.com | Puede escribir fuera |
| Contable | `javier` | javier@amason.com | |
| Jefa de logística | `elena` | elena@amason.com | Sin permiso para escribir fuera |
| Repartidor | `pedro.reparto` | pedro@amason.com | Ruta 1 de hoy, en curso |
| Repartidor | `luis.reparto` | luis@amason.com | Ruta 2 de hoy, planificada |
| Repartidora | `ana.reparto` | ana@amason.com | De vacaciones |
| Ventas sin permisos | `sergio` | sergio@amason.com | Solo ve el aviso |
| Cliente particular | — | lucia.fernandez@gmail.com | |
| Cliente especial | — | sofia.martin@yahoo.es | Formas de pago especiales |
| Empresa colaboradora | — | pedidos@modasur.es | Cobro acumulado el día 5 |
| Punto colaborador | — | kiosco.sol@gmail.com | Aprobado |
| Punto pendiente | — | bazar.luna@gmail.com | Solicitud pendiente |

## API disponible

| Método | Ruta | Quién |
|---|---|---|
| POST | `/api/auth/login` | Cualquiera |
| POST | `/api/auth/refresh` | Cualquiera con un token de refresco (cada token vale una vez) |
| POST | `/api/auth/salir` | Cualquiera con un token de refresco (deja de valer) |
| POST | `/api/auth/recuperar` | Cualquiera (clientes, empresas y puntos) |
| POST | `/api/auth/restablecer` | Con el enlace del correo |
| GET | `/api/auth/yo` | Con sesión |
| GET | `/api/caja-negra?desde=&hasta=&resultado=&tabla=&pagina=&tamano=` | Permiso `caja_negra` (solo lectura: la base de datos no deja cambiarla) |
| POST | `/api/registro/cliente`, `/api/registro/punto` | Cualquiera |
| GET | `/api/seguimiento/{numero}` | Cualquiera (sin sesión solo se ve la ciudad) |
| GET | `/api/seguimiento/mios` | Con sesión |
| GET | `/api/publico/puntos`, `/api/publico/mas-vendidos`, `/api/publico/contacto` | Cualquiera |
| GET | `/api/reclamaciones?buscar=`, `/api/reclamaciones/{id}/documento` | Permiso `reclamaciones` (leer) |
| POST | `/api/reclamaciones` | Permiso `reclamaciones` (editar): la guarda unida al cliente y genera su documento |
| GET | `/api/reclamaciones/clientes?buscar=`, `/api/reclamaciones/clientes/{id}/referencias`, `/api/reclamaciones/departamentos` | Permiso `reclamaciones` (editar) |
| GET | `/api/logistica/mapa?fecha=` | Permiso `rutas` (leer): rutas del día (hoy, también las atrasadas), entregas hechas, puntos de recogida y almacén |
| POST | `/api/logistica/rutas/{id}/iniciar` | Permiso `rutas` (editar) |
| GET | `/api/logistica/envios`, `/api/logistica/envios/{numero}` | Permiso `paquetes` (leer): los envíos por fase y lo que toca hacer con cada uno |
| POST, PUT | `/api/logistica/envios/{id}/confirmar`, `.../recogida`, `.../cancelar` | Permiso `paquetes` (editar; cancelar: total) |
| POST | `/api/logistica/envios/{id}/escanear`, `.../entregar`, `.../incidencia`, `/api/logistica/rutas`, `/api/logistica/rutas/{id}/cargar`, `.../salir`, `.../terminar` | Permiso `rutas` (editar) |
| GET, POST, PUT | `/api/logistica/repartidores`, `.../{id}`, `.../{id}/activo`, `.../{id}/avisos` | Permiso `repartidores` (altas y bajas: total) |
| GET, POST, PUT, PATCH, DELETE | `/api/admin/marketplace` y lo que cuelga de ella | Permisos `empresas`, `productos` y `pedidos` ([docs/api-marketplace.md](docs/api-marketplace.md)) |
| GET | `/api/logistica/planificacion?fecha=` | Permiso `rutas` (leer): rutas, sin ruta, repartidores y vehículos |
| POST | `/api/logistica/rutas/proponer?fecha=&criterio=optimizar\|equilibrar`, `/api/logistica/rutas/{id}/revisar`, `.../optimizar`, `.../paradas`, `.../paradas/quitar`, `.../paradas/mover` | Permiso `rutas` (editar) |
| PUT, DELETE | `/api/logistica/rutas/{id}` | Permiso `rutas` (cambiar: editar; borrar: total), solo rutas planificadas |
| POST | `/api/logistica/vehiculos/{id}/taller`, `.../taller/salida` | Permiso `vehiculos` (editar) |
| PUT | `/api/logistica/repartidores/{id}/disponibilidad` | Permiso `repartidores` (editar) |
| GET | `/api/logistica/pruebas-entrega?numero=`, `/api/logistica/paquetes/{id}/firma` | Permiso `paquetes` (leer); queda en la caja negra |
| GET | `/api/reparto/hoy` | Permiso `reparto` (leer): su ruta de hoy y avisos de cancelados |
| POST | `/api/reparto/rutas/{id}/empezar`, `.../terminar`, `/api/reparto/escanear`, `/api/reparto/paquetes/{id}/entregar`, `.../incidencia`, `/api/reparto/devoluciones/{id}/recoger`, `/api/reparto/avisos/{id}/leido` | Permiso `reparto` (editar), solo su ruta de hoy |
| GET, POST | `/api/solicitudes/mias`, `/api/solicitudes` | Con sesión, solo las suyas |
| POST | `/api/tienda/pedidos/{id}/devolucion` | Cliente con sesión: devolver un paquete que ya recibió, con recogida en casa (día y franja) o llevándolo a un punto |
| GET | `/api/tienda/pedidos/{id}/devolucion/{numero}/etiqueta` | Cliente con sesión: la etiqueta de su devolución en PDF |
| GET | `/api/logistica/devoluciones`, `.../{id}/reembolso` | Permiso `rutas` (lista: leer; importe: total) |
| POST | `/api/logistica/devoluciones/{id}/verificar` | Permiso `rutas` (total): da por bueno lo devuelto y lo reembolsa |
| POST | `/api/punto/reembolsos` | Puntos aprobados: entregar en efectivo el dinero de una devolución, con el código del cliente |
| GET | `/api/punto` | Puntos de recogida aprobados: paquetes en espera, devoluciones y comisiones de su punto |
| POST | `/api/punto/entregar`, `/api/punto/devoluciones` | Puntos aprobados, solo paquetes de su punto (entrega con código, DNI y firma) |
| GET | `/api/empresa/facturas` | Empresas colaboradoras: sus facturas y el próximo cobro acumulado |
| GET, PUT | `/api/avisos` (+ `/sin-leer`, `/{id}/leida`, `/leidas`) | Clientes y empresas: sus avisos (envíos, stock de sus productos y solicitud para vender) |
| GET, POST | `/api/tienda/envios/opciones`, `/api/tienda/envios` | Clientes: tarifas y contratar un envío, con recogida a domicilio si se quiere |
| GET, POST | `/api/vendedor/solicitud` | Cuentas de empresa: pedir vender en la tienda y ver cómo va |
| GET, POST, PUT | `/api/vendedor/productos` (+ `/{id}`, `/{id}/activo`, `/{id}/fotos`) | Empresas aprobadas para vender: sus productos y sus fotos |
| GET | `/api/vendedor/pedidos` | Empresas aprobadas para vender: los pedidos de sus productos con el estado del envío |
| GET | `/api/tienda/fotos/{nombre}` | Cualquiera: fotos de los productos |
| GET, POST | `/api/admin/vendedores` (+ `/{id}/aprobar`, `/{id}/rechazar`) | Permiso `empresas` (aprobar y rechazar: editar) |
| GET | `/api/logistica/puntos?estado=` | Permiso `puntos` (leer) |
| POST | `/api/logistica/puntos/{id}/aprobar`, `.../rechazar` | Permiso `puntos` (editar) |
| GET | `/api/logistica/mapa/posiciones` | Última posición y desvío de las rutas en curso. Permiso `rutas` de lectura |
| GET, POST | `/api/logistica/simulador` | Permiso `rutas` (leer para ver, editar para encender o parar) |
| POST | `/api/logistica/simulador/rutas/{id}/desvio`, `.../reiniciar` | Permiso `rutas` (editar) |
| GET | `/api/correo/estado`, `/api/correo/carpetas/{carpeta}`, `/api/correo/mensajes/{id}`, `/api/correo/pendientes/{id}`, `/api/correo/adjuntos/{id}` | Permiso `correo` (leer), solo su buzón |
| POST | `/api/correo/mensajes/{id}/no-leido` | Permiso `correo` (leer): solo lo que uno ha recibido |
| GET, POST | `/api/correo/contactos/solicitudes` | Permiso `correo` (POST: editar y `correo_externo`): pedir un contacto con motivo y ver los propios |
| POST | `/api/lista-confianza/retenidos/{id}/descartar` | Permiso `lista_confianza` (editar) |
| GET | `/api/correo/mensajes/{id}/hilo` | Permiso `correo` (leer): la conversación entera, solo los correos en los que participa |
| PUT | `/api/correo/mensajes/{id}/carpeta` | Permiso `correo` (leer) |
| POST | `/api/correo/revisar` | Permiso `correo` (leer): trae el correo nuevo por IMAP |
| GET, POST | `/api/correo/destinatarios?q=`, `/api/correo/destinatarios/comprobar` | Permiso `correo` (editar) |
| POST | `/api/correo/enviar` | Permiso `correo` (editar); fuera de la empresa solo a la lista de confianza. Con `respuestaA` queda en el hilo de ese correo |
| POST, PUT, DELETE | `/api/correo/borradores`, `/api/correo/borradores/{id}`, `.../enviar`, `.../adjuntos` | Permiso `correo` (editar) |
| GET | `/api/lista-confianza?estado=` | Permiso `lista_confianza` (leer) |
| POST, PUT | `/api/lista-confianza`, `/api/lista-confianza/{id}/estado` | Permiso `lista_confianza` (editar) |
| GET | `/api/tienda/categorias`, `/api/tienda/productos?q=&categoria=&precioMin=&precioMax=&soloDisponibles=&orden=&pagina=`, `/api/tienda/productos/{id}` | Cualquiera (solo productos de amaSón) |
| PUT | `/api/tienda/productos/{id}/resena` | Clientes que han recibido el producto |
| POST | `/api/tienda/carrito/calcular` | Cualquiera: precios e importes del carrito sin sesión |
| GET, PUT, DELETE | `/api/tienda/carrito`, `/api/tienda/carrito/{idProducto}` | Clientes, solo su carrito |
| POST | `/api/tienda/carrito/fusionar` | Clientes: suma el carrito del navegador al iniciar sesión |
| GET | `/api/tienda/compra` | Clientes: formas de pago (las especiales solo si están autorizadas) y direcciones |
| GET, POST | `/api/tienda/pedidos`, `/api/tienda/pedidos/{id}` | Clientes, solo sus pedidos |
| POST | `/api/tienda/pedidos/{id}/pagar`, `.../cancelar` | Clientes, solo sus pedidos (cancelar: pendientes, y los envíos hasta que el repartidor los recoge; lo pagado con tarjeta se devuelve) |
| POST | `/api/tienda/redsys/respuesta`, `/api/tienda/redsys/notificacion` | REDSYS (solo vale con la firma buena) |
| GET | `/api/admin/panel`, `/api/admin/buscar?q=`, `/api/admin/alertas?sinLeer=&todas=&pagina=` | Oficina: cada cifra según los permisos (todas las alertas, con el permiso de alertas) |
| PUT | `/api/admin/alertas/{id}/leida` | Oficina: sus alertas y las de su departamento |
| GET, POST | `/api/admin/pedidos`, `/api/admin/pedidos/{id}` | Permiso de pedidos (crear: editar; pedidos por teléfono) |
| POST | `/api/admin/pedidos/{id}/confirmar`, `.../cancelar`, `.../enlace-pago`, `.../albaran` | Pedidos (editar); enlace: pagos; albarán: albaranes |
| GET, POST | `/api/admin/albaranes`, `/api/admin/albaranes/{id}`, `.../factura` | Albaranes (factura: facturas, editar) |
| GET, POST | `/api/admin/facturas`, `/api/admin/facturas/{id}`, `.../anular` (total), `.../pagos` (pagos) | Facturas |
| POST, GET | `/api/admin/facturas/manual`, `/api/admin/facturas/clientes` (editar), `/api/admin/facturas/{id}/pdf` | Factura escrita a mano y descarga en PDF |
| GET, POST | `/api/admin/pagos`, `/api/admin/pagos/{id}/cobrado` | Pagos |
| GET, POST, PUT | `/api/admin/clientes`, `/empresas`, `/proveedores`, `/productos` (+ `/{id}`, `/{id}/activo`) | Su permiso (cambiar: editar) |
| PUT | `/api/admin/clientes/{id}/formas-pago`, POST `/api/admin/productos/{id}/stock` | Clientes / productos (editar) |
| GET, POST, PUT, DELETE | `/api/admin/categorias` | Permiso de productos |
| GET, POST, PUT | `/api/admin/compras`, `/api/admin/compras/{id}`, `.../estado` | Permiso de proveedores |
| GET | `/api/documentos?departamento=&buscar=&eliminados=`, `/api/documentos/{id}/fichero?version=`, `.../versiones`, `.../accesos` | Permiso `documentos` (leer), solo los de su departamento (Dirección o `total`: todos); abrir uno queda en la caja negra |
| POST | `/api/documentos` (formulario con el fichero), `/api/documentos/{id}/version` | Permiso `documentos` (editar) |
| PUT | `/api/documentos/{id}/eliminado` | Permiso `documentos` (total) |
| GET, POST | `/api/informes`, `/api/informes/{id}`, `/api/informes/{id}/csv` | Permiso `informes` (generar: editar) |
| GET, POST | `/api/bandeja-solicitudes?etiqueta=&estado=`, `.../{id}/en-curso`, `.../{id}/responder` | Permiso `solicitudes` (responder: editar) |
| GET, POST, PUT | `/api/empleados?buscar=`, `/api/empleados/roles`, `/api/empleados/{id}`, `.../permisos`, `.../permisos/plantilla`, `.../desbloquear`, `.../password` | Permiso `empleados` (cambiar: editar); nadie cambia su propia cuenta |
| PUT | `/api/empleados/{id}/activo` | Permiso `empleados` (total) |
| GET, PUT | `/api/ajustes`, `/api/ajustes/{clave}`, `/api/ajustes/tarifas/{id}` | Permiso `ajustes` (cambiar: editar) |
| GET | `/api/textos?idioma=es`, `/api/textos/idiomas` | Público (textos de las pantallas) |
| PUT | `/api/textos/mi-idioma` | Con sesión (guarda el idioma del usuario) |

## Simulador de furgonetas

En el área de empleado, quien tiene el permiso `rutas` (por ejemplo, `elena`) entra en **Mapa de logística** y pulsa **Poner en marcha el simulador**. Solo se mueven las rutas de hoy en curso sin posiciones reales. **Simular un desvío** detiene el avance por el recorrido, separa la furgoneta hasta superar el umbral y vuelve automáticamente al punto de salida. La maniobra es geométrica y puede cruzar calles o edificios.

La API guarda dos muestras por segundo con el simulador de fondo habilitado. El panel visible consulta las posiciones cada 500 ms para rutas en curso, con GPS real o simulado, sin solapar peticiones. En `configuracion`, `simulador_intervalo_seg` regula la frecuencia de recálculo de las horas estimadas. Se conservan la velocidad, la aceleración y el umbral de desvío. Usar solo datos de prueba.

Los datos de prueba tienen las rutas del 11/12/2026: para verlas moverse otro día, cambia la fecha de la ruta 1 a hoy.

## Aplicación de logística

Logística tiene su propia aplicación, con su entrada y su menú: pedidos y envíos, rutas, mapa, devoluciones, repartidores, furgonetas y puntos de recogida. Se entra una vez y se lleva un envío de principio a fin sin cambiar de cuenta. Comparte la API y la base de datos con la web, así que los pedidos aparecen al momento.

`iniciar-logistica.bat` (doble clic) la abre en `http://localhost:4400`, y con la IP de este PC desde la red. Si la API no está en marcha en el puerto 5065, la arranca. **Trabaja con los datos de verdad.** Hacen falta los permisos `rutas` y `paquetes`; con `repartidores`, `vehiculos` y `puntos` salen también esas altas.

Para publicarla: `npx ng build logistica` deja los ficheros en `frontend/dist/logistica`.

### Practicar sin tocar los datos

`iniciar-simulacion.bat` abre la aplicación de logística (`http://localhost:4301`, por ejemplo con `elena`) y una web para clientes (`http://localhost:4300/enviar`) sobre una copia de la base local, `amason_simulacion`, que se hace la primera vez. Necesita el MySQL de docker en marcha y las dependencias de la web instaladas. No lee los datos `BD_` del `.env` ni manda correos. `iniciar-simulacion.bat --limpiar` borra la copia y la vuelve a hacer.

## Recibos a las empresas

1. En **Ajustes**, rellena `sepa_iban` (la cuenta de amaSón) y `sepa_identificador` (el identificador de acreedor, que da el banco).
2. La empresa, con cobro acumulado, autoriza su cuenta en **Facturas y solicitudes** y carga envíos a su cuenta.
3. Antes del día de cobro, en **Contabilidad > Pagos**, elige la fecha y pulsa **Preparar recibos**. Se descarga el fichero: súbelo a la web del banco.
4. Si el banco devuelve un recibo, pulsa **Recibo devuelto** en ese pago.

## Rutas del día y reparto

1. Entra con `elena` en **Rutas del día** y pulsa **Proponer rutas**: reparte lo que no tiene ruta (paquetes 8 y 11 y dos devoluciones) entre Pedro y Luis. Las direcciones se buscan en OpenRouteService, como en la app (clave `ORS_CLAVE` en el `.env`), y si no hay clave o no la encuentra, en Nominatim (OpenStreetMap), así que hace falta conexión.
2. Revisa cada ruta (**Dar por revisada**). Se puede cambiar el repartidor o el vehículo, quitar o añadir paradas, llevar vehículos al taller y cambiar la disponibilidad de los repartidores.
3. Entra con `pedro.reparto` (mejor en el móvil) en **Reparto**: escanea el QR de cada paquete al cargarlo (o escribe su número), empieza la ruta, entrega con el código de 4 cifras, el DNI y la firma, y termina la ruta.
4. Con `elena`, **Pruebas de entrega** muestra el DNI, la hora, la firma, las entregas fallidas con su foto y el historial de un paquete.
5. Si no se puede entregar, el repartidor pulsa **No se ha podido entregar** y puede adjuntar una foto. A Logística le llega un correo con el enlace.
6. Con `elena`, **Devoluciones** enseña lo que ha vuelto al almacén: al verificarlo se reembolsa a la tarjeta o queda en efectivo para recogerlo en un punto.

**Flota** (`elena`): altas, cambios y bajas de las bases y de los vehículos de cada una (furgonetas y monovolúmenes).

La cámara para leer el QR usa `BarcodeDetector` (Chrome en Android) y necesita HTTPS o `localhost`; si no está, se escribe el número.

## Empresas y puntos colaboradores

- **Punto de recogida** (`estanco.plaza@gmail.com`): en **Mi cuenta**, **Abrir mi punto de recogida**. Entrega los paquetes que esperan (QR o número, código de 4 cifras, DNI y firma), recibe devoluciones de paquetes ya entregados, imprime sus etiquetas con QR y ve sus comisiones (un % de la tarifa por cada entrega y devolución). El paquete 7 llega a este punto cuando Pedro lo escanea en su ruta.
- **Empresa** (`pedidos@modasur.es`): en **Mi cuenta**, **Facturas y solicitudes**: lo pendiente, el día del próximo cobro acumulado, las facturas y los mensajes a la oficina. El seguimiento de sus envíos, sin código de recogida, ya estaba en **Mi cuenta**.
- **Altas de puntos** (`elena`): en **Altas de puntos de recogida** se aprueba (con su comisión) o se rechaza cada solicitud. Al aprobar, la cuenta se activa y la base de datos propone el correo del punto para la lista de confianza. También se crean y se borran puntos (no si tienen pedidos) y se llevan sus servicios, con un código que empieza en 1 en cada punto.
- **Enviar un paquete** (clientes): puede salir de un punto, entregarse en un punto o las dos cosas.

## Oficina: documentos, informes, solicitudes, trabajadores y ajustes

- **Documentos** (`laura` ve todos; `elena`, solo los de Logística): subir, descargar, cambiar el nombre, recuperar versiones anteriores, registro de accesos y eliminar o recuperar. Solo quien subió un archivo, o administración, puede renombrarlo, moverlo o eliminarlo. Se comparte con un departamento o con una persona. Si subes un fichero con el nombre de uno que ya está en la carpeta, se propone guardarlo como versión nueva.
- **Informes** (`javier`): historial de pedidos o de ventas entre dos fechas. Se guardan en `informe` y se descargan en CSV (separado por `;`, para Excel en español).
- **Solicitudes** (`laura`, `elena`): las de repartidores, puntos y empresas, por tipo y estado. Al responder, al que la escribió le llega un aviso.
- **Caja negra** (`laura`): todas las acciones con su resultado, filtradas por fecha, resultado, usuario, acción o tabla (`documento` para ver quién ha abierto qué). El resultado se exporta a CSV.
- **Trabajadores** (`laura`): alta rápida con una contraseña provisional (se le da en persona y tendrá que cambiarla al entrar), estado de la cuenta, desbloqueo y permisos con su nivel. La plantilla del rol (`rol_permiso`) solo se copia si se pide. En **Roles** se crean roles propios con sus permisos; los de la aplicación no se borran.
- **Ajustes** (`laura`): los valores de `configuracion` y las tarifas de envío.

## Criterios de aceptación

| Criterio | Estado |
|---|---|
| `docker compose up` carga el esquema y los datos de prueba | Sí, con MySQL. El correo entre trabajadores va por Mailpit y el de fuera, por Gmail (ver [decisiones](docs/decisiones.md)) |
| El backend y el frontend arrancan siguiendo este README | Sí |
| Cada rol solo ve y hace lo que permiten sus permisos, comprobado en la API | Sí, con pruebas de acceso por HTTP |
| Seguimiento sin sesión, viendo solo la ciudad | Sí |
| Pedido completo: compra, pago en sandbox, confirmación, albarán, ruta, entrega con código, DNI y firma, factura | Sí (el pago necesita las claves de prueba de REDSYS en los secretos) |
| Cancelar un pedido en reparto (aviso al repartidor) y devolución con pago y reembolso | Sí |
| Webmail: envía y recibe, rechaza destinatarios no permitidos, retiene y entrega al aprobar | Sí, con el buzón de Gmail en lugar de Mailpit |
| El simulador mueve las furgonetas y salta la alerta de desvío | Sí |
| La caja negra registra las acciones y no se puede modificar | Sí (triggers de la base de datos y pantalla de solo lectura) |
| Los informes se guardan y se exportan a CSV | Sí |
| Todas las pantallas cumplen el apartado 4 en ordenador y en móvil | Sí, salvo los textos de la pantalla de reclamaciones, que aún están en el código y no en `textos.sql` |
| Componentes de acceso a datos y servicios en red | Ver [componentes y servicios](docs/componentes-y-servicios.md) |
| Pruebas de permisos, envío de correo, facturación y entrega | Sí (`dotnet test`) |
| Sin secretos, CLAUDE.md ni rastro de autoría de una IA | En los ficheros, sí. Algunos commits antiguos de otras ramas llevan una línea de coautoría que habría que quitar reescribiendo el historial |
