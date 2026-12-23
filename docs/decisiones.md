# Decisiones

Decisiones tomadas durante el desarrollo y datos que faltan en la base de datos. El esquema (`amason_esquema_v10.sql`) no se modifica.

## Aprobadas

1. **.NET 10 en lugar de .NET 8.** El equipo de desarrollo tiene instalado el runtime de ASP.NET Core 10 (LTS). La arquitectura es la misma.
2. **Refresh token y recuperación de contraseña sin tabla.** Se usan tokens firmados con caducidad corta. El refresh token lleva un sello derivado del `password_hash`: si cambia la contraseña, deja de valer. El enlace de recuperación hace lo mismo y caduca a los 30 minutos.
3. **Coordenadas del destino.** `paquete` no tiene latitud ni longitud. Al proponer las rutas se geocodifica la dirección con Nominatim (OpenStreetMap) y el recorrido se guarda como línea entre paradas en `ruta.recorrido_previsto`.
4. **Enlaces de pago.** Se crea un `pago` en estado `pendiente` con su `referencia_redsys`; el enlace lleva a la pasarela REDSYS para ese pago.
5. **Códigos de permiso.** El esquema solo trae `correo_externo` y `lista_confianza`. El resto se cargan como datos en `database/datos_prueba.sql` (ver la tabla de permisos más abajo).
6. **Correo interno recibido por IMAP.** Un `mensaje` entrante exige un contacto externo, y un empleado no puede serlo. El correo entre empleados ya se guarda como saliente con sus destinatarios, así que el servicio IMAP lo salta por `message_id` o porque el remitente es un empleado.

7. **Correo real, sin Mailpit.** El correo se envía por SMTP (`smtp.gmail.com:587`) y se recibe por IMAP (`imap.gmail.com:993`) con la contraseña de aplicación de cada cuenta de Gmail. Los correos de la aplicación (recuperar contraseña) salen de la cuenta del sistema, configurada en `Correo:CuentaSistema` (por defecto, `amason.empresa@gmail.com`).
8. **Paquete esperando en un punto y paquete recogido.** Resuelto en el esquema v9 con el estado `en_punto_recogida` (antes de `entregado`).
9. **EF Core 9 sobre .NET 10.** Pomelo (el proveedor de MySQL) solo tiene versión estable para EF Core 9, que funciona sobre .NET 10.
10. **Capas.** Api → Aplicación → Infraestructura → Dominio. El dominio tiene las entidades generadas desde la base de datos; Infraestructura, el `DbContext`, el correo y el cifrado; Aplicación, los casos de uso.

## Menores

- **Carrito sin sesión.** `carrito.id_cliente` es obligatorio, así que sin sesión el carrito vive en el navegador (`localStorage`) y se pasa a la base de datos al iniciar sesión.
- **Contraseñas de la aplicación.** Se guardan con el hasher de ASP.NET Identity (PBKDF2).
- **Contraseñas de aplicación de Gmail.** Se cifran con ASP.NET Data Protection; las claves se guardan fuera del repositorio.
- **Caja negra.** Cada petición que modifica datos (POST, PUT, PATCH, DELETE) y cada acceso a un documento se guarda en `registro_actividad` con su resultado.
- **Recuperar contraseña.** Solo clientes, empresas y puntos. Los trabajadores no leen su Gmail fuera de la aplicación, así que su contraseña la cambia el administrador.
- **Inicio de sesión.** El mismo mensaje si el usuario no existe, la contraseña es incorrecta o la cuenta está desactivada. Máximo 10 intentos por minuto y dirección IP en login y recuperación (`Limites:SesionPorMinuto`; las pruebas lo suben). Tras `intentos_login_maximos` contraseñas mal seguidas, la cuenta se bloquea `minutos_bloqueo_login` minutos (429 con la hora a la que se puede volver a probar), aunque luego se escriba la buena.
- **Permisos.** Se comprueban en cada petición contra `usuario_permiso`; un usuario desactivado pierde todos sus permisos al momento, aunque su token no haya caducado.
- **Errores.** Todas las respuestas de error tienen el mismo formato (`ProblemDetails`, con el mensaje para el usuario en `title`).
- **Rol "empresa colaboradora".** Es un usuario con rol `empresa` cuyo `cliente` está enlazado desde `empresa.id_cliente`.
- **Seguimiento.** Sin sesión solo se ve la ciudad. El cliente del pedido o el que hizo el envío ve la ubicación exacta (la furgoneta si va en reparto) y el código de recogida. La empresa colaboradora ve sus envíos con ubicación exacta, pero sin el código, que es solo del destinatario. Los trabajadores con el permiso `paquetes` ven la ubicación sin el código.
- **Contable sin el permiso `paquetes`.** La plantilla de contabilidad no lo incluye en los datos de prueba: contabilidad no necesita saber dónde está un paquete.
- **Sesión en Angular.** Los tokens se guardan en `localStorage` y el de acceso se renueva solo al caducar. Si más adelante se quiere más protección frente a XSS, el de refresco puede pasar a una cookie `httpOnly`.
- **Fuente y mapas.** Red Hat Display se sirve desde la propia aplicación (`@fontsource`), sin pedirla a Google. Los mapas usan las teselas públicas de OpenStreetMap.
- **Contacto.** La página muestra los datos de `configuracion` (`email_contacto`, `telefono_contacto`, `direccion_empresa`), sin formulario: el correo se hace en la fase del webmail.
- **Un solo inicio de sesión.** No hay un acceso aparte para empleados: todos entran por la misma pantalla y la aplicación los lleva a su área según el rol que devuelve la API. El perfil muestra el tipo de cuenta, el rol y el departamento.
- **Sin "Enviar un paquete".** Al principio los clientes no enviaban paquetes desde la web. Cambió con PB-74: ver "Envíos de particulares y recogida a domicilio".

## Fase 3: simulador y mapa de logística

- **Simulador.** Un servicio en segundo plano de la API mueve cada pocos segundos las furgonetas de las rutas de hoy en curso por su recorrido previsto y guarda cada posición con `simulada = TRUE`. Se pone en marcha o se para desde el mapa de logística (clave `simulador_activo`). Velocidad, intervalo y aceleración están en `configuracion`, así que se cambian sin tocar código.
- **Mismo camino que un dispositivo real.** Las posiciones simuladas pasan por el mismo servicio que usarán los móviles de los repartidores: aviso de desvío y hora estimada funcionan igual con datos reales.
- **Desvío.** Se mide la distancia de la furgoneta a su `recorrido_previsto` (línea recta entre paradas). Si pasa de `desvio_max_km` (2 km por defecto: "un par de calles o km no es problema"), se crea una alerta `desvio_ruta` para el departamento de `departamento_alertas_reparto` (Logística), como pide la v9; la ven todos sus miembros. Se avisa una vez por desvío; si vuelve a la ruta y se sale otra vez, se vuelve a avisar.
- **Hora estimada.** Con cada posición se recalcula `paquete.hora_estimada` de los paquetes en reparto: km que faltan hasta su parada a `velocidad_media_kmh`, más `minutos_por_parada` por cada entrega anterior. La parada de un paquete es el punto `orden_ruta` del recorrido. El cliente la ve en el seguimiento, con o sin sesión (no revela la ubicación).
- **Iniciar ruta.** Logística puede dar salida a una ruta planificada de hoy si su vehículo está disponible y el repartidor no está de baja ni de vacaciones. Cambiar los paquetes a "en reparto" y entregarlos es de la fase de reparto.
- **Tiempo real.** El mapa pide las posiciones cada 5 segundos. Es suficiente para esta escala y evita añadir SignalR.
- **El mapa, como el de la app móvil.** Un color por ruta; las finalizadas, en tonos claros y línea discontinua. Al elegir una ruta (en su tarjeta o en el mapa) se acerca a ella y las demás se apagan. Las entregas hechas, las paradas y los puntos de recogida enseñan sus datos en un globo al tocarlos. Las furgonetas solo salen si el día es hoy y hoy han enviado su posición. Los dibujos y colores están en `frontend/src/app/ui/mapa-iconos.ts`.
- **Rutas atrasadas.** El mapa de un día enseña solo las rutas de ese día; el de hoy, también las de días anteriores que tienen algo por entregar o recoger.

## Fase 4: correo de la empresa

- **Cada trabajador, su buzón.** La API solo devuelve los correos en los que el usuario es remitente o destinatario. Entre trabajadores el correo no sale de la base de datos; a fuera se envía por SMTP de Gmail con la cuenta del trabajador.
- **Etiquetas de destinatario.** Pertenece (trabajador activo con cuenta de correo activa), En la lista (dirección de fuera aprobada en la lista de confianza; hace falta el permiso `correo_externo`) y No pertenece (no se puede enviar). Las decide la API; Angular solo las muestra.
- **Direcciones parecidas.** Si una dirección de fuera se parece a la de un trabajador (por ejemplo `rn` por `m`, `0` por `o`, o una o dos letras cambiadas en el mismo dominio), se avisa al leer el correo, al escribirle y en la lista de confianza.
- **Correo de remitentes no aprobados.** Se queda retenido en "Pendientes" de quien lo recibió, sin poder responder. Al aprobar la dirección pasa a su Entrada; al rechazarla se descarta, también lo que envíe después. Una dirección aprobada no se puede pasar a rechazada: se revoca.
- **Confirmar antes de enviar fuera.** Siempre que algún destinatario es de fuera. El aviso es más fuerte si lleva adjuntos, mezcla gente de dentro y de fuera o es una respuesta a todos.
- **Si Gmail falla.** No se pierde nada: el correo queda en Borradores y se avisa al usuario.
- **Adjuntos.** Hasta 10 MB por fichero y 20 MB por correo. Se guardan en disco fuera del repositorio y se descargan siempre como fichero (`application/octet-stream`), nunca se abren en el navegador.
- **Correo de fuera como texto.** Se guarda el texto del correo (si solo trae HTML, se le quitan las etiquetas) y se muestra con interpolación.
- **Revisión del correo.** Cada `minutos_revision_imap` minutos, y a mano con "Revisar correo nuevo". La primera vez de una cuenta se leen los correos de los dos últimos días.
- **Sin aviso al salir de un correo a medias.** Si se sale de "Escribir" sin guardar, se pierde lo escrito. Se puede añadir más adelante.

## Base de datos v9

- **Carga del esquema.** El esquema no lleva `SET NAMES` y el cliente de MySQL del contenedor lo leía como latin1, rompiendo las tildes de los datos que inserta (configuración, permisos). Docker lo carga ahora con `database/01_esquema.sh`, que usa `--default-character-set=utf8mb4`. El esquema no se toca.
- **Paquetes en los datos de prueba.** Desde la v9 un paquete nace "en preparación" y su estado solo cambia con eventos de seguimiento. Los datos de prueba lo hacen así: insertan el paquete y después, en orden, sus eventos.
- **Punto de recogida.** El paquete pasa por "en el punto de recogida" antes de "entregado". El seguimiento lo muestra como una fase más, solo en los envíos a un punto.
- **Tokens.** Cada token de refresco y de recuperación se guarda en `token_usuario` como hash SHA-256, nunca el token. El de refresco sirve una sola vez (se cambia por uno nuevo), deja de valer al cerrar sesión y al cambiar la contraseña. El de recuperación se marca como usado.
- **Privacidad.** Al registrarse hay que marcar la casilla de la política de privacidad; se guarda la fecha en `usuario.fecha_aceptacion_privacidad`. Falta el texto de la política: la casilla lo describe en una frase.
- **Adjuntos.** `adjunto.tipo_mime` se rellena por la extensión del fichero, al adjuntar y al recibir.

## Base de datos v10

- **Errores de los triggers.** Desde la v10 los triggers devuelven una clave (`error.stock.insuficiente`) y no una frase. La API la cambia por su texto con `fn_texto`, en el idioma del usuario (`usuario.id_idioma`) o, si no tiene, en el de por defecto (español). Si la clave no tiene texto, se muestra un mensaje general y no la clave.
- **Avisos.** Las alertas que crea la API (desvío de ruta) siguen guardando el texto en `mensaje`; `clave_texto` y `parametros` se quedan vacíos porque ese texto aún no tiene clave en la tabla `texto`.
- **Textos de las pantallas (aprobado: "desde la BD ya").** Todas las pantallas usan claves (`registro.titulo`) cuyos textos en español e inglés están en `texto` y `texto_traduccion`. Se cargan con `database/textos.sql`, aparte del esquema y de los datos de prueba (Docker lo ejecuta en tercer lugar), con una fila de `pantalla` por pantalla. La web los pide todos de una vez (`GET /api/textos?idioma=`) antes de arrancar; si falta una clave se ve la clave, para encontrarla.
- **Idioma.** Selector ES/EN en la cabecera. Se guarda en el navegador y, con sesión, en `usuario.id_idioma`; al entrar, manda el idioma guardado en la cuenta si tiene uno. Cambiar de idioma recarga la página (fechas, moneda y textos se rehacen solos).
- **Formatos de fecha** también son textos (`formato.dia_hora`…), porque el orden cambia entre idiomas. Los títulos de las pestañas son claves de texto que traduce una `TitleStrategy`.
- **Páginas legales.** Privacidad y términos son un texto cada una (`privacidad.contenido`, `terminos.contenido`) en HTML sencillo, que Angular sanea al mostrarlo con `[innerHTML]`. Es contenido de la empresa, no correo de fuera: los correos siguen mostrándose siempre como texto.
- **Pendiente.** Los mensajes propios de la API (los que no vienen de un trigger) siguen en español; los de los triggers sí salen en el idioma del usuario. El manual (`manual_*`) y la edición de textos desde la web (`gestionar_contenidos`) quedan para la fase 9.

## Fase 5: tienda, carrito y pago

- **Catálogo.** Solo productos de la empresa propia, activos y con precio. Los precios se guardan sin IVA y se muestran con IVA (`iva_porcentaje` de cada producto). Con 5 unidades o menos se avisa de que quedan pocas.
- **Reseñas.** Solo valora quien ha recibido el producto en un pedido entregado. Una reseña por cliente y producto: si vuelve a valorar, se cambia la suya. Se muestra el nombre y la inicial del primer apellido.
- **Carrito sin sesión.** Se guarda en el navegador y la API solo lo calcula (precios, stock e importes los pone siempre el servidor). Al iniciar sesión se suma al carrito guardado.
- **Importes.** Envío de `coste_envio_domicilio` o `coste_envio_punto` (sin IVA), con el IVA de `iva_general`. Impuestos = IVA de cada línea + IVA del envío. Lo agotado no suma.
- **Pedido.** Nace `pendiente` con su paquete `en_preparacion`, que guarda la entrega (el pedido no tiene columnas de dirección). La tarifa es la de paquete más pequeña en la que cabe el peso. El stock no se reserva: sale cuando un empleado confirma el pedido (trigger); al pedir se comprueba que hay bastante.
- **Formas de pago.** Tarjeta por REDSYS. Efectivo: al recibirlo, el pago queda pendiente. Plazos: 2, 3 o 6 pagos mensuales con tarjeta, el primero al pedir. Fecha indicada: todo en la fecha elegida (entre mañana y 30 días), como transferencia. Fraccionado: la mitad con tarjeta al pedir y la otra mitad en efectivo al recibirlo. Las tres especiales solo si están en `cliente_forma_pago`.
- **Número de pedido para REDSYS.** `ds_order` lleva la fecha (AAMMDD) y 5 cifras del id de la transacción: 11 caracteres, para que la devolución quepa en la misma columna (única) con una "D" al final.
- **Respuesta de REDSYS.** En local REDSYS no puede avisar a la API, así que vale la vuelta del navegador (`/pedido/resultado`), que también va firmada. Si llega dos veces, la segunda no cambia nada.
- **Cancelar.** El cliente solo cancela pedidos `pendiente`. Lo pagado con tarjeta se devuelve por REDSYS; si REDSYS no lo devuelve, el pedido no se cancela. Los pagos que nunca pasaron por REDSYS se borran; los que fallaron se quedan como fallidos. El paquete se cancela con un evento manual.
- **Devoluciones** (de productos recibidos): ver "Solicitud de devolución del cliente".
- **Pantallas.** `/productos` (filtros en la dirección, para poder compartirla), `/productos/:id`, `/carrito`, `/pedido`, `/pedido/resultado` y `/cuenta/pedidos`. Para tramitar el pedido hay que iniciar sesión con una cuenta de cliente; se vuelve a `/pedido` con el carrito ya sumado. Si REDSYS no está configurado, la tarjeta (y las formas que cobran con tarjeta al pedir) salen desactivadas con un aviso.
- **Productos sin foto.** Se muestra un hueco con la inicial del producto; si la foto no carga, también.
- **Corrección.** `GET /api/tienda/categorias` daba 500: EF no traducía el filtro hecho sobre el record. Se filtra antes de crearlo y hay una prueba.

## Fase 6: administración

- **Albaranes.** Uno por pedido, con todas sus líneas, cuando el pedido está en curso o entregado. Numeración `ALB-AAAA-NNNN`.
- **Facturas.** Del albarán, con el pedido ya entregado. Usa los importes del pedido (base = productos + envío; IVA = impuestos) y añade una línea de envío. Si lo pagado ya cubre el total, nace pagada; si no, vence a los 30 días (cliente `inmediato`) o el próximo día de cobro (`acumulado`). Numeración `FAC-AAAA-NNNN`.
- **Cobros.** Una factura se da por pagada con los pagos del pedido más los registrados en la propia factura. Un pago de oficina no puede superar lo que falta. La tarjeta solo se cobra por REDSYS; en la oficina se marca como cobrado lo que es en efectivo o por transferencia.
- **Anular.** Solo facturas pendientes o vencidas, con el permiso de facturas a nivel total.
- **Enlace de pago.** Correo desde la cuenta de la empresa a `/cuenta/pedidos/:id`. Si el cliente no tiene cuenta, no se puede: su pago se registra a mano.
- **Pedidos por teléfono.** Canal `telefono`, registrados por el empleado; no se cobra nada en el momento. La oficina puede cancelar pedidos pendientes o en curso (el aviso al repartidor es de la fase 7).
- **Stock.** Los productos nuevos empiezan con stock 0. Una entrada suma unidades; un ajuste pone el stock real contado y necesita motivo. Las compras entran en stock al marcarlas recibidas (`COM-AAAA-NNNN`, borrador → enviada → recibida, o cancelada).
- **Permisos.** Las compras van con el permiso de proveedores y las categorías con el de productos. Las alertas que ve cada uno son las suyas y las de su departamento; con el permiso de alertas, todas.
- **Buscador.** Solo busca en lo que deja ver cada permiso. Sin el permiso de paquetes, de un paquete solo se sabe si está entregado o no.
- **Para más adelante.** Reclamaciones y documentos (fase 9), reembolsos de devoluciones y cuentas de empresa (fase 8).
## Unión con la rama remota

- **Dos tiendas.** En la rama había otra tienda (`ServicioTienda`, `/tramitar`). Se queda la de la fase 5 (REDSYS, formas de pago especiales, carrito en la base de datos) y se quita la otra con sus pruebas. Se conservan la cuenta de empresa, `vincular-empresa`, la conexión con los datos `BD_` del `.env` y las reclamaciones.
- **Textos.** Lo que se trae (cuenta de empresa, aviso del registro) pasa a claves de texto. La pantalla de reclamaciones sigue con los textos escritos en el código: se pasará a claves en la fase 9.

## Cuenta de empresa (RF-20)

- **Qué ve.** Los paquetes de su empresa colaboradora, vengan o no de un pedido, además de los de sus compras. Puede buscarlos por número o destinatario y filtrarlos por estado.
- **Vincular la cuenta.** El registro no une la cuenta a la empresa aunque coincida el CIF: es un dato público y daría acceso a los datos de los destinatarios. Lo hace la oficina con `vincular-empresa` (ver README) hasta que haya pantalla de empresas.
- **Cómo se reconoce.** Por `cliente.tipo = 'empresa'`, que es igual en la v9 y en la v11, y no por el rol.

## Reclamaciones (RF-28)

- **Registro.** Solo las que llegan por teléfono o por correo, y siempre con un cliente dado de alta. Se puede indicar el pedido o el paquete, que tiene que ser suyo.
- **Documento.** Al registrarla se genera un fichero de texto con todos sus datos, que se guarda como `documento` de tipo `reclamacion`. Los ficheros van en el disco del servidor de la API (carpeta `documentos`, junto a los adjuntos): si varias API comparten la base de datos, cada una solo puede descargar los suyos.
- **Número.** `REC-año-0001`, seguido dentro de cada año.
- **Permiso.** `reclamaciones`. La v11 no lo trae: se añade con `database/permiso_reclamaciones.sql`.
- **Pendiente.** Cambiar el estado, reasignarlas y resolverlas.

## Base de datos v11

- El proyecto usa `amason_esquema_v11.sql` (Docker, entidades regeneradas). `permiso_reclamaciones.sql` se queda para bases de datos que ya existen; los datos de prueba ya traen ese permiso.
- La v11 trae sus departamentos (Dirección 1, Administración 2, Logística 3, Reparto 4, Compras 5, Contabilidad 6) y roles (Ceo, JefeAdministracion, JefeLogistica, Logistica, Repartidor, PuntoRecogida, Cliente). Los datos de prueba solo añaden el departamento Ventas (7) y los roles Ventas, Compras y Contable (8–10). Las empresas entran con el rol Cliente (`cliente.tipo = 'empresa'`); el rol que ve Angular es el nombre en minúsculas (`cliente`, `puntorecogida`, `repartidor`...).
- Los trabajadores de prueba tienen cuenta `nombre@amason.com`, también los repartidores (el trigger de `empleado` lo exige). Su contraseña de prueba ya está cambiada (`debe_cambiar_password = FALSE`). Obligar a cambiarla al entrar queda para la pantalla de empleados (fase 9).
- Correo: un mensaje es interno (solo cuentas amaSón) o externo (solo contactos de fuera). Si se mezclan, la API no lo envía y Angular lo avisa antes. Lo externo sale por el buzón de empresa con la dirección `+etiqueta` del remitente.
- La contraseña de aplicación del buzón va en `Correo:PasswordApp` (user-secrets o variable de entorno). Se quitan el cifrado de contraseñas por cuenta y el comando `establecer-clave-correo`.
- Al recibir, la etiqueta sale de `Delivered-To`, `Para` o `Copia`. Si el remitente está aprobado pero la etiqueta no es de nadie que pueda recibir correo de fuera, el correo se retiene sin destinatario y administración lo entrega desde la lista de confianza (`sp_entregar_retenido`).
- El bloqueo por intentos fallidos lo hace ya el trigger de `usuario`: la API solo suma el intento y relee el usuario. `uid_validity_imap` todavía no se usa.

## Fase 7: rutas del día y reparto

- **Propuesta.** Se usan los repartidores disponibles sin ausencia ni ruta ese día, y los vehículos libres (hoy, solo los que están en el almacén). Cómo se reparten, en "Asignación automática de pedidos a vehículos" (18/12).
- **Coordenadas.** Las de los puntos de recogida salen de la base de datos; las direcciones de los clientes, de Nominatim (una petición por segundo, como pide su política). Lo que no se encuentra se queda sin ruta y se avisa. Las coordenadas de cada parada se guardan en `ruta.recorrido_previsto` (posición 0 el almacén, posición i la parada i), porque `paquete` no tiene columnas de posición.
- **Revisión.** El repartidor no puede empezar una ruta sin revisar. Cambiar el repartidor, el vehículo o las paradas la deja otra vez sin revisar. Solo se tocan rutas planificadas.
- **Escaneo.** En el almacén, escanear un paquete lo pasa a "enviado" (cargado). Al empezar la ruta, los cargados pasan a "en reparto". Con la ruta en marcha, escanear un paquete de un punto lo deja "en punto de recogida". La entrega en el domicilio no se hace escaneando: pide el código de 4 cifras, el DNI o NIE y la firma.
- **Aviso de llegada al punto.** Al dejar el paquete en el punto, el cliente recibe un correo con la ubicación, el código de recogida y su pedido. Lo manda quien registra la entrega: esta API (`AvisoPuntoRecogida`) o la de la app (`CorreoPunto`). Si el correo falla, la entrega no se deshace.
- **Firma.** PNG de como mucho 300 KB, guardado en la carpeta `firmas` del servidor (junto a los adjuntos). Solo se ve con el permiso de paquetes y cada consulta queda en la caja negra.
- **Terminar.** Lo no entregado se queda en la ruta para que logística lo vea; las devoluciones recogidas pasan a "recibida" y, si el paquete estaba entregado, a "devuelto". El vehículo vuelve a estar disponible y suma los km previstos de la ruta.
- **Incidencias.** "No se ha podido entregar" guarda una `incidencia_paquete` (el trigger avisa a logística). El paquete sigue en la ruta.
- **Solicitudes.** Cualquier usuario con sesión puede escribir a la oficina y ver solo las suyas. El repartidor lo hace desde su pantalla; responderlas queda para la fase 9.
- **Pruebas.** "Pruebas de entrega" se ha entendido como la pantalla de prueba de entrega (DNI, firma, historial), además de las pruebas automáticas de rutas y reparto.

## Fase 8: empresas y puntos colaboradores

- **Comisión.** El punto cobra su `porcentaje_comision` de la tarifa del paquete por cada entrega en el punto y por cada devolución que recibe, como en los datos de prueba (10 % de 4,50 = 0,45). Los puntos propios no cobran. La crea la aplicación, porque ningún trigger lo hace.
- **Devoluciones en el punto.** El punto escanea un paquete ya entregado y escribe el motivo: se crea una devolución pendiente en su punto, sin cobrar nada al cliente allí. No hay plazo para devolver, porque `configuracion` no lo tiene.
- **Etiquetas.** El QR lo dibuja Angular con la librería `qrcode` y lo imprime el navegador; solo sale la etiqueta.
- **Aprobación.** Hace falta el porcentaje (de 0 a 100) salvo en los puntos propios. Si el punto no tiene coordenadas, se buscan en Nominatim para que salga en el mapa. Rechazar solo vale con solicitudes pendientes y sin paquetes de camino al punto; se deja vacío `aprobado_por`.
- **Empresas.** El seguimiento sin código y la lista de paquetes ya estaban hechos (fase 5). El próximo cobro acumulado es el `dia_cobro` de este mes si aún no ha pasado, o el del mes siguiente (el último día si el mes es más corto).
- **Solicitudes.** Repartidor, punto y empresa usan el mismo formulario; la empresa puede además pedir un presupuesto.

## Fase 9: oficina

- **Documentos.** Cada trabajador ve los de su departamento y los que le dé `documento_permiso` (a él o a su departamento). Dirección y quien tiene `documentos` con nivel `total` ven todos. Solo se sube a su departamento. No hay pantalla para dar permisos sueltos: `documento_permiso` no trae datos de prueba. Eliminar es marcarlo (`eliminado`); el fichero y sus versiones se quedan.
- **Versiones.** Una versión nueva cambia `ruta_fichero` y el trigger guarda la anterior en `documento_version`. Se puede descargar cualquier versión.
- **Accesos.** Cada descarga queda en la caja negra con `tabla_afectada = 'documento'`, también los documentos de las reclamaciones. Si el fichero no está en el servidor, queda como error.
- **Informes.** Historial de pedidos: todos los pedidos de esas fechas. Historial de ventas: los no cancelados, con el importe por producto (cantidad por precio). Se guardan con el mismo JSON que los datos de prueba (`{"pedidos":[...]}` y `{"por_producto":{...}}`). Como mucho un año. El CSV va separado por `;` con decimales con coma y BOM, para Excel en español, y los campos que empiezan por `= + - @` llevan un apóstrofo delante para que no se ejecuten como fórmulas.
- **Trabajadores.** El departamento sale del rol. La contraseña provisional la escribe el administrador y no se vuelve a mostrar; al entrar con ella, la API no da la sesión sino un token de cambio (el mismo de recuperar la contraseña), y la nueva no puede ser igual. Desactivar o poner una contraseña provisional cierra sus sesiones. Nadie puede cambiar su propia cuenta ni sus permisos. Guardar permisos sustituye todos los del trabajador.
- **Ajustes.** Cada valor mantiene su tipo (número, entero, sí o no, hora, departamento, correo). `simulador_activo` no se cambia aquí, sino desde el mapa de logística. Las tarifas se editan pero no se crean.
- **Solicitudes.** Se pueden marcar en curso antes de responder. Una respondida ya no cambia.
- **Pendiente.** La pantalla de reclamaciones (hecha en otra rama) tiene sus textos en el código; falta pasarlos a `textos.sql`.

## Facturas manuales y datos del servidor

- **Factura manual.** La factura necesita un albarán de un pedido entregado (triggers), así que detrás se crea un pedido `compra` por teléfono ya `entregado`, sin líneas de producto ni paquete, y su albarán. Sale en pedidos, albaranes e informes como un pedido más. Las líneas son conceptos libres (hasta 30), con su IVA (por defecto `iva_general`). Vence el día de cobro si el cliente es acumulado, o a 30 días.
- **PDF.** Se genera en el servidor con QuestPDF (licencia Community, gratuita para empresas pequeñas y proyectos educativos). Cada descarga queda en la caja negra.
- **Datos del servidor.** `datos_servidor.sql` solo añade y busca por nombre, correo o SKU, porque los ids del servidor no son los nuestros. El servidor no tenía departamento ni rol de Ventas: se crean. Las cuentas que ya había conservan su contraseña. Los datos de conexión van solo en el `.env` privado.
- **MariaDB.** El servidor es MariaDB 11.8; la versión se indica con `BD_VERSION` en el `.env`. `textos.sql` usa `INSERT IGNORE` para no chocar con las pantallas que ya trae el servidor.

## Correo: lo que se trae de la rama api-correo-pruebas

- **Qué es esa rama.** Una API aparte (carpeta `api/`, con SQLite y sus propias tablas). No se une con git: se pasa a nuestra API lo que mejora el correo.
- **Hilos.** Al responder se guarda `id_respuesta_a` y el correo de fuera sale con In-Reply-To y References; lo que llega por IMAP con In-Reply-To se cuelga del correo externo de ese trabajador. La conversación solo enseña los correos en los que participa quien la abre. Si la respuesta cambia de interna a externa (o al revés), va como correo nuevo, porque la base de datos no deja mezclarlas.
- **Remitentes falsos.** Lo que llega por IMAP con un remitente @amason.com se ignora: esas direcciones no existen fuera de la aplicación. Tampoco pueden ser contacto de la lista de confianza, ni el buzón de empresa.
- **Lo que no se trae.** En esa rama, lo que llega de un remitente aún no aprobado se entrega en la bandeja. Aquí no se puede: el trigger `trg_mensaje_entrante_ins` de la v11 solo deja entrar correo de contactos aprobados, y el esquema no se cambia. Se queda como estaba: el trabajador lo ve en Pendientes sin poder responder, y al aprobar el contacto pasa a su bandeja.

## Correo: arreglos del informe de comparación (Pablo, 15/12)

- **Reply-To.** Gmail quita la etiqueta (+juan) del From pero respeta el Reply-To: el correo sale con los dos, y la respuesta vuelve a quien escribió.
- **Contraseñas BCrypt.** La base de datos compartida trae contraseñas en BCrypt. El login las entiende, pero no las pasa al formato de ASP.NET: si otra parte del proyecto las lee, seguiría funcionando. Está pendiente de decidir en equipo; las contraseñas nuevas o cambiadas ya se guardan en el formato de ASP.NET.
- **Puntos sin aprobar.** No entran (403 con un mensaje claro). Solo a los puntos: los clientes se registran con `validado = FALSE` y no hay paso para validarlos, así que no se les aplica.
- **Pedir un contacto.** Un trabajador con `correo_externo` lo pide con motivo (origen `solicitud_empleado`); queda pendiente y administración ve quién lo pidió y por qué. Cada uno ve solo lo que ha pedido.
- **Descartar un retenido.** Administración puede descartar un correo retenido concreto sin rechazar al remitente.
- **No leído y enviados.** Quien recibe un correo lo puede volver a marcar como no leído. Quien lo escribe lo puede archivar o mandar a la papelera (`carpeta_remitente`); salen en Archivados y Papelera, y "Volver a Enviados" los devuelve.
- **Sin hacer.** La regla de recepción nueva (entregar lo de remitentes sin aprobar) necesita cambiar los triggers, y el esquema no se toca sin decidirlo. Tampoco se ha hecho la comprobación de la cuenta en cada petición ni el límite de `/api/correo/revisar` (gravedad baja en el informe).

## Ficheros por FTP (16/12)

- Todos los ficheros pasan por `AlmacenAdjuntos`, así que solo cambia esa clase: sube, descarga y borra por FTP con FluentFTP. La base de datos guarda la misma ruta relativa que antes; no cambia el esquema.
- Siempre FTPS explícito: la contraseña y los ficheros nunca viajan sin cifrar. El servidor de docker (pure-ftpd) solo acepta conexiones cifradas (`--tls=2`).
- El de docker usa un certificado hecho por él mismo, así que la API lo acepta solo si `FTP_CERTIFICADO_PROPIO=true`. Con un servidor real se deja en false.
- Sin servidor FTP configurado (las pruebas automáticas), los ficheros van a una carpeta local, como antes.
- La API descarga el fichero entero en memoria antes de mandarlo; el más grande permitido es de 20 MB (un correo).
- `subir-ficheros-ftp` sube solo adjuntos, documentos y firmas: en la misma carpeta están las claves de cifrado, que no salen del ordenador.

## Solicitud de devolución del cliente (RF-44)

- **El mismo camino, al revés.** Lo entregado en casa lo recoge un repartidor en la misma dirección: el cliente lo pide en Mis pedidos, queda `pendiente` sin punto y entra en las rutas como las demás. Lo recogido en un punto se lleva a cualquier punto; ahí no hay solicitud previa, porque una devolución con punto y pendiente significa que el paquete ya está allí.
- **El mismo QR.** Se usa siempre `paquete.codigo_qr`: lo enseña el cliente, lo escanea el punto y lo escanea el repartidor, que así la marca como recogida.
- **Cambio de idea.** Si pidió la recogida en casa y lo lleva a un punto, la devolución pasa al punto, salvo que ya esté en una ruta.
- **Qué se devuelve.** El paquete entero de una compra ya entregada, una vez. No hay plazo límite, igual que en los puntos.
- **Reembolso.** Ver «Devoluciones: recogida, comprobación y reembolso (19/12)», que también cambia cómo se elige la vuelta.

## Escaparate (PB-67)

- **La ruta del logo es la estantería.** El trazo en S del logo sostiene los productos en la portada, para que la tienda y la paquetería se reconozcan como la misma marca.
- **Ilustraciones.** Los productos sin foto (o con una que no carga) enseñan un dibujo de `frontend/public/ilustraciones`, elegido por las palabras de su nombre (`ilustracion-producto.ts`). Si no hay uno suyo, sale una caja. En cuanto un producto tenga foto en `imagen_url`, se ve la foto.
- **Lima, solo para lo principal.** Seguir un envío en la portada y añadir al carrito en la ficha. En las tarjetas el botón va con borde.
- **Filtro por valoración.** Media mínima de las reseñas; un producto sin reseñas no entra.
- **Parecidos.** Se marcan y se añaden varios de una vez, una unidad de cada uno.

## El QR acompaña al pedido

- **Uno por pedido.** Al hacer el pedido se crea su paquete con un código único que se guarda en `paquete.codigo_qr`. Es el mismo de principio a fin: no se genera otro.
- **Recorrido.** El cliente lo ve en Mis pedidos (recién hecho el pedido sale ya abierto); la oficina imprime la etiqueta desde la ficha del pedido; el repartidor lo escanea al cargar y al dejarlo en un punto; el punto, al entregarlo; y vuelve a servir para la devolución. Cada cambio queda en `evento_seguimiento`.
- **Seguimiento.** `/seguimiento` acepta el número o el QR leído con la cámara. Da lo mismo que el número: sin sesión, solo la ciudad.
- **Qué lleva dentro.** Solo el código, no una dirección web, porque la aplicación móvil lo busca tal cual. Por eso la cámara normal del teléfono no abre el seguimiento: hay que escanearlo desde la web.

## Pasarela de pago simulada (16/12)

- **Cuándo.** Si no hay `Redsys:CodigoComercio` o `Redsys:Clave`, el pago con tarjeta va a `/api/tienda/redsys/simulador` en lugar de a REDSYS. Con las dos claves se usa REDSYS de verdad, sin cambiar nada más.
- **Cómo.** Comprueba la firma del comercio, pide la tarjeta (número correcto, caducidad futura y CVV), registra la respuesta como lo haría el aviso de REDSYS y vuelve a `/pedido/resultado` con la respuesta firmada. Respuestas: `0000` aceptado, `0190` con la tarjeta 4000 0000 0000 0002, `9915` al cancelar. Las devoluciones se dan por hechas (`0900`).
- **Clave.** Se crea al arrancar la API y no se guarda: si la API se reinicia en mitad de un pago, ese pago se repite desde Mis pedidos.
- **Textos.** La página imita la del banco, que no es de amaSón, así que sus textos están en el código y solo en español.

## Archivos como un drive (16/12)

- **Carpetas.** Son carpetas de verdad del FTP: `documentos/d{departamento}/{carpeta}/{fichero}`. No hay tabla de carpetas: la lista sale del FTP y de las rutas de los documentos. Los documentos subidos antes están en la carpeta principal de su departamento.
- **Mover y renombrar.** Al cambiar `ruta_fichero`, el trigger sube la versión del documento. Se aprovecha: la versión nueva lleva en `comentario` el cambio ("Movido a «Facturas»", "Carpeta … renombrada …"), así queda en el historial. Las versiones anteriores se mueven con el documento.
- **Borrar carpeta.** Solo si no queda ningún documento dentro, tampoco eliminados ni versiones antiguas.
- **Quién ve qué.** Hace falta el permiso `documentos`. Cada uno ve su departamento; Dirección y el nivel total ven todos. Lo compartido con `documento_permiso` sale al buscar y en «Solo los compartidos conmigo» (ver «Archivos: guardado automático y permisos»). Crear, mover y renombrar piden editar; eliminar un documento, total.
- **Buscar.** Con texto busca en todas las carpetas de lo que puede ver y dice dónde está cada resultado; sin texto, enseña la carpeta abierta.
- **Ficheros.** Hasta 10 MB y solo PDF, Office/OpenOffice, texto, CSV, imágenes y ZIP. Lo comprueba la API; la web avisa antes.
- **Panel.** Quien tiene el permiso de documentos ve el botón "Abrir los archivos" junto al buscador.

## Alta con rol desde la lista de confianza (16/12)

- Al añadir un correo se puede elegir "solo contacto", "cliente" o un rol de empleado. Como cliente, su cuenta es ese mismo correo; como empleado, se crea su cuenta nombre@amason.com con el rol elegido (el departamento sale del rol) y el contacto queda enlazado a ella.
- Hace falta, además de editar la lista de confianza, el permiso de editar clientes o empleados. Se comprueba en la API.
- La contraseña es provisional y tendrá que cambiarla al entrar. La privacidad la acepta el cliente, no quien le da de alta, así que su fecha queda vacía.
- Todo va en una transacción: si el alta falla, el correo tampoco se añade.

## Validaciones de formularios y archivos (17/12)

- **Dónde.** La API decide siempre. La web repite las mismas reglas (`core/validar.ts`) para avisar antes de enviar: el error sale debajo de su campo, el foco va al primero y, al corregirlo, el aviso se quita. En los formularios con `ngModel` lo hace la directiva `campoError`; en los reactivos, `app-campo`.
- **Ficheros que se suben.** Además del tamaño y la extensión, se comprueba que el contenido sea lo que dice la extensión (`Ficheros.cs`): un programa renombrado a `.pdf` o un `.docx` roto no entran. Los correos admiten cualquier tipo menos programas. Lo que llega por correo de fuera no se rechaza, porque se perdería; siempre se abre como descarga.
- **Rutas.** `AlmacenAdjuntos` rechaza cualquier ruta con `..` o `\`, aunque quien llama ya limpia los nombres.
- **Factura en PDF.** No se genera si falta el CIF de la empresa propia, el NIF del cliente o las líneas, o si la base, el IVA y el total no cuadran. El mensaje dice qué hay que arreglar.
- **Informes.** No se guardan vacíos ni con días por llegar: el informe se queda como estaba al generarlo y estaría incompleto.
- **Reglas comunes.** Teléfono de 9 a 15 cifras, código postal de una provincia que existe (01 a 52) y DNI o NIE con su letra. Del CIF solo se mira la forma: casi todos los de los datos de prueba tienen mal el carácter de control, y exigirlo impediría guardar esas fichas.

## Marketplace: empresas que venden en la tienda (PB-64, PB-65, PB-66 y PB-71) (17/12)

- **Alta.** La pide una cuenta de empresa en Mi cuenta > Vender en amaSón. La oficina (permiso `empresas`, editar) la aprueba o la rechaza con un motivo; rechazada, se puede corregir y volver a enviar. Se guarda en `vendedor`.
- **Solo las aprobadas.** Lo comprueban la API y la base de datos: el trigger no deja poner precio a un producto de una empresa sin aprobar. Para que una deje de vender se da de baja en Empresas: sus productos salen de la tienda y pierde el panel.
- **Al aprobar** se une la cuenta con su empresa colaboradora, o se da de alta. Si ya repartíamos paquetes con ese CIF, la pantalla avisa: la cuenta verá todos sus envíos.
- **Productos.** Nombre, fotos, precio sin IVA, IVA, stock, peso y en qué almacén está. Retirar es dar de baja, no borrar. Al editar el stock se aplica la diferencia con lo que el vendedor veía, para no pisar lo vendido entretanto. Las fotos van al FTP (`productos/`) y las sirve `/api/tienda/fotos/{nombre}`.
- **Origen del envío.** `producto.origen_envio` dice si está en un almacén de amaSón o en el del vendedor. Al hacer el pedido sale un paquete con todo lo que está en amaSón y otro por cada vendedor que envía desde el suyo, con su dirección en `paquete.direccion_origen`. Se copia en el paquete: cambiar después el producto no cambia los pedidos hechos. El cliente paga un solo envío.
- **Rutas.** Un paquete que está en el almacén de un vendedor añade una parada de recogida (`paquete.orden_recogida`) siempre antes de su entrega. El repartidor la completa escaneando el QR, que el vendedor imprime desde sus pedidos. Se quita con su paquete.
- **Pedidos del vendedor.** Ve qué se ha vendido, el importe y el estado del envío, sin los datos del comprador. De lo que sale de su almacén, el seguimiento sí muestra el destino, como el de cualquier empresa colaboradora.
- **Qué falta.** No hay liquidación: el cliente paga a amaSón y no se calcula lo que se debe a cada vendedor ni una comisión por venta.

## Envíos de particulares y recogida a domicilio (PB-74 y PB-75) (17/12)

- **Qué es.** Un pedido de tipo `envio` con su paquete. En Enviar un paquete se elige carta, regalo u otro, el tamaño (las tarifas de `tarifa`, con su peso máximo), quién lo envía y quién lo recibe. Pueden usarlo todos los clientes, también las empresas.
- **Precio y pago.** La tarifa más la recogida, si la hay, más el IVA general. Solo con tarjeta, por REDSYS. Sin las claves del comercio se usa la pasarela simulada, como en la tienda.
- **Cuándo se pone en marcha.** Al pagarlo pasa solo a "en curso": no hay stock que revisar. Hasta entonces no aparece en las rutas. Al volver del pago se enseña el número de seguimiento.
- **Recogida.** Se elige un día, de mañana a dentro de 14 días, y una franja: por la mañana (9 a 14) o por la tarde (15 a 20). Es la misma parada de recogida que la de los vendedores. Sale en "Sin ruta" desde su día, no antes. En la ruta, las recogidas de la mañana van lo primero y las de la tarde, al final; la hora de las entregas cuenta la espera.
- **Si no se pudo recoger**, al terminar la ruta vuelve a quedar sin ruta para pasar otro día.
- **Sin recogida**, el cliente lo lleva al almacén. Logística ve "Lo trae el cliente": si no ha llegado al cargar, queda sin escanear y la ruta sale sin él.
- **Cuánto cuesta la recogida.** Lo dice el ajuste `coste_recogida`, que empieza en 0 porque el precio está por decidir.
- **Cancelar.** Sin pagar, lo cancela el cliente. Ya pagado, lo cancela la oficina y se le devuelve el dinero.

## Facturas guardadas en Archivos (17/12)

- Desde la ficha de una factura, o al crear una factura manual, se guarda su PDF en Archivos, en el departamento y la carpeta que se elijan. Hace falta ver facturas y editar documentos; lo comprueba la API.
- Si ya hay un documento con ese nombre en esa carpeta, se guarda como versión nueva en vez de duplicarlo.
- Desde el 18/12 se guardan solas: ver «Archivos: guardado automático y permisos».

## Fluidez de archivos y correo (17/12)

- El FTP es remoto y cifrado: abrir una conexión (TLS y login) tardaba unos 3 s, y cada operación abría una nueva. Ahora se reutilizan hasta 4 conexiones abiertas (se comprueban con un NOOP antes de usarlas) y la API deja una abierta al arrancar.
- La lista de carpetas se guarda en memoria 1 minuto y se actualiza al crear o borrar desde la aplicación. Lo que se cambie desde FileZilla tarda hasta ese minuto en verse.
- Medido contra el servidor: crear una carpeta pasa de 5,7 s a 0,2 s, listar de 3 s a 0,2 s y subir un archivo tarda 0,5 s.
- El correo externo sigue saliendo por Gmail en el momento: así, si Gmail lo rechaza, no sale a nadie y queda en Borradores. Mandarlo en segundo plano rompería esa garantía.
- En la web, cualquier cambio que tarde más de 0,3 s enseña «Guardando…» abajo; si pasa de 8 s, explica que sigue en marcha.

## Textos que nunca salen como clave (17/12)

- La API lleva dentro una copia de `database/textos.sql`. Si una clave no está en la base (se añadió al archivo y aún no se ha cargado), se responde con el texto del archivo. Lo de la base manda siempre: la copia solo rellena huecos y no escribe nada en la base.
- La web guarda en el navegador los últimos textos recibidos. Al abrir los enseña al momento y, si la API tarda o no responde, se sigue viendo con textos.
- Cargar `textos.sql` en la base sigue siendo lo correcto para tenerlos ahí y poder editarlos.

## Alta desde arriba para quien ya está en la lista de confianza (17/12)

- El formulario «Añadir una dirección» acepta también correos que ya están en la lista. Si están pendientes (pidieron contacto), rechazados o revocados, darles de alta los aprueba con el rol elegido y su solicitud deja de estar pendiente.
- Si ya tenían cuenta en amaSón, se aprueban con el rol que tenían y el elegido no se usa; la web lo dice al terminar.
- Si ya están aprobados sin cuenta, se les da el rol. Solo se avisa (409) si ya están aprobados y con su rol.

## Marketplace conectado por API (17/12)

- Los programas de las empresas entran con la cuenta de su empresa y el token de siempre, sin claves de API aparte, así que el esquema no cambia.
- amaSón no llama a las empresas (sin webhooks). Ellas consultan `GET /api/vendedor/novedades` y `GET /api/empresa/novedades` con `desde`, y reciben los pedidos nuevos y los pasos del envío. La guía está en docs/api-empresas.md.
- Al pagarse un pedido, o al crearse si no se paga con tarjeta, logística recibe en su campana un aviso por paquete. Va al departamento de `departamento_alertas_reparto`, con tipo `cambio_estado_paquete`, porque el ENUM de alerta no tiene otro mejor y no se toca el esquema. El aviso dice si hay que recogerlo en el almacén del vendedor.

## Logística con varias empresas cliente (PB-73) y aviso al comprar (PB-72) (18/12)

- **Logística como servicio aparte.** Reparte para varias empresas cliente y amaSón es una más: la tienda es la empresa `propia` y las demás, las `colaboradoras`. Todo se planifica junto, en las mismas rutas; no hay rutas ni almacenes por empresa.
- **Empresas cliente.** En Rutas del día, la pestaña «Empresas cliente» enseña cada empresa con lo que tiene por preparar, en camino, en un punto de recogida, lo entregado en los últimos 30 días y sus incidencias abiertas (`GET /api/logistica/empresas`, permiso `rutas`). Desde ahí se ven sus paquetes en curso (`GET /api/logistica/empresas/{id}/paquetes`, 200 como mucho) o lo suyo que está sin ruta. Las dadas de baja solo salen si aún tienen algo en curso.
- **De quién es cada paquete.** Las paradas y la lista «Sin ruta» dicen de qué empresa es cada paquete, y «Sin ruta» se puede filtrar por empresa.
- **Envíos que contrata una empresa.** Si quien contrata un envío en «Enviar un paquete» es una empresa colaboradora dada de alta, el paquete es de esa empresa y no de amaSón. Así lo ve en sus paquetes, le llega en sus novedades (`/api/empresa/novedades`) y logística sabe para quién trabaja. Los de los particulares siguen siendo de amaSón.
- **Aviso a logística (PB-72).** El aviso de la campana sale al pagarse el pedido o al crearse si no se paga con tarjeta, también en los pedidos por teléfono. Los de teléfono con tarjeta avisan cuando el cliente paga por el enlace. Ahora dice de qué empresa es el paquete y va con clave de texto (`alerta.logistica.preparar` o `alerta.logistica.recoger`) para leerse en el idioma de cada uno. El esquema no cambia.

## Vista 3D de los productos, retirada (18/12)

- Del 17 al 18/12 la ficha tuvo un modelo 3D generado a partir de las fotos. Se quitó porque con fotos planas no se parecía al producto real. Para tenerlo haría falta un modelo hecho a propósito o un escaneo de cada producto.
- Se quedan las fotos por lados, en `imagen_producto` por orden: 1 delante, 2 detrás, 3 arriba y 4 abajo, y las demás del 5 en adelante. Solo es obligatoria la de delante, que es la que sale en la tienda.
- Para leer las fotos se usa SkiaSharp (licencia MIT). ImageSharp 4 pide una clave de licencia para compilar en Release, y la 3.1 tiene vulnerabilidades conocidas al decodificar imágenes, que aquí suben los vendedores.

## Rutas por calles en el mapa de la web (17/12)

- Las líneas de las rutas siguen las calles con OpenRouteService (servidor `api.heigit.org`, el mismo que la app del repartidor). La clave va en el `.env` como `ORS_CLAVE`, nunca en Git.
- Solo cambia el dibujo: `ruta.recorrido_previsto` sigue guardando almacén, paradas y vuelta, y con eso se calculan las horas, los km y los desvíos.
- El trazado se guarda en memoria 12 horas. Si no hay clave o el servicio falla, se dibujan líneas rectas entre paradas y no se vuelve a intentar en 5 minutos, para no gastar el cupo.

## Portada: paralaje y acordeón de categorías (17/12)

- En la franja de arriba, tres cajas de amaSón se mueven a distinta velocidad al bajar. Están de fondo, con poca opacidad, para no competir con el buscador del envío. No salen en móvil ni con «reducir movimiento».
- Las categorías llevan la foto de uno de sus productos (`imagenUrl` en `/api/tienda/categorias`, el primero que tenga foto). En pantallas anchas forman un acordeón: se abre la que se señala con el ratón o el teclado. Los paneles se solapan y solo se mueven con `transform`, así no se recalcula la página en cada fotograma.
- Con más de seis categorías no caben las tiras cerradas, así que se muestran en cuadrícula. En móvil también van en cuadrícula, con el nombre debajo de la foto.
- No se usa ninguna librería: son unas líneas de CSS y un `requestAnimationFrame`.

## Fotos sin fondo (17/12)

- Al subir una foto (JPG, PNG o WebP), el backend quita el fondo y la guarda en PNG con el fondo transparente (como mucho 1600 px de lado). JPG no admite transparencia, por eso se guardan en PNG.
- El fondo se quita sin librerías nuevas: es el color que más se repite en el borde de la foto, y se borra lo que se alcanza desde el borde con ese color. Si menos del 80 % del borde es de ese color (una foto con escena), la API rechaza la foto con un 400 que pide hacerla sobre un fondo liso. Se descartó un modelo de recorte (U²-Net en ONNX) por el tamaño y la dependencia.

## Fotos de estudio (17/12)

- El fondo se sigue desde el borde de vecino en vecino, así que un fondo en degradado o una sombra suave también se quitan. Un hueco grande del color del fondo (dentro de un asa o una diadema) también es fondo; los brillos pequeños siguen siendo producto.
- Se cambiaron por fotos de estudio de Unsplash (licencia libre, mismo nombre de archivo, así que `imagen_url` no cambia) las de agenda, altavoz, auriculares, bolígrafos, ratón y toallas. El resto sigue igual.

## Proveedor en los productos (18/12)

- El «Proveedor» que ve el cliente es la empresa que vende el producto (`producto.id_empresa`): amaSón o una empresa del marketplace. La tabla `proveedor` es otra cosa, a quién compra amaSón, y no sale en la tienda.
- Al pulsarlo se abre `/productos?proveedor=<id>` sin los demás filtros. Las categorías de la izquierda pasan a ser solo las de ese proveedor.

## Registro como empresa o como proveedor (18/12)

- Proveedor es una cuenta de empresa con su solicitud para vender ya enviada; no hay un tipo de cuenta nuevo en la base de datos. La dirección que escribe queda también como la de su almacén. La oficina la aprueba igual que las demás, y una empresa puede pedirlo más tarde en «Vender en amaSón».

## Direcciones con OpenRouteService (18/12)

- La web busca las direcciones en OpenRouteService con la misma clave (`ORS_CLAVE`) y las mismas condiciones que la app del repartidor: mismo código postal, confianza de 0,8 o más y portal exacto o interpolado, o la calle. Solo se envían la calle, el portal y el código postal.
- Si no hay clave, falla o no encuentra la dirección, se pregunta a Nominatim como antes: OpenRouteService no devuelve el código postal de algunos portales y esos paquetes se quedarían sin ruta.
- El dibujo del fondo es de OpenStreetMap en las dos, web y app. OpenRouteService calcula rutas y direcciones, pero no da imágenes del mapa.

## Avisos de empresas por aprobar (18/12)

- Al registrarse una empresa o un proveedor, y al pedir vender después, reciben una alerta todos los trabajadores que pueden aprobarla (permiso `empresas` para editar), no un departamento: ventas y administración tienen ese permiso y una alerta solo va a uno. Igual con las solicitudes de puntos de recogida y el permiso `puntos`. Es de tipo `cambio_datos` porque el ENUM de alerta no tiene otro mejor y no se toca el esquema.
- El panel del día cuenta las empresas por aprobar, así que no se pierden aunque alguien marque la alerta como leída.
- Una empresa que no pide vender también se aprueba en «Empresas vendedoras»: se une a su empresa colaboradora, que antes solo se hacía con `vincular-empresa`. No se puede rechazar, porque no hay dónde guardarlo; si no es de fiar, se da de baja en Empresas.

## Envíos a cuenta de la empresa (18/12)

- Las empresas con cobro acumulado (lo activa la oficina en su ficha, con su día de cobro) pueden contratar envíos sin pagar en el momento. Las demás pagan con tarjeta: si no, cualquiera podría registrarse y enviar sin pagar.
- El pago se guarda como `transferencia` pendiente con la fecha del próximo día de cobro. La empresa puede adelantarlo con tarjeta cuando quiera; si el banco no acepta la tarjeta, sigue pendiente para su día. Vale también para los pedidos con pago en una fecha.
- Llegado el día, lo que no se haya pagado con tarjeta se cobra con un recibo en la cuenta de la empresa (apartado siguiente). Sin cuenta, la oficina lo marca como cobrado en Pagos.

## Recibos a las empresas en su cuenta bancaria (18/12)

- El esquema gana `cliente.iban` y `cliente.fecha_mandato` (aprobado por Ricardo). En las bases que ya existen se añaden con `database/domiciliacion.sql`, antes de arrancar la API nueva.
- La empresa da su IBAN y autoriza el cobro en «Facturas y solicitudes», y lo quita cuando quiera. El IBAN nunca sale entero de la API: solo el país y las cuatro últimas cifras. Va completo únicamente en el fichero para el banco.
- amaSón no habla con el banco. En Pagos, la oficina prepara el fichero de adeudos SEPA (`pain.008.001.02`, esquema CORE) con un recibo por empresa, y lo sube a la banca electrónica. Para quitar ese paso haría falta un contrato con el banco.
- Al preparar el fichero los envíos quedan cobrados: así la empresa no los paga además con tarjeta ni salen en otro fichero. Si el banco devuelve un recibo, o el fichero se pierde, «Recibo devuelto» deja pendientes todos sus envíos y entran en el siguiente.
- No entra un envío cuyo pago con tarjeta se empezó hace menos de una hora.
- Solo van los envíos a cuenta. Las facturas que hace la oficina se siguen cobrando como antes.
- El fichero no se ha validado con un banco: pasa primero uno por su validador.

## Archivos: guardado automático y permisos (18/12)

- **Lo que se genera se guarda solo.** Facturas (PDF), informes (CSV), el fichero de recibos para el banco (XML) y las reclamaciones van a su carpeta sin que nadie haga nada. Los albaranes no, porque no generan fichero.
- **A qué carpeta.** Se elige en Archivos, «Carpetas automáticas», con el permiso total de documentos. Se guarda en `configuracion` (`archivos_factura` = `6|Facturas/2026`); la fila se crea al cambiarla, así que no hay script ni cambios de esquema. Sin elegir, van al departamento que recibe las alertas de facturas (Contabilidad): «Facturas», «Informes» y «Recibos del banco». Las reclamaciones van siempre al departamento que las resuelve, en «Reclamaciones». Si se renombra la carpeta, el destino cambia con ella.
- **Lo guarda la aplicación, no la persona.** Quien hace una factura no necesita entrar en Contabilidad para que su PDF llegue allí. Elegir otra carpeta a mano sí pide poder editar en ella.
- **Si el FTP falla,** la factura, el informe o los recibos no se deshacen. La ficha de la factura dice dónde está su PDF, o que no está y deja guardarlo.
- **Versiones.** Una factura anulada guarda su PDF con «ANULADA» como versión nueva, allí donde esté el documento aunque lo hayan movido. Cada versión se descarga con su número y con la extensión que tenía entonces. Si al mover un documento falla algo a medias, los ficheros vuelven a su sitio.
- **Facturas anteriores.** No se guardan solas las que ya existían; se puede hacer desde su ficha.
- **Adjuntos del correo.** En un correo abierto, cada adjunto se puede guardar en Archivos, en una carpeta que ya existe o en una nueva. Los de remitentes sin aprobar no. Si ya hay otro archivo distinto con ese nombre se guarda como «nombre (2)», y si es el mismo no se repite.
- **Compartir.** El departamento que lleva un documento lo comparte con otro para verlo o también para subir versiones. Quien lo recibe no puede moverlo, eliminarlo ni compartirlo. Antes el nivel no se miraba y con «leer» se podía cambiar o eliminar.
- **Corregido.** Quien no tenía departamento veía los documentos compartidos con cualquier persona concreta.
- No se pueden compartir carpetas enteras: no hay tabla para eso.

## Asignación automática de pedidos a vehículos (18/12)

`PlanificadorReparto` (en `backend/AmaSon.Aplicacion/Logistica`) sustituye al reparto por sectores a partes iguales. No necesita la base de datos, así que se prueba solo (`PlanificadorRepartoTests`).

- **Capacidad, límite estricto.** La carga de una ruta es lo que entrega más lo que recoge: los paquetes (una vez, aunque haya que recogerlos antes) y las devoluciones. Antes las devoluciones no contaban al añadir una parada ni al cambiar de vehículo. Se comprueba igual al proponer, al añadir o pasar una parada, al cambiar el vehículo y en la app cuando da devoluciones a la ruta en curso (lo que no cabe se queda para otra). Se cuenta todo junto, aunque una devolución se recoja cuando ya se ha entregado algo: así no depende del orden y nunca se pasa.
- **Unidades.** Las paradas a menos de 300 m y la recogida de un paquete con su entrega van en el mismo vehículo. Una unidad solo se parte si no cabe en ningún vehículo o si llenaría media jornada en paradas.
- **Criterio.** Logística lo elige al proponer: *Menos vehículos y km* (por defecto) usa los mínimos vehículos con los que todo cabe y ninguna ruta pasa de la jornada (`configuracion.jornada_reparto_horas`, 8 h si no está); los repartidores que sobran quedan libres. *Entre todos los repartidores* usa todos los libres e iguala la duración de las rutas.
- **Cómo.** Barrido por sectores alrededor del almacén con un trabajo parecido, sin pasar de la carga; lo que no cabe va a la ruta con sitio que pasa más cerca; si falta sitio entra antes lo atrasado. Cada ruta se ordena por la parada más cercana y después con 2-opt y or-opt, sin entregar antes de recoger y con lo atrasado primero, las recogidas de mañana después y las de tarde al final. Por último se pasan unidades de una ruta a otra mientras baje el coste: km, horas extra (cada minuto pesa como tres de conducción) y diferencia de duración entre rutas. Con 20 000 pruebas como mucho: 200 paradas tardan menos de un segundo.
- **Alternativas descartadas.** Ahorros de Clarke-Wright (no reparte bien con una flota de capacidades distintas ni equilibra), k-medias (no respeta la capacidad ni las recogidas) y un optimizador externo (OR-Tools o el de OpenRouteService): más dependencias y llamadas fuera para el tamaño de amaSón. Las distancias son en línea recta, como el resto de logística; si se quisiera más precisión, la matriz de distancias por calles de OpenRouteService encaja en `PlanificadorReparto` sin cambiar el resto.
- **Medido** con paradas al azar en Madrid y 6 furgonetas, frente al reparto de antes: con *Menos vehículos y km*, entre un 24 % y un 48 % menos de km y 1 a 4 furgonetas en vez de 6; con *Entre todos*, las mismas 6 con un 11 % menos de km de media (hasta un 20 %; con 30 paradas, a veces igual) y una diferencia de duración entre rutas de 4–13 min en vez de 6–68.
- **Lo que se queda sin ruta** vuelve con su motivo: sin dirección en el mapa, más pesado que cualquier vehículo libre, vehículos llenos o sin repartidores. En *Sin ruta*, lo que no cabe en ningún vehículo se marca antes de proponer.
- **En la pantalla.** Cada ruta enseña su carga con una barra y lo que queda libre, la hora de vuelta prevista y si pasa de la jornada. *Optimizar el orden* reordena una ruta retocada a mano (añadir una parada la pone la última). Una parada se puede pasar a otra ruta; las rutas donde no cabe salen desactivadas, también al añadir desde *Sin ruta*.
- **Corregido.** Un paquete que volvió sin entregar y se quitaba de una ruta planificada desaparecía de *Sin ruta*.

## Archivos: descargar también guarda (19/12)

- Al descargar una factura o un informe queda además en su carpeta de Archivos. Si ya estaba y su fichero sigue ahí, no se crea otra versión. Si el FTP falla, la descarga sale igual y la web lo avisa. «Guardar solo en Archivos» no descarga nada en el dispositivo.
- Las carpetas automáticas de facturas, informes y recibos se crean en el FTP al abrir Archivos en su departamento, aunque estén vacías.
- El orden por defecto es la última modificación: la fecha de la última versión.
- «Ver» abre PDF, imágenes y texto en otra pestaña. HTML y SVG no, porque pueden llevar código.
- **Adjuntos que faltaban.** La base es compartida, pero cada uno tiene su FTP: el adjunto se queda en el FTP de quien recibió el correo. Si no está en el propio, se vuelve a leer de Gmail (hace falta `Correo:PasswordApp`) y se guarda. Sin esa contraseña, se explica.

## Devoluciones: recogida, comprobación y reembolso (19/12)

- **Sin cambios de esquema.** La recogida en casa usa `paquete.fecha_recogida` y `franja_recogida`, como un envío contratado. Sin fecha, el cliente lo lleva a un punto. Lo que recibió en un punto solo se devuelve en un punto. Se devuelve el paquete entero.
- **Rutas.** Entra en las rutas desde el día elegido, con su franja, o cuando un punto ya lo ha recibido.
- **Etiqueta.** PDF A5 con el mismo QR del paquete. El QR se dibuja con ZXing.Net, dependencia nueva.
- **Comprobación.** La hace quien tiene el control total de `rutas`. No hay estado «rechazada» en el esquema: si algo está mal no se confirma y se escribe al cliente.
- **Cuánto.** Con todo el pedido devuelto, todo lo cobrado, envío incluido; con una parte, los productos de ese paquete con IVA. Primero se quita lo que aún se debía, y nunca se devuelve más de lo pagado.
- **Cómo.** Lo pagado con tarjeta, a la tarjeta por REDSYS. El resto (efectivo y también transferencia), en efectivo en un punto: se propone el más cercano y vale cualquiera. El punto pide el código de 4 cifras, porque el número va en la etiqueta.
- **Stock.** Vuelve solo lo que sale del almacén de amaSón. Lo que un vendedor envía desde el suyo lo corrige él.
- **Pendiente.** No hay tabla para devolver al punto el efectivo que adelanta: quién lo pagó queda en la caja negra. No se hace factura rectificativa. El bloqueo contra el doble reembolso vale para una sola API en marcha.

## Archivos para quien viene de Excel (20/12)

- **Mismo nombre, versión nueva.** Si en la carpeta ya hay uno con ese nombre y tipo, se propone guardarlo como versión, también con el «(1)» que pone el navegador. Se puede elegir guardar los dos.
- **Recuperar una versión** la guarda como la más reciente. La que había sigue en el historial.
- **Cambiar el nombre.** Lo hace quien puede editar en el departamento del documento. El PDF de una factura no, porque la ficha lo encuentra por su número.
- **Menos botones.** En cada fila quedan los habituales; el resto está en «Más».
- **Corregido.** La carpeta se filtraba después de coger los 2000 documentos más recientes del departamento, así que los antiguos desaparecían sin aviso. Ahora se filtra antes, y si hay más de 500 se dice.
- **FTP lleno.** Las operaciones esperan su turno en vez de fallar. Ver [componentes y servicios](componentes-y-servicios.md).
- **No se edita en línea.** Los Excel se descargan, se cambian y se vuelven a subir. Dos personas a la vez no se pisan: cada subida es una versión, pero nadie les avisa.

## Históricos en PostgreSQL y BaseX

- **Aparte de MySQL.** Su esquema no cambia. Son opcionales y van en un perfil de docker, para no obligar a nadie a descargarlos.
- **Nunca estorban.** Primero termina la ruta o se preparan los recibos y luego se guarda la copia. Si falla, queda en el registro de la API y no se reintenta: esa ruta o ese fichero falta en el histórico. Los recibos están también en Archivos.
- **PostgreSQL en el puerto 5433**, porque el 5432 suele estar ocupado.
- **Quién lo ve.** Las rutas, quien tiene permiso de rutas; los recibos, quien puede editar pagos. Descargar un fichero queda en la caja negra.
- **Solo la web.** Las rutas que se terminan desde la app móvil (`app-dotnet`) no pasan por esta API y no se guardan.

## Entrar por la IP o desde internet

- **La web dice en qué dirección está abierta** (cabecera `X-Direccion-Web`) y ahí se vuelve después de pagar. Antes se deducía del `Host`, que un túnel o un proxy cambian por `localhost`.
- **Correos.** Llevan `WEB_URL` si está puesta; si no, la dirección de quien hace la acción.
- **Contraseña olvidada.** Se pide sin entrar y para el correo de cualquiera, así que solo se acepta `WEB_URL` o una dirección de este ordenador. Con cualquier otra, alguien recibiría en su web el enlace de otra persona.

## Compras a la vez

- **Número de seguimiento.** Los pedidos y envíos simultáneos se turnan para cogerlo, sin tocar el esquema: cada uno bloquea la fila `dias_entrega` de `configuracion` hasta que termina. Antes, a uno le salía un error.
- **El mismo carrito dos veces** (doble clic o dos ventanas): se crea un solo pedido y al otro intento se le avisa.
- **Albaranes, facturas y compras a proveedores** siguen igual: si dos empleados crean uno en el mismo instante, a uno le sale el aviso y lo repite.

## Flota, puntos, permisos y correo interno (21/12)

- **Cambios en el esquema, aprobados.** `flota_y_servicios.sql` añade la tabla `servicio`, `vehiculo.id_almacen`, el tipo `monovolumen` y `paquete.id_punto_origen`. No cambia datos y se puede repetir.
- **Bases.** Son los almacenes que ya había. No se borra una con vehículos o con rutas, ni se desactiva la única activa.
- **Vehículos.** En las altas solo se admiten furgonetas y monovolúmenes. La moto y el camión que ya había siguen. Uno con rutas o taller no se borra: se da de baja.
- **Servicios de un punto.** La clave es el punto y el código juntos, así que el 1 existe en cada punto.
- **Borrar un punto.** Solo si no tiene pedidos, envíos ni comisiones. Su cuenta queda desactivada, porque la caja negra la nombra.
- **Archivos.** Cada uno es de quien subió la primera versión. Los demás del departamento con permiso de edición suben versiones, pero no lo renombran, mueven ni eliminan. Administración puede con todos.
- **Roles propios.** Se copian al trabajador al darle el rol. Los de la aplicación no se borran, ni los que tiene alguien.
- **Correo interno.** Sale por SMTP y se recoge por POP3 en Mailpit. Si el servidor falla, no se da por entregado y se queda en borradores. Sustituye en parte al punto 7: el correo de fuera sigue por Gmail.
- **Entrega fallida.** La foto se comprueba por su contenido (JPG o PNG, 8 MB). Si el correo a Logística falla, la incidencia y su alerta quedan guardadas igual.
- **Caja negra.** Guarda también los intentos de acceso fallidos con la cuenta usada, nunca la contraseña. El CSV lleva como mucho los 50.000 registros más recientes del filtro.
- **Pendiente.** Adjuntar la foto desde la app móvil: de momento solo se puede en la web.

## Pruebas de todos los departamentos y ataques OWASP (21/12)

- **Pruebas por HTTP de todos los departamentos.** `PermisosHttpTests` recorre todas las rutas de la API con cada perfil (administración, ventas, compras, contabilidad, logística, reparto, cliente, punto y empresa): comprueba que solo son públicas las rutas previstas, que sin sesión nada más se sirve, que nadie entra donde no tiene el permiso y que ninguna consulta acaba en un error interno. Se hizo contra una copia local aislada (`amason_test`), nunca contra la base del centro ni Gmail.
- **415 antes que 403 en las subidas.** En los endpoints de subir fichero (`multipart/form-data`), el framework rechaza el tipo de contenido antes de mirar el permiso, así que una petición vacía da 415. Con un fichero real sí se exige el permiso (da 403). El test lo acepta.
- **Ataques OWASP, resultado.** El control de acceso aguanta: pedidos, documentos, correo, puntos y productos de otro usuario dan 404/403; la inyección SQL no entra (todo parametrizado); los JWT alterados, con alg «none» o el de refresco como acceso se rechazan; el bloqueo por intentos y el límite por IP frenan la fuerza bruta; login y recuperación responden con el mismo mensaje exista o no la cuenta; el CSV de la caja negra ya escapa las fórmulas; las subidas comprueban el contenido real del fichero y las rutas de carpeta no permiten salirse («..»).
- **Corregido (OWASP A05).** Faltaban las cabeceras de seguridad. `CabecerasSeguridad` las añade a todas las respuestas: `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer` y una CSP que solo permite lo que usa la pasarela de pago simulada (su estilo y script en línea y su formulario al mismo origen). `CabecerasSeguridadTests` lo comprueba.
- **Encontrado en los ataques y corregido (22/12).** Cada uno tiene su prueba en `AtaquesTests` o en la web.
  - Un token de renovación usado varias veces a la vez abría varias sesiones. Ahora se gasta en una sola orden y solo entra una. En la web, si otra pestaña se adelanta, se sigue con la sesión que ha guardado ella.
  - El token de acceso lleva el sello de la contraseña y se comprueba en cada petición: al desactivar la cuenta o cambiar la contraseña deja de valer en el momento. Cuesta una consulta más por petición.
  - Seguimiento público, renovar y salir: 60 peticiones por minuto. Códigos de recogida (entregar y reembolsar): 10 por minuto, porque solo tienen 4 cifras. El límite es de cada usuario o, sin sesión, de cada IP.
  - Un acceso fallido y pedir una contraseña nueva tardan siempre 0,6 segundos como poco, y el correo sale aparte: el tiempo ya no dice si la cuenta existe.
  - El nombre de un cliente o de un punto podía meter HTML en los globos del mapa. Ahora se pone como texto.
  - En producción la API no arranca sin las credenciales de REDSYS, para no dar por pagado lo que no se cobra.
- **Lo que se deja así.** El aviso de cuenta bloqueada y el de correo ya registrado sí dicen que la cuenta existe: sin ellos el usuario no sabría qué le pasa.
- **Pendiente (defensa en profundidad, bajo riesgo).** Sin HSTS ni redirección a HTTPS (lo pone el proxy de delante); las páginas de la web tienen que llevar sus propias cabeceras de seguridad en el servidor que las publique (las de `CabecerasSeguridad` son de la API); la respuesta de REDSYS no vuelve a comparar el importe con el pedido (la firma del comercio ya cubre el importe enviado).
- **Compras sin confirmar.** Una compra de la tienda no entra en ninguna ruta hasta que se confirma: antes se podía repartir sin confirmar y sin pagar. Los paquetes sin pedido (los de empresas colaboradoras) entran como siempre, y lo que ya estaba en una ruta no cambia.

## Logística independiente y API del marketplace (23/12)

- **Aplicación propia.** Otra entrada del mismo proyecto Angular (`frontend/src/logistica`), con su acceso y su menú. Comparte API, base de datos y componentes con la web: no se ha tocado el esquema. Las pantallas de logística siguen también en la oficina.
- **Una sola sesión.** Logística confirma, asigna, carga, saca, entrega y termina sin entrar como repartidor. Para entregar se piden igual el código, el DNI y la firma, y en el historial queda la persona que lo hizo.
- **Confirmar pedidos** desde logística va con el permiso de paquetes; cancelar, con el nivel total. Una compra con tarjeta sin pagar no se confirma desde aquí.
- **Repartidores.** Logística los da de alta con el permiso de repartidores (total). Solo ese rol: no puede tocar a otros trabajadores. El teléfono es obligatorio y sale en el mapa.
- **Avisos al repartidor.** Son alertas de tipo `cambio_datos` con la clave `alerta.logistica.mensaje`, porque la tabla no tiene un tipo propio. Salen en la pantalla de reparto de la web, no en la app móvil.
- **Más de una ruta al día.** Quien termina una ruta puede hacer otra el mismo día, y su furgoneta también.
- **Lo que no se cargó** vuelve a quedar sin ruta al terminarla; antes se quedaba enganchado a una ruta cerrada.
- **Marketplace.** `/api/admin/marketplace` hace en nombre de cada empresa lo mismo que ella con su cuenta, con las mismas reglas. Se entra con usuario y contraseña: las claves propias necesitarían una tabla nueva.
