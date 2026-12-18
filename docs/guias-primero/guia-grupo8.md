# Guía para el grupo 8: de `amaSon_revision_76.sql` a la base del servidor

Esta guía dice **qué** tenéis que cambiar en vuestro script para que vuestra base quede igual que la del servidor del instituto, que es la que usa la aplicación. No trae el SQL: lo escribís vosotros.

## Resumen

Vuestro modelo ya está muy cerca del servidor: casi todas las tablas y columnas se llaman igual. Lo que falta es esto:

1. **Dos tablas cambian de nombre:** `oferta` pasa a ser `catalogo` y `ubicacion_almacen` pasa a ser `ubicacion_stock`.
2. **Una tabla nueva:** `vendedor`.
3. **`empresa_vendedora` cambia de clave:** la clave primaria pasa a ser `id_empresa`, sin un id propio.
4. **Algunas columnas cambian de nombre:** sobre todo en el correo (`mensaje`, `mensaje_destinatario`, `mensaje_retenido`) y en el marketplace.
5. **Tamaños y tipos:** el servidor usa campos más cortos (por ejemplo `VARCHAR(150)` para los correos, `VARCHAR(5)` para el código postal, `VARCHAR(9)` para el DNI/CIF y `DECIMAL(10,2)` para los importes). También tiene más valores por defecto y más columnas que admiten nulos.
6. **CHECK:** quitad algunos de los vuestros y añadid los del servidor.
7. **Claves foráneas:** quitad el `ON UPDATE CASCADE` de las 119 claves foráneas que lo llevan (regla 4).
8. **Triggers:** quitad `proteger_mensaje` y `proteger_mensaje_retenido`, porque el servidor no los tiene. En el servidor, lo que no se puede borrar ni modificar es `registro_actividad`.
9. **Toda la lógica:** 14 funciones, 2 procedimientos, 62 triggers, 2 vistas y 1 evento (apartado 3).

Orden de trabajo recomendado:

1. Reglas generales (apartado 0).
2. Renombrar tablas y columnas.
3. Cambiar tipos y CHECK, tabla por tabla (apartado 2).
4. Crear la lógica (apartado 3).
5. Adaptar vuestros `INSERT` de prueba a los nuevos nombres y valores. Los triggers comprueban datos (por ejemplo, un empleado necesita un usuario corporativo `@amason.com`), así que algunos `INSERT` que ahora funcionan van a fallar.
6. Comprobar el resultado (apartado 4).

## 0. Reglas generales (valen para todas las tablas)

Estas reglas se aplican a todo el script. Para no repetirlas, las tablas de abajo **no** las vuelven a mencionar.

1. **Servidor de destino:** MariaDB 11.8, que es el del instituto. Escribid el script para MariaDB, aunque casi todo lo que funciona en MySQL 8 funciona igual.
2. **Juego de caracteres:** la base y las tablas usan `CHARACTER SET utf8mb4 COLLATE utf8mb4_spanish_ci` y el motor `ENGINE=InnoDB`.
3. **Enteros con signo:** en el servidor ninguna columna es `UNSIGNED`. Las claves y los contadores son `INT`, y algunos `BIGINT`, `SMALLINT` o `TINYINT` cuando la tabla lo indica. Quitad todos los `UNSIGNED`. Hay que hacerlo en los dos lados de cada clave foránea a la vez; si no, MariaDB no deja crearla.
4. **Claves foráneas:** todas son `ON DELETE RESTRICT ON UPDATE RESTRICT`, que es lo que pone MariaDB si no escribís nada. No uséis `CASCADE` ni `SET NULL`.
5. **JSON:** donde el servidor tiene `JSON`, escribid `JSON`. En MariaDB es un `LONGTEXT` que lleva un `CHECK (json_valid(...))` automático, así que ese CHECK no lo escribáis vosotros.
6. **Booleanos:** `BOOLEAN` (en MariaDB es `TINYINT(1)`).
7. **Nombres de los CHECK:** usad los del servidor (`chk_...`). Así, cuando un `INSERT` falla, el error dice qué regla se ha roto.
8. **Errores de los triggers:** todos lanzan `SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.xxx.yyy'`. El mensaje no es una frase: es la **clave del texto** que la aplicación traduce. Copiad las claves tal como aparecen en el apartado 3.
9. **Orden de las columnas:** no importa para que la base funcione. Aun así, intentad seguir el orden de la tabla del servidor.

Cómo leer el apartado 2:

- **Renombrar columnas:** la columna ya existe con otro nombre. Cambiadle el nombre y después aplicad lo que diga la tabla **Cambiar columnas**.
- **Cambiar columnas:** la columna «Ahora» es como la tenéis vosotros y la de la derecha es como tiene que quedar: tipo, si admite nulos (`NULL`/`NOT NULL`), valor por defecto y `AUTO_INCREMENT` / `ON UPDATE`.
- En los `ENUM`, la lista del servidor es la buena. Cuidado con los datos de prueba: cualquier `INSERT` que use un valor antiguo dejará de funcionar.

## 1. Tablas que cambian de nombre

| Vuestra tabla | Nombre en el servidor |
|---|---|
| `oferta` | `catalogo` |
| `ubicacion_almacen` | `ubicacion_stock` |

## 2. Cambios tabla por tabla

Las tablas van en orden alfabético con el nombre del servidor. Si una tabla no aparece, ya está igual que en el servidor.

### `adjunto`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `nombre_fichero` | VARCHAR(255) NOT NULL | VARCHAR(150) NOT NULL |
| `ruta_fichero` | VARCHAR(500) NOT NULL | VARCHAR(255) NOT NULL |
| `tipo_mime` | VARCHAR(100) NOT NULL | VARCHAR(100) NULL |

### `albaran`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `numero` | VARCHAR(50) NOT NULL | VARCHAR(20) NOT NULL |

### `alerta`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `clave_texto` | VARCHAR(100) NULL | VARCHAR(150) NULL |
| `mensaje` | TEXT NOT NULL | VARCHAR(255) NOT NULL |

- **Añadir índices:** `(id_usuario, leida)`

### `almacen`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `nombre` | VARCHAR(150) NOT NULL | VARCHAR(100) NOT NULL |
| `codigo_postal` | VARCHAR(15) NOT NULL | VARCHAR(5) NOT NULL |
| `latitud` | DECIMAL(10,8) NULL | DECIMAL(9,6) NULL |
| `longitud` | DECIMAL(11,8) NULL | DECIMAL(9,6) NULL |

### `ausencia_empleado`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `motivo` | TEXT NULL | VARCHAR(255) NULL |

### `catalogo` (ahora `oferta`)

- **Renombrar columnas:** `id_oferta` → `id_catalogo`, `unidades_disponibles` → `stock`, `envio_por` → `gestion_envio`
- **Quitar columnas** (el servidor no las tiene): `fecha_fin`, `fecha_inicio`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `precio` | DECIMAL(12,2) NOT NULL | DECIMAL(10,2) NOT NULL |
| `precio_oferta` | DECIMAL(12,2) NULL | DECIMAL(10,2) NULL |
| `stock` | INT UNSIGNED NOT NULL | INT NOT NULL DEFAULT 0 |
| `gestion_envio` | ENUM('amason','vendedor') NOT NULL | ENUM('amason','vendedor') NOT NULL DEFAULT 'vendedor' |
| `dias_preparacion` | INT UNSIGNED NOT NULL | TINYINT NOT NULL DEFAULT 1 |
| `estado` | ENUM('borrador','publicado','pausado','retirado') NOT NULL | ENUM('borrador','publicado','pausado','retirado') NOT NULL DEFAULT 'borrador' |
| `fecha_publicacion` | DATETIME NOT NULL | DATETIME NULL |

- **Quitar CHECK** `oferta_chk_1`: `((precio > 0) and ((precio_oferta is null) or (precio_oferta > 0)))`
- **Quitar CHECK** `oferta_chk_4`: `((fecha_fin is null) or (fecha_fin >= coalesce(fecha_inicio,fecha_publicacion)))`
- **Quitar CHECK** `oferta_chk_3`: `((fecha_inicio is null) or (fecha_inicio >= fecha_publicacion))`
- **Añadir CHECK** `chk_catalogo_publicado`: `estado <> 'publicado' or fecha_publicacion is not null`
- **Añadir CHECK** `chk_catalogo_oferta`: `precio_oferta is null or precio_oferta > 0 and precio_oferta < precio`
- **Añadir CHECK** `chk_catalogo_precio`: `precio > 0`
- **Añadir CHECK** `chk_catalogo_dias`: `dias_preparacion >= 0`

### `categoria`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `nombre` | VARCHAR(100) NOT NULL | VARCHAR(50) NOT NULL |

### `cliente`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `nif_cif` | VARCHAR(20) NOT NULL | VARCHAR(9) NOT NULL |
| `email` | VARCHAR(255) NOT NULL | VARCHAR(150) NOT NULL |
| `telefono` | VARCHAR(30) NULL | VARCHAR(20) NULL |
| `codigo_postal` | VARCHAR(15) NULL | VARCHAR(5) NULL |

- **Quitar CHECK** `chk_cliente_dia_cobro`: `(dia_cobro between 1 and 31)`
- **Añadir CHECK** `chk_cliente_dia_cobro`: `modalidad_pago = 'inmediato' and dia_cobro is null or modalidad_pago = 'acumulado' and dia_cobro is not null and dia_cobro between 1 and 31`

### `compra`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `numero` | VARCHAR(50) NOT NULL | VARCHAR(20) NOT NULL |
| `fecha` | DATE NOT NULL | DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP |
| `fecha_recepcion` | DATE NULL | DATETIME NULL |
| `subtotal` | DECIMAL(12,2) NOT NULL DEFAULT 0.00 | DECIMAL(10,2) NOT NULL DEFAULT 0.00 |
| `impuestos` | DECIMAL(12,2) NOT NULL DEFAULT 0.00 | DECIMAL(10,2) NOT NULL DEFAULT 0.00 |
| `total` | DECIMAL(12,2) NOT NULL DEFAULT 0.00 | DECIMAL(10,2) NOT NULL DEFAULT 0.00 |

### `configuracion`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `clave` | VARCHAR(100) NOT NULL | VARCHAR(50) NOT NULL |
| `valor` | TEXT NOT NULL | VARCHAR(255) NOT NULL |
| `descripcion` | TEXT NULL | VARCHAR(255) NULL |

### `contacto_externo`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `email` | VARCHAR(255) NOT NULL | VARCHAR(150) NOT NULL |
| `email_base` | VARCHAR(255) NULL (columna generada) | VARCHAR(150) NULL (columna generada) |
| `motivo` | TEXT NULL | VARCHAR(255) NULL |

- **Quitar únicas:** `(email)`
- **Añadir índices:** `(estado)`
- **Añadir CHECK** `chk_contacto_no_amason`: `lcase(trim(email))  not like '%@amason.com'`
- **Añadir CHECK** `chk_contacto_solicitud`: `origen = 'solicitud_empleado' = (solicitado_por is not null)`

### `contenido_historial`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `id_contenido_historial` | INT UNSIGNED NOT NULL AUTO_INCREMENT | BIGINT NOT NULL AUTO_INCREMENT |
| `id_idioma` | INT UNSIGNED NOT NULL | INT NULL |
| `campo` | VARCHAR(150) NOT NULL | VARCHAR(50) NOT NULL |
| `valor_anterior` | TEXT NOT NULL | TEXT NULL |
| `valor_nuevo` | TEXT NOT NULL | TEXT NULL |
| `id_usuario` | INT UNSIGNED NOT NULL | INT NULL |
| `fecha` | DATETIME NOT NULL | DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP |

- **Añadir índices:** `(fecha)`

### `cuenta_correo`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `email` | VARCHAR(255) NOT NULL | VARCHAR(150) NOT NULL |
| `email_base` | VARCHAR(255) NULL (columna generada) | VARCHAR(150) NULL (columna generada) |

- **Quitar únicas:** `(email)`
- **Añadir CHECK** `chk_cuenta_correo_formato`: `email like '_%@_%._%' and email  not like '%+%'`
- **Añadir CHECK** `chk_cuenta_correo_no_amason`: `lcase(trim(email))  not like '%@amason.com'`

### `departamento`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `nombre` | VARCHAR(100) NOT NULL | VARCHAR(50) NOT NULL |
| `descripcion` | TEXT NULL | VARCHAR(255) NULL |

### `devolucion`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `motivo` | TEXT NOT NULL | VARCHAR(255) NULL |
| `importe` | DECIMAL(12,2) NOT NULL DEFAULT 0.00 | DECIMAL(10,2) NULL |
| `importe_reembolso` | DECIMAL(12,2) NOT NULL DEFAULT 0.00 | DECIMAL(10,2) NULL |
| `orden_ruta` | INT UNSIGNED NULL | SMALLINT NULL |

### `direccion`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `codigo_postal` | VARCHAR(15) NOT NULL | VARCHAR(5) NOT NULL |
| `provincia` | VARCHAR(100) NOT NULL | VARCHAR(100) NULL |

### `documento`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `nombre` | VARCHAR(200) NOT NULL | VARCHAR(150) NOT NULL |
| `ruta_fichero` | VARCHAR(500) NOT NULL | VARCHAR(255) NOT NULL |

### `documento_permiso`

- **Quitar únicas:** `(id_documento, id_departamento)`, `(id_documento, id_usuario)`

### `documento_version`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `ruta_fichero` | VARCHAR(500) NOT NULL | VARCHAR(255) NOT NULL |
| `comentario` | TEXT NULL | VARCHAR(255) NULL |

### `empleado`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `puesto` | VARCHAR(100) NOT NULL | VARCHAR(100) NULL |
| `fecha_contratacion` | DATE NOT NULL | DATE NULL |

### `empresa`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `cif` | VARCHAR(20) NOT NULL | VARCHAR(9) NOT NULL |
| `email_contacto` | VARCHAR(255) NOT NULL | VARCHAR(150) NULL |
| `telefono` | VARCHAR(30) NULL | VARCHAR(20) NULL |

### `empresa_vendedora`

En el servidor no tiene identificador propio: su clave primaria es `id_empresa` (una empresa vendedora **es** una empresa). Las tablas que apuntaban a `id_empresa_vendedora` siguen usando ese nombre de columna, pero ahora apuntan a `empresa_vendedora(id_empresa)`.

- **Renombrar columnas:** `logotipo` → `logo_url`
- **Quitar columnas** (el servidor no las tiene): `id_empresa_vendedora`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `logo_url` | VARCHAR(500) NULL | VARCHAR(255) NULL |

- **Clave primaria:** pasa de `(id_empresa_vendedora)` a `(id_empresa)`
- **Quitar únicas:** `(id_empresa)`
- **Quitar CHECK** `chk_emp_vend_comision`: `((porcentaje_comision >= 0) and (porcentaje_comision <= 100))`
- **Añadir CHECK** `chk_vendedora_comision`: `porcentaje_comision between 0 and 100`

### `evento_seguimiento`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `id_evento` | INT UNSIGNED NOT NULL AUTO_INCREMENT | BIGINT NOT NULL AUTO_INCREMENT |
| `latitud` | DECIMAL(10,8) NULL | DECIMAL(9,6) NULL |
| `longitud` | DECIMAL(11,8) NULL | DECIMAL(9,6) NULL |

- **Añadir índices:** `(id_paquete, fecha)`

### `factura`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `numero` | VARCHAR(50) NOT NULL | VARCHAR(20) NOT NULL |
| `base_imponible` | DECIMAL(12,2) NOT NULL | DECIMAL(10,2) NOT NULL |
| `iva` | DECIMAL(12,2) NOT NULL | DECIMAL(10,2) NOT NULL |
| `total` | DECIMAL(12,2) NOT NULL | DECIMAL(10,2) NOT NULL |

### `idioma`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `codigo` | VARCHAR(10) NOT NULL | VARCHAR(5) NOT NULL |
| `nombre` | VARCHAR(100) NOT NULL | VARCHAR(50) NOT NULL |

### `imagen`

- **Renombrar columnas:** `subida_por` → `subido_por`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `ruta_fichero` | VARCHAR(500) NOT NULL | VARCHAR(255) NOT NULL |
| `tamano_bytes` | BIGINT UNSIGNED NOT NULL | BIGINT NULL |

- **Añadir CHECK** `chk_imagen_medidas`: `(ancho_px is null or ancho_px > 0) and (alto_px is null or alto_px > 0)`

### `imagen_producto`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `url` | VARCHAR(500) NOT NULL | VARCHAR(255) NOT NULL |
| `orden` | INT UNSIGNED NOT NULL DEFAULT 1 | SMALLINT NOT NULL DEFAULT 1 |
| `texto_alternativo` | VARCHAR(255) NULL | VARCHAR(150) NULL |

### `imagen_traduccion`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `texto_alternativo` | VARCHAR(255) NULL | VARCHAR(255) NOT NULL |
| `ruta_fichero` | VARCHAR(500) NULL | VARCHAR(255) NULL |

### `incidencia_paquete`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `descripcion` | TEXT NOT NULL | VARCHAR(255) NULL |
| `foto_url` | VARCHAR(500) NULL | VARCHAR(255) NULL |
| `latitud` | DECIMAL(10,8) NULL | DECIMAL(9,6) NULL |
| `longitud` | DECIMAL(11,8) NULL | DECIMAL(9,6) NULL |

### `informe`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `total_ventas` | DECIMAL(14,2) NOT NULL DEFAULT 0.00 | DECIMAL(12,2) NOT NULL DEFAULT 0.00 |
| `contenido` | LONGTEXT NULL | JSON NULL |

- **Añadir CHECK** `chk_informe_fechas`: `fecha_fin >= fecha_inicio`

### `linea_compra`

- **Quitar CHECK** `linea_compra_chk_1`: `(precio_unitario > 0)`
- **Añadir CHECK** `chk_lineacompra_precio`: `precio_unitario >= 0`

### `linea_factura`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `concepto` | VARCHAR(255) NOT NULL | VARCHAR(200) NOT NULL |
| `importe` | DECIMAL(12,2) NOT NULL | DECIMAL(10,2) NOT NULL |

- **Quitar CHECK** `linea_factura_chk_3`: `(iva_porcentaje between 0 and 100)`
- **Quitar CHECK** `linea_factura_chk_2`: `(precio_unitario > 0)`

### `linea_pedido`

- **Quitar CHECK** `linea_pedido_chk_1`: `(precio_unitario > 0)`

### `linea_pedido_marketplace`

- **Renombrar columnas:** `id_oferta` → `id_catalogo`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `precio_unitario` | DECIMAL(12,2) NOT NULL | DECIMAL(10,2) NOT NULL |

- **Quitar CHECK** `linea_pedido_marketplace_chk_2`: `(precio_unitario > 0)`
- **Añadir CHECK** `chk_lineamkt_precio`: `precio_unitario >= 0`

### `mantenimiento_vehiculo`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `motivo` | TEXT NOT NULL | VARCHAR(255) NOT NULL |
| `kilometros` | INT UNSIGNED NOT NULL | INT NULL |
| `coste` | DECIMAL(10,2) NOT NULL DEFAULT 0.00 | DECIMAL(10,2) NULL |

- **Añadir CHECK** `chk_mantenimiento_fechas`: `fecha_salida is null or fecha_salida >= fecha_entrada`

### `manual_seccion`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `codigo` | VARCHAR(150) NOT NULL | VARCHAR(80) NOT NULL |
| `orden` | INT UNSIGNED NOT NULL | SMALLINT NOT NULL DEFAULT 1 |
| `id_pantalla` | INT UNSIGNED NOT NULL | INT NULL |
| `publicada` | BOOLEAN NOT NULL | BOOLEAN NOT NULL DEFAULT 0 |

- **Añadir índices:** `(id_seccion_padre, orden)`

### `manual_seccion_imagen`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `orden` | INT UNSIGNED NOT NULL | SMALLINT NOT NULL DEFAULT 1 |

### `manual_seccion_traduccion`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `titulo` | VARCHAR(150) NOT NULL | VARCHAR(200) NOT NULL |
| `resumen` | TEXT NOT NULL | VARCHAR(255) NULL |
| `contenido` | TEXT NOT NULL | MEDIUMTEXT NOT NULL |
| `revisado` | BOOLEAN NOT NULL | BOOLEAN NOT NULL DEFAULT 0 |
| `modificado_por` | INT UNSIGNED NOT NULL | INT NULL |
| `fecha_modificacion` | DATETIME NOT NULL | DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP |

### `manual_version`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `version` | INT UNSIGNED NOT NULL | VARCHAR(20) NOT NULL |
| `fecha_publicacion` | DATETIME NOT NULL | DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP |
| `ruta_fichero` | VARCHAR(150) NOT NULL | VARCHAR(255) NULL |
| `notas` | TEXT NOT NULL | TEXT NULL |
| `publicado_por` | INT UNSIGNED NOT NULL | INT NULL |

### `mensaje`

- **Renombrar columnas:** `remitente_externo` → `id_contacto_externo`, `responde_a` → `id_respuesta_a`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `asunto` | VARCHAR(255) NOT NULL | VARCHAR(200) NOT NULL |
| `cuerpo` | LONGTEXT NOT NULL | TEXT NULL |

- **Añadir índices:** `(id_remitente, carpeta_remitente)`
- **Añadir CHECK** `chk_mensaje_remitente`: `sentido in ('interno','saliente') and id_remitente is not null and id_contacto_externo is null or sentido = 'entrante' and id_contacto_externo is not null`
- **Añadir CHECK** `chk_mensaje_interno_sin_gmail`: `sentido <> 'interno' or message_id is null`

### `mensaje_destinatario`

- **Renombrar columnas:** `destinatario_interno` → `id_usuario`, `destinatario_externo` → `id_contacto_externo`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `direccion_envio` | VARCHAR(255) NULL | VARCHAR(150) NULL |

### `mensaje_retenido`

- **Renombrar columnas:** `id_mensaje_lib` → `id_mensaje`, `remitente_retenido` → `id_contacto_externo`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `direccion_para` | VARCHAR(255) NOT NULL | VARCHAR(150) NOT NULL |
| `asunto` | VARCHAR(255) NOT NULL | VARCHAR(200) NOT NULL |
| `cuerpo` | LONGTEXT NOT NULL | TEXT NULL |

- **Quitar únicas:** `(id_mensaje)`
- **Añadir índices:** `(estado, id_destinatario)`
- **Añadir CHECK** `chk_retenido_entregado`: `estado = 'entregado' = (id_mensaje is not null)`

### `movimiento_stock`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `id_movimiento_stock` | INT UNSIGNED NOT NULL AUTO_INCREMENT | BIGINT NOT NULL AUTO_INCREMENT |

- **Añadir índices:** `(id_producto, fecha)`
- **Quitar CHECK** `movimiento_stock_chk_1`: `(((tipo = 'entrada') and (cantidad > 0)) or ((tipo = 'salida') and (cantidad < 0)) or ((tipo = 'ajuste') and (cantidad <> 0)))`
- **Añadir CHECK** `chk_movimiento_cantidad`: `cantidad <> 0 and (tipo <> 'entrada' or cantidad > 0) and (tipo <> 'salida' or cantidad < 0)`

### `notificacion_email`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `email_destino` | VARCHAR(255) NOT NULL | VARCHAR(150) NOT NULL |
| `clave_texto` | VARCHAR(100) NULL | VARCHAR(150) NULL |
| `asunto` | VARCHAR(255) NOT NULL | VARCHAR(200) NOT NULL |
| `cuerpo` | LONGTEXT NOT NULL | TEXT NOT NULL |
| `error` | TEXT NULL | VARCHAR(255) NULL |

- **Añadir índices:** `(estado)`

### `pago`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `importe` | DECIMAL(12,2) NOT NULL | DECIMAL(10,2) NOT NULL |
| `referencia_redsys` | VARCHAR(100) NULL | VARCHAR(50) NULL |

### `pantalla`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `codigo` | VARCHAR(100) NOT NULL | VARCHAR(60) NOT NULL |
| `nombre` | VARCHAR(150) NOT NULL | VARCHAR(100) NOT NULL |
| `ruta` | VARCHAR(255) NOT NULL | VARCHAR(150) NULL |
| `descripcion` | TEXT NULL | VARCHAR(255) NULL |
| `orden` | INT UNSIGNED NOT NULL DEFAULT 0 | SMALLINT NOT NULL DEFAULT 0 |

### `paquete`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `numero_seguimiento` | VARCHAR(100) NOT NULL | VARCHAR(20) NOT NULL |
| `codigo_qr` | VARCHAR(255) NULL | VARCHAR(64) NOT NULL DEFAULT UUID() |
| `codigo_recogida` | VARCHAR(50) NULL | CHAR(4) NOT NULL |
| `orden_ruta` | INT UNSIGNED NULL | SMALLINT NULL |
| `dni_destinatario` | VARCHAR(20) NULL | VARCHAR(9) NULL |
| `cp_destino` | VARCHAR(15) NOT NULL | VARCHAR(5) NOT NULL |
| `telefono_destino` | VARCHAR(30) NULL | VARCHAR(20) NULL |
| `email_destinatario` | VARCHAR(255) NULL | VARCHAR(150) NULL |
| `peso_kg` | DECIMAL(8,3) NOT NULL | DECIMAL(6,2) NOT NULL |
| `fecha_estimada` | DATE NULL | DATETIME NULL |
| `dni_receptor` | VARCHAR(20) NULL | VARCHAR(9) NULL |
| `firma_url` | VARCHAR(500) NULL | VARCHAR(255) NULL |
| `cp_origen` | CHAR(5) NULL | VARCHAR(5) NULL |
| `orden_recogida` | INT UNSIGNED NULL | SMALLINT NULL |

- **Quitar CHECK** `paquete_chk_1`: `((orden_recogida is null) or (orden_recogida > 0))`
- **Añadir CHECK** `chk_paquete_codigo`: `codigo_recogida regexp '^[0-9]{4}$'`
- **Añadir CHECK** `chk_paquete_punto_real`: `entregado_en is null or entregado_en = 'domicilio' or id_punto is not null`
- **Añadir CHECK** `chk_paquete_punto_previsto`: `tipo_entrega = 'domicilio' or id_punto is not null`
- **Añadir CHECK** `chk_paquete_entregado`: `estado <> 'entregado' or entregado_en is not null`

### `pedido`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `subtotal` | DECIMAL(12,2) NOT NULL DEFAULT 0.00 | DECIMAL(10,2) NOT NULL DEFAULT 0.00 |
| `impuestos` | DECIMAL(12,2) NOT NULL DEFAULT 0.00 | DECIMAL(10,2) NOT NULL DEFAULT 0.00 |
| `total` | DECIMAL(12,2) NOT NULL DEFAULT 0.00 | DECIMAL(10,2) NOT NULL DEFAULT 0.00 |

### `pedido_marketplace`

- **Renombrar columnas:** `comision_pagada` → `liquidado`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `fecha` | DATETIME NOT NULL | DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP |
| `estado` | ENUM('pendiente','en_curso','entregado','cancelado') NOT NULL | ENUM('pendiente','aceptado','en_preparacion','enviado','entregado','cancelado','devuelto') NOT NULL DEFAULT 'pendiente' |
| `forma_pago` | ENUM('tarjeta','efectivo','plazos','fecha_indicada','fraccionado') NOT NULL | ENUM('tarjeta','efectivo') NOT NULL |
| `subtotal` | DECIMAL(12,2) NOT NULL | DECIMAL(10,2) NOT NULL DEFAULT 0.00 |
| `coste_envio` | DECIMAL(12,2) NOT NULL | DECIMAL(10,2) NOT NULL DEFAULT 0.00 |
| `impuestos` | DECIMAL(12,2) NOT NULL | DECIMAL(10,2) NOT NULL DEFAULT 0.00 |
| `total` | DECIMAL(12,2) NOT NULL | DECIMAL(10,2) NOT NULL DEFAULT 0.00 |
| `porcentaje_comision` | DECIMAL(12,2) NOT NULL | DECIMAL(5,2) NOT NULL |
| `importe_comision` | DECIMAL(12,2) NOT NULL | DECIMAL(10,2) NOT NULL DEFAULT 0.00 |
| `liquidado` | BOOLEAN NOT NULL | BOOLEAN NOT NULL DEFAULT 0 |

- **Añadir índices:** `(id_empresa_vendedora, estado)`
- **Añadir CHECK** `chk_pedidomkt_total`: `total = subtotal + coste_envio + impuestos`
- **Añadir CHECK** `chk_pedidomkt_importes`: `subtotal >= 0 and coste_envio >= 0 and impuestos >= 0 and importe_comision >= 0`

### `permiso`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `codigo` | VARCHAR(100) NOT NULL | VARCHAR(50) NOT NULL |
| `modulo` | VARCHAR(100) NOT NULL | VARCHAR(50) NOT NULL |
| `descripcion` | TEXT NULL | VARCHAR(255) NULL |

### `posicion_vehiculo`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `latitud` | DECIMAL(10,8) NOT NULL | DECIMAL(9,6) NOT NULL |
| `longitud` | DECIMAL(11,8) NOT NULL | DECIMAL(9,6) NOT NULL |

- **Añadir índices:** `(id_vehiculo, fecha_hora)`

### `producto`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `sku` | VARCHAR(100) NOT NULL | VARCHAR(50) NOT NULL |
| `nombre` | VARCHAR(200) NOT NULL | VARCHAR(150) NOT NULL |
| `imagen_url` | VARCHAR(500) NULL | VARCHAR(255) NULL |
| `stock_minimo` | INT UNSIGNED NOT NULL DEFAULT 0 | INT NULL |
| `peso_kg` | DECIMAL(8,3) NOT NULL DEFAULT 0.000 | DECIMAL(6,2) NOT NULL |
| `alto_cm` | DECIMAL(8,2) NULL | DECIMAL(6,2) NULL |
| `ancho_cm` | DECIMAL(8,2) NULL | DECIMAL(6,2) NULL |
| `largo_cm` | DECIMAL(8,2) NULL | DECIMAL(6,2) NULL |

- **Quitar CHECK** `chk_producto_precio`: `((precio is null) or (precio > 0))`
- **Quitar CHECK** `producto_chk_1`: `(stock_minimo >= 0)`
- **Añadir CHECK** `chk_producto_precio`: `precio is null or precio >= 0`

### `proveedor`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `cif` | VARCHAR(20) NOT NULL | VARCHAR(9) NOT NULL |
| `email` | VARCHAR(255) NULL | VARCHAR(150) NULL |
| `telefono` | VARCHAR(30) NULL | VARCHAR(20) NULL |

### `punto_colaborador`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `cif` | VARCHAR(20) NOT NULL | VARCHAR(9) NOT NULL |
| `codigo_postal` | VARCHAR(15) NOT NULL | VARCHAR(5) NOT NULL |
| `latitud` | DECIMAL(10,8) NULL | DECIMAL(9,6) NULL |
| `longitud` | DECIMAL(11,8) NULL | DECIMAL(9,6) NULL |
| `telefono` | VARCHAR(30) NOT NULL | VARCHAR(20) NULL |
| `horario` | VARCHAR(255) NULL | VARCHAR(100) NULL |
| `porcentaje_comision` | DECIMAL(5,2) NOT NULL DEFAULT 0.00 | DECIMAL(5,2) NULL |

- **Quitar CHECK** `punto_colaborador_chk_1`: `(porcentaje_comision between 0 and 100)`
- **Añadir CHECK** `chk_punto_comision`: `porcentaje_comision is null or porcentaje_comision between 0 and 100`

### `reclamacion`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `numero` | VARCHAR(50) NOT NULL | VARCHAR(20) NOT NULL |
| `fecha_limite` | DATETIME NULL | DATE NULL |
| `importe_compensacion` | DECIMAL(12,2) NULL | DECIMAL(10,2) NULL |

- **Añadir índices:** `(estado, prioridad)`, `(id_departamento, estado)`
- **Quitar CHECK** `reclamacion_chk_1`: `((fecha_limite is null) or (fecha_limite >= fecha))`
- **Quitar CHECK** `reclamacion_chk_2`: `((fecha_resolucion is null) or (fecha_resolucion >= fecha))`
- **Añadir CHECK** `chk_reclamacion_cerrada`: `estado not in ('resuelta','rechazada') or resolucion is not null and fecha_resolucion is not null`
- **Añadir CHECK** `chk_reclamacion_resuelta`: `estado <> 'resuelta' or tipo_resolucion is not null`
- **Añadir CHECK** `chk_reclamacion_compensacion`: `importe_compensacion is null or importe_compensacion >= 0`

### `reclamacion_seguimiento`

- **Renombrar columnas:** `reasignado_a` → `asignado_a`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `comentario` | TEXT NOT NULL | TEXT NULL |

- **Añadir índices:** `(id_reclamacion, fecha)`

### `registro_actividad`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `id_registro` | INT UNSIGNED NOT NULL AUTO_INCREMENT | BIGINT NOT NULL AUTO_INCREMENT |
| `accion` | VARCHAR(100) NOT NULL | VARCHAR(50) NOT NULL |
| `tabla_afectada` | VARCHAR(100) NULL | VARCHAR(50) NULL |
| `id_afectado` | VARCHAR(100) NULL | BIGINT NULL |

- **Añadir índices:** `(fecha)`

### `rol`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `nombre` | VARCHAR(100) NOT NULL | VARCHAR(50) NOT NULL |
| `descripcion` | TEXT NULL | VARCHAR(255) NULL |

### `ruta`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `distancia_km` | DECIMAL(8,2) NULL | DECIMAL(7,2) NULL |
| `recorrido_previsto` | TEXT NULL | JSON NULL |

- **Añadir índices:** `(fecha)`

### `solicitud`

- **Añadir índices:** `(etiqueta, estado)`

### `tarifa`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `peso_max_kg` | DECIMAL(8,3) NOT NULL | DECIMAL(6,2) NOT NULL |

- **Quitar CHECK** `tarifa_chk_1`: `(precio > 0)`

### `texto`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `id_pantalla` | INT UNSIGNED NOT NULL | INT NULL |
| `descripcion` | TEXT NULL | VARCHAR(255) NULL |
| `longitud_maxima` | INT UNSIGNED NOT NULL | SMALLINT NULL |
| `editable` | BOOLEAN NOT NULL | BOOLEAN NOT NULL DEFAULT 1 |
| `activo` | BOOLEAN NOT NULL | BOOLEAN NOT NULL DEFAULT 1 |

- **Añadir CHECK** `chk_texto_longitud`: `longitud_maxima is null or longitud_maxima > 0`

### `texto_traduccion`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `revisado` | BOOLEAN NOT NULL | BOOLEAN NOT NULL DEFAULT 0 |
| `modificado_por` | INT UNSIGNED NOT NULL | INT NULL |
| `fecha_modificacion` | DATETIME NOT NULL | DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP |

### `token_usuario`

- **Añadir índices:** `(id_usuario, tipo)`
- **Añadir CHECK** `chk_token_fechas`: `fecha_caducidad > fecha_creacion`

### `transaccion_redsys`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `ds_order` | VARCHAR(50) NOT NULL | VARCHAR(12) NOT NULL |
| `importe` | DECIMAL(12,2) NOT NULL | DECIMAL(10,2) NOT NULL |
| `codigo_respuesta` | VARCHAR(20) NULL | VARCHAR(10) NULL |
| `codigo_autorizacion` | VARCHAR(50) NULL | VARCHAR(20) NULL |
| `datos_respuesta` | TEXT NULL | JSON NULL |

### `ubicacion_stock` (ahora `ubicacion_almacen`)

- **Renombrar columnas:** `id_ubicacion_almacen` → `id_ubicacion_stock`, `unidades` → `cantidad`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `pasillo` | VARCHAR(150) NOT NULL | VARCHAR(5) NOT NULL |
| `estanteria` | INT UNSIGNED NOT NULL | VARCHAR(5) NOT NULL |
| `nivel` | INT UNSIGNED NOT NULL | VARCHAR(5) NOT NULL |
| `hueco` | INT UNSIGNED NOT NULL | VARCHAR(5) NOT NULL |
| `cantidad` | INT UNSIGNED NOT NULL | INT NOT NULL DEFAULT 0 |
| `fecha_actualizacion` | DATETIME NOT NULL | DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP |

### `usuario`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `nombre_usuario` | VARCHAR(100) NOT NULL | VARCHAR(50) NULL |
| `email` | VARCHAR(255) NOT NULL | VARCHAR(150) NULL |
| `tipo_email` | ENUM('corporativo','personal') NOT NULL | ENUM('corporativo','personal') NULL |
| `apellidos` | VARCHAR(150) NOT NULL | VARCHAR(150) NULL |
| `dni` | VARCHAR(20) NULL | VARCHAR(9) NULL |
| `telefono` | VARCHAR(30) NULL | VARCHAR(20) NULL |
| `intentos_fallidos` | INT UNSIGNED NOT NULL DEFAULT 0 | TINYINT NOT NULL DEFAULT 0 |
| `sello_seguridad` | VARCHAR(255) NULL | VARCHAR(64) NULL |
| `etiqueta_correo` | VARCHAR(50) NULL | VARCHAR(64) NULL |
| `email_base` | VARCHAR(255) NULL (columna generada) | VARCHAR(150) NULL (columna generada) |

- **Quitar CHECK** `usuario_chk_1`: `((tipo_email <> 'personal') or (etiqueta_correo is null))`
- **Añadir CHECK** `chk_usuario_dominio`: `email is null or tipo_email = 'corporativo' = lcase(trim(email)) like '%@amason.com'`
- **Añadir CHECK** `chk_usuario_etiqueta`: `tipo_email = 'corporativo' and etiqueta_correo = lcase(substring_index(trim(email),'@',1)) or (tipo_email is null or tipo_email = 'personal') and etiqueta_correo is null`
- **Añadir CHECK** `chk_usuario_etiqueta_formato`: `etiqueta_correo is null or etiqueta_correo regexp '^[a-z0-9]([a-z0-9._-]{0,62}[a-z0-9])?$'`
- **Añadir CHECK** `chk_usuario_tipo_email`: `email is null = (tipo_email is null)`
- **Añadir CHECK** `chk_usuario_acceso`: `email is not null or nombre_usuario is not null`

### `usuario_permiso`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `asignado_por` | INT UNSIGNED NULL | INT NOT NULL |

### `vehiculo`

**Cambiar columnas:**

| Columna | Ahora (vuestro) | Como en el servidor |
|---|---|---|
| `matricula` | VARCHAR(20) NOT NULL | VARCHAR(10) NOT NULL |
| `capacidad_kg` | DECIMAL(10,2) NOT NULL | DECIMAL(8,2) NOT NULL |

### `vendedor` — **crearla** (no la tenéis)

Guarda la solicitud de un cliente para vender en amaSón (datos del almacén, estado y quién la revisa). La usa la función `fn_empresa_vende`.

Tabla completa en el servidor:

| Columna | Definición |
|---|---|
| `id_cliente` | INT NOT NULL |
| `descripcion` | VARCHAR(1000) NOT NULL |
| `direccion_almacen` | VARCHAR(255) NOT NULL |
| `ciudad_almacen` | VARCHAR(100) NOT NULL |
| `cp_almacen` | VARCHAR(5) NOT NULL |
| `estado` | ENUM('pendiente','aprobada','rechazada') NOT NULL DEFAULT 'pendiente' |
| `motivo_rechazo` | VARCHAR(255) NULL |
| `fecha_solicitud` | DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP |
| `fecha_revision` | DATETIME NULL |
| `revisado_por` | INT NULL |

- Clave primaria: `(id_cliente)`
- Clave foránea `(id_cliente)` → `cliente(id_cliente)` ON DELETE RESTRICT ON UPDATE RESTRICT
- Clave foránea `(revisado_por)` → `empleado(id_usuario)` ON DELETE RESTRICT ON UPDATE RESTRICT

## 3. Lógica que tiene la base del servidor

Además de las tablas, el servidor tiene **14 funciones, 2 procedimientos, 62 triggers, 2 vistas y 1 evento**. Aquí se explica qué hace cada uno; el código lo escribís vosotros. Crearlos en este orden: funciones → procedimientos → triggers → vistas → evento, porque los triggers usan las funciones.

Hay datos que la lógica lee de otras tablas, y tienen que existir:

- **Claves en `configuracion`:** `departamento_alertas_datos`, `departamento_alertas_correo`, `departamento_alertas_reparto`, `departamento_alertas_stock` y `departamento_alertas_facturas`. Su valor es el **nombre** de un departamento. También `dias_respuesta_reclamacion` (15 si no está), `intentos_login_maximos` (5), `minutos_bloqueo_login` (15) y `dias_plazo_recogida`.
- **Códigos en `permiso`:** `lista_confianza` y `correo_externo`.
- **Variables de sesión:** `@cambio_por_evento` permite cambiar el estado de un paquete solo desde un evento de seguimiento. `@id_usuario_app` es el usuario de la aplicación que cambia una reclamación, y lo guarda el historial.

### 3.1 Funciones

| Función | Devuelve | Qué hace |
|---|---|---|
| `fn_correo_base(p_email VARCHAR(150))` | `VARCHAR(150)` | Normaliza un correo para saber si dos direcciones son el mismo buzón. Lo pasa a minúsculas y quita lo que va desde un `+` hasta la `@`. En `gmail.com` y `googlemail.com` quita además los puntos y deja siempre `@gmail.com`. Si el correo es `NULL`, devuelve `NULL`. |
| `fn_departamento_alertas(p_clave VARCHAR(50))` | `INT` | Busca en `configuracion` el valor de esa clave y devuelve el `id_departamento` del departamento que se llama así. |
| `fn_direccion_externa(p_id_usuario INT)` | `VARCHAR(150)` | Dirección a la que escribe la gente de fuera a un empleado: `buzon+etiqueta@dominio`. El buzón es el de la `cuenta_correo` activa y la etiqueta es la `etiqueta_correo` del usuario. Si falta alguno de los dos, devuelve `NULL`. |
| `fn_empresa_vende(p_id_empresa INT)` | `BOOLEAN` | Cierto si el cliente de esa empresa (`empresa.id_cliente`) tiene una solicitud en `vendedor` con estado `aprobada`. |
| `fn_es_cuenta_amason_activa(p_id_usuario INT)` | `BOOLEAN` | Cierto si el usuario está activo, es empleado y su `tipo_email` es `corporativo`. |
| `fn_es_producto_propio(p_id_producto INT)` | `BOOLEAN` | Cierto si el producto es de una empresa de `tipo = 'propia'`. |
| `fn_es_producto_de_tienda(p_id_producto INT)` | `BOOLEAN` | Cierto si el producto es propio, o si es de otra empresa pero tiene precio y stock. |
| `fn_formatear(p_clave VARCHAR(150), p_id_idioma INT, p_parametros JSON)` | `TEXT` | Toma el texto de `fn_texto` y cambia cada `{nombre}` por el valor de `nombre` del JSON. Si el JSON no trae el valor, pone una cadena vacía. |
| `fn_idioma_defecto()` | `INT` | El `id_idioma` que tiene `por_defecto = TRUE`. |
| `fn_idioma_usuario(p_id_usuario INT)` | `INT` | El idioma del usuario; si no tiene, el idioma por defecto. |
| `fn_puede_correo_externo(p_id_usuario INT)` | `BOOLEAN` | Cierto si `fn_es_cuenta_amason_activa` es cierta y el usuario tiene el permiso `correo_externo`. |
| `fn_texto(p_clave VARCHAR(150), p_id_idioma INT)` | `TEXT` | Traducción de un texto activo en ese idioma. Si no hay, la del idioma por defecto; si tampoco, la propia clave. Con idioma `NULL` usa el idioma por defecto. |
| `fn_tiene_permiso(p_id_usuario INT, p_codigo VARCHAR(50))` | `BOOLEAN` | Cierto si el usuario tiene en `usuario_permiso` el permiso con ese `codigo`. |
| `fn_transicion_valida(p_actual VARCHAR(20), p_nuevo VARCHAR(20), p_tipo_entrega VARCHAR(20))` | `BOOLEAN` | Dice si un paquete puede pasar del estado actual al nuevo (ver la lista de abajo). |

Cambios de estado de un paquete que admite `fn_transicion_valida`:

- a `enviado`, desde `en_preparacion`;
- a `en_reparto`, desde `enviado`;
- a `en_punto_recogida`, desde `en_reparto`, solo si `tipo_entrega = 'punto_recogida'`;
- a `entregado`, desde `en_reparto` si la entrega es a `domicilio`, o desde `en_punto_recogida`;
- a `cancelado`, desde `en_preparacion`, `enviado`, `en_reparto` o `en_punto_recogida`;
- a `devuelto`, desde `entregado` o `en_punto_recogida`.

Cualquier otro cambio es falso.

### 3.2 Procedimientos

- **`sp_validar_email_contacto(p_email VARCHAR(150))`:** comprueba que un correo se puede añadir a la lista de contactos externos. Lanza error en estos casos:
  - el correo es nulo o no tiene la forma `_%@_%._%` → `error.correo.email_no_valido`;
  - es de `@amason.com` → `error.correo.contacto_amason`;
  - es el buzón de una `cuenta_correo` (comparando con `fn_correo_base`) → `error.correo.contacto_es_cuenta_empresa`;
  - es el correo de un empleado → `error.correo.contacto_es_empleado`.
- **`sp_entregar_retenido(p_id_retenido INT, p_id_destinatario INT)`:** entrega a un empleado un correo que estaba retenido.
  - Lanza error si el retenido ya no está en estado `retenido` (`error.correo.retenido_no_pendiente`), si su remitente está `rechazado` (`error.correo.remitente_rechazado`) o si el destinatario no puede recibir correo de fuera (`error.correo.destinatario_sin_correo_externo`).
  - Si todo va bien: crea un `mensaje` entrante con los datos del retenido y su `mensaje_destinatario`; pasa los `adjunto` del retenido al mensaje nuevo; y marca el retenido como `entregado`, guardando `id_mensaje` e `id_destinatario`.

### 3.3 Triggers

Por tabla, en el formato **nombre** (momento): qué hace. Entre paréntesis, la clave de error que lanza.

**Usuarios y empleados**
- **`trg_usuario_ins`** (BEFORE INSERT ON `usuario`):
  - Pasa el email a minúsculas y le quita los espacios.
  - Un `corporativo` tiene que ser de `@amason.com` y un `@amason.com` tiene que ser `corporativo` (`error.usuario.dominio_amason`).
  - Si es `corporativo`: la `etiqueta_correo` es lo que va antes de la `@`; tiene que cumplir el formato del CHECK (`error.usuario.etiqueta_no_valida`) y no puede estar repetida (`error.usuario.etiqueta_usada`). Además pone `validado = TRUE` y `debe_cambiar_password = TRUE`.
  - Si no es `corporativo`: la etiqueta queda a `NULL`.
  - Si no se indica `sello_seguridad`, pone un `UUID()`.
- **`trg_usuario_upd`** (BEFORE UPDATE ON `usuario`):
  - Pasa el email a minúsculas y le quita los espacios.
  - Solo un empleado puede tener correo corporativo (`error.usuario.correo_corporativo_solo_empleados`).
  - Una cuenta corporativa no puede cambiar ni de email ni de tipo (`error.usuario.cuenta_amason_no_cambia`).
  - La etiqueta no cambia nunca (`error.usuario.etiqueta_no_cambia`).
  - Repite la comprobación del dominio (`error.usuario.dominio_amason`).
  - Si cambia el buzón (comparando con `fn_correo_base`), pone `validado = FALSE`.
  - Si suben los `intentos_fallidos` y llegan a `intentos_login_maximos`: bloquea la cuenta (`bloqueado_hasta = ahora + minutos_bloqueo_login`) y pone los intentos a 0.
  - Si cambia `password_hash` y el sello no ha cambiado, pone un sello nuevo con `UUID()`. Así se cierran las sesiones abiertas.
- **`trg_usuario_del`** (BEFORE DELETE ON `usuario`): no deja borrar a un usuario con `etiqueta_correo`, es decir, con cuenta de amaSón (`error.usuario.cuenta_amason_no_se_borra`).
- **`trg_empleado_ins`** (BEFORE INSERT ON `empleado`): el usuario tiene que tener `tipo_email = 'corporativo'` (`error.empleado.requiere_cuenta_amason`).
- **`trg_cliente_tipo_email`** (BEFORE INSERT ON `cliente`): si el cliente tiene usuario, el correo de ese usuario no puede ser corporativo (`error.cliente.correo_corporativo`).
- **`trg_punto_tipo_email`** (BEFORE INSERT ON `punto_colaborador`): el usuario del punto no puede tener correo corporativo (`error.punto.correo_personal`).
- **`trg_punto_propuesta_lista`** (AFTER UPDATE ON `punto_colaborador`):
  - Si cambia el estado, pone `usuario.validado` a cierto si el punto queda `aprobada`, y a falso si no.
  - Al aprobarlo, si su email no está ya en `contacto_externo`, lo añade con `origen = 'punto_recogida'`.
- **`trg_ausencia_ins`** (AFTER INSERT ON `ausencia_empleado`): si la ausencia incluye el día de hoy, pone la `disponibilidad` del empleado a `vacaciones` o `baja`. Solo lo hace si el empleado tiene la disponibilidad rellena.
- **`trg_registro_no_update`** / **`trg_registro_no_delete`** (BEFORE UPDATE / BEFORE DELETE ON `registro_actividad`): el registro de actividad no se puede modificar ni borrar (`error.actividad.no_se_puede_modificar` / `error.actividad.no_se_puede_borrar`).

**Correo**
- **`trg_cuenta_correo_ins`** (BEFORE INSERT ON `cuenta_correo`): pasa el email a minúsculas y le quita los espacios. Ese buzón no puede ser ya el de un usuario ni el de un contacto externo (`error.correo.buzon_ya_usado`).
- **`trg_cuenta_correo_upd`** (BEFORE UPDATE ON `cuenta_correo`): el email de una cuenta no se puede cambiar (`error.correo.buzon_no_cambia`).
- **`trg_contacto_ins`** (BEFORE INSERT ON `contacto_externo`):
  - Pasa el email a minúsculas, le quita los espacios y llama a `sp_validar_email_contacto`.
  - Si el contacto no entra como `pendiente`, hace falta `revisado_por` (`error.correo.falta_revisor`) y que esa persona tenga el permiso `lista_confianza` (`error.correo.revisor_sin_permiso`). Pone `fecha_revision = NOW()`.
- **`trg_contacto_upd`** (BEFORE UPDATE ON `contacto_externo`):
  - Igual que el anterior: normaliza el email, y si ha cambiado lo vuelve a validar.
  - Si cambia el estado, exige revisor con permiso y pone `fecha_revision`.
  - Solo se puede `revocado` un contacto que estaba `aprobado` (`error.correo.revocar_solo_aprobado`).
- **`trg_contacto_alerta`** (AFTER INSERT ON `contacto_externo`): si el contacto entra como `pendiente`, crea una `alerta` de tipo `contacto_pendiente` para el departamento de `departamento_alertas_correo`.
- **`trg_contacto_entregar_retenidos`** (AFTER UPDATE ON `contacto_externo`):
  - Al pasar a `aprobado`, recorre sus correos retenidos que tienen destinatario. Si el destinatario puede recibir correo de fuera, llama a `sp_entregar_retenido`; si no, le quita el destinatario para que lo reparta administración.
  - Al pasar a `rechazado`, marca como `descartado` todo lo que tenía retenido.
- **`trg_mensaje_entrante_ins`** (BEFORE INSERT ON `mensaje`):
  - Un mensaje entrante no puede venir de un contacto `rechazado` (`error.correo.remitente_rechazado`).
  - En los mensajes internos y salientes, el remitente tiene que tener una cuenta amaSón activa (`error.correo.remitente_sin_cuenta_amason`).
  - En los salientes, además, hace falta el permiso `correo_externo` (`error.correo.sin_permiso_externo`) y que haya una `cuenta_correo` activa (`error.correo.sin_cuenta_empresa`).
  - Una respuesta (`id_respuesta_a`) tiene que ser del mismo tipo, interno o externo, que el mensaje al que responde (`error.correo.respuesta_otro_tipo`).
- **`trg_destinatario_permitido`** (BEFORE INSERT ON `mensaje_destinatario`): según el `sentido` del mensaje:
  - **interno:** el destinatario tiene que ser un usuario (`error.correo.interno_solo_cuentas_amason`) con cuenta amaSón activa (`error.correo.destinatario_no_empleado`). `direccion_envio` = el email de ese usuario.
  - **saliente:** el destinatario tiene que ser un contacto externo (`error.correo.externo_solo_contactos`) en estado `aprobado` (`error.correo.contacto_no_aprobado`), y el remitente tiene que tener el permiso `correo_externo` (`error.correo.sin_permiso_externo`). `direccion_envio` = el email del contacto.
  - **entrante:** el destinatario tiene que ser un usuario (`error.correo.entrante_solo_empleados`) que pueda recibir correo de fuera (`error.correo.destinatario_sin_correo_externo`). `direccion_envio` = `fn_direccion_externa(usuario)`.
- **`trg_retenido_ins`** (BEFORE INSERT ON `mensaje_retenido`): si el retenido tiene destinatario, ese destinatario tiene que poder recibir correo de fuera (`error.correo.destinatario_sin_correo_externo`). Además, no se retiene el correo de un contacto que ya está `aprobado` (`error.correo.remitente_aprobado`).

**Productos, stock y compras**
- **`trg_producto_propio_ins`** / **`trg_producto_propio_upd`** (BEFORE INSERT / UPDATE ON `producto`):
  - Si la empresa del producto es `propia`, hacen falta `precio`, `stock` e `id_proveedor` (`error.producto.propio_requiere_precio`).
  - Si es de otra empresa, no puede tener `stock_minimo` ni `id_proveedor`; `precio` y `stock` van los dos o ninguno; y si tiene precio, la empresa tiene que vender (`fn_empresa_vende`). Si no se cumple → `error.producto.ajeno_sin_precio`.
- **`trg_producto_alertas`** (AFTER UPDATE ON `producto`):
  - Si el stock baja de `stock_minimo` (y antes no estaba por debajo), crea una alerta `stock_bajo` para el departamento de `departamento_alertas_stock`.
  - Si cambia el nombre, el precio, el IVA, el proveedor, `activo` o el `sku`, crea una alerta `cambio_datos` para el departamento de `departamento_alertas_datos`.
- **`trg_movimiento_validar`** (BEFORE INSERT ON `movimiento_stock`): el producto tiene que ser de la tienda (`error.stock.solo_productos_propios`) y el stock no puede quedar negativo (`error.stock.insuficiente`).
- **`trg_movimiento_actualiza_stock`** (AFTER INSERT ON `movimiento_stock`): suma la `cantidad` al stock del producto. Si la cantidad es negativa, el stock baja.
- **`trg_compra_upd`** (BEFORE UPDATE ON `compra`): una compra `recibida` o `cancelada` ya no cambia de estado (`error.compra.cerrada_sin_cambios`). Al pasar a `recibida` sin `fecha_recepcion`, pone `NOW()`.
- **`trg_compra_recibida`** (AFTER UPDATE ON `compra`): al pasar a `recibida`, crea un movimiento de stock de `entrada` por cada línea de la compra.
- **`trg_linea_compra_validar`** (BEFORE INSERT ON `linea_compra`): solo admite productos propios (`error.compra.solo_productos_propios`) y no deja añadir líneas a una compra recibida o cancelada (`error.compra.cerrada_sin_lineas`).

**Pedidos, albaranes, facturas y pagos**
- **`trg_linea_pedido_validar`** (BEFORE INSERT ON `linea_pedido`): el producto tiene que ser de la tienda y estar activo (`error.pedido.solo_productos_propios`), y el pedido tiene que ser de `tipo = 'compra'` (`error.pedido.envio_sin_productos`).
- **`trg_pedido_stock`** (AFTER UPDATE ON `pedido`), solo en los pedidos de tipo `compra`:
  - al pasar de `pendiente` a `en_curso`, crea una `salida` de stock (cantidad negativa) por cada línea;
  - al pasar de `en_curso` a `cancelado`, la devuelve con una `entrada`.
- **`trg_linea_albaran_validar`** (BEFORE INSERT ON `linea_albaran`): el producto tiene que estar en el pedido del albarán (`error.albaran.producto_no_esta_en_pedido`). Entre todos los albaranes del pedido no se puede servir más cantidad de la pedida (`error.albaran.supera_cantidad`).
- **`trg_factura_validar`** (BEFORE INSERT ON `factura`): el pedido del albarán tiene que estar `entregado` (`error.factura.pedido_no_entregado`) y el cliente tiene que ser el mismo (`error.factura.cliente_distinto`).
- **`trg_pago_factura_ins`** / **`trg_pago_factura_upd`** (AFTER INSERT / UPDATE ON `pago`): cuando un pago de factura queda `pagado` y la suma de lo pagado llega al total, pone la factura en `pagada`. Solo lo hace si la factura estaba `pendiente` o `vencida`.

**Paquetes y reparto**
- **`trg_paquete_primer_evento`** (AFTER INSERT ON `paquete`): crea el primer `evento_seguimiento` con el estado inicial y `origen = 'sistema'`.
- **`trg_paquete_estado_upd`** (BEFORE UPDATE ON `paquete`): el estado solo puede cambiar desde un evento de seguimiento, es decir, con `@cambio_por_evento` puesto (`error.paquete.estado_solo_por_qr`).
- **`trg_evento_validar`** (BEFORE INSERT ON `evento_seguimiento`):
  - Repetir el estado actual solo vale en el primer evento (`error.paquete.mismo_estado`); cualquier otro cambio tiene que pasar `fn_transicion_valida` (`error.paquete.transicion_no_valida`).
  - Si escanea un punto de recogida, tiene que ser el punto del paquete (`error.paquete.punto_incorrecto`).
  - Para `entregado` hacen falta el DNI y la firma del receptor (`error.paquete.falta_dni_firma`).
  - Si el paquete está en un punto, solo puede entregarlo ese punto (`error.paquete.solo_entrega_el_punto`).
- **`trg_evento_actualiza_paquete`** (AFTER INSERT ON `evento_seguimiento`), si el estado cambia:
  - Actualiza el paquete con `@cambio_por_evento = 1`. Al entregarlo rellena `fecha_entrega` y `entregado_en` (`punto_recogida` si venía del punto, `domicilio` si no).
  - Avisa del cambio con la clave `aviso.paquete.<estado>`: al cliente con una `alerta` si tiene usuario, o con un `notificacion_email` si no tiene. Al destinatario, por email, si tiene email y es otra persona.
  - Si se cancela un paquete que estaba `en_reparto`, crea una alerta para el repartidor de la ruta.
- **`trg_paquete_pedido_entregado`** (AFTER UPDATE ON `paquete`): cuando todos los paquetes de un pedido `en_curso` están entregados o cancelados, pone el pedido en `entregado`.
- **`trg_incidencia_alerta`** (AFTER INSERT ON `incidencia_paquete`): crea una alerta `incidencia_paquete` para el departamento de `departamento_alertas_reparto`.
- **`trg_ruta_validar`** (BEFORE INSERT ON `ruta`): el repartidor no puede estar de baja o vacaciones, ni tener una ausencia ese día (`error.ruta.repartidor_no_disponible`). El vehículo no puede estar en `taller` ni de `baja` (`error.ruta.vehiculo_no_disponible`).
- **`trg_mantenimiento_ins`** (AFTER INSERT ON `mantenimiento_vehiculo`): si la visita no tiene fecha de salida, pone el vehículo en `taller`, salvo que esté de `baja`.
- **`trg_mantenimiento_upd`** (AFTER UPDATE ON `mantenimiento_vehiculo`): al poner la fecha de salida, si no quedan más visitas abiertas, el vehículo vuelve a `disponible` y sus kilómetros se actualizan, quedándose con el mayor valor.

**Reclamaciones y solicitudes**
- **`trg_reclamacion_ins`** (BEFORE INSERT ON `reclamacion`):
  - El pedido tiene que ser del cliente (`error.reclamacion.pedido_no_es_del_cliente`), el paquete del pedido (`error.reclamacion.paquete_no_es_del_pedido`) y el producto tiene que estar en el pedido (`error.reclamacion.producto_no_esta_en_pedido`).
  - La reclamación se crea siempre como `abierta` (`error.reclamacion.nueva_abierta`).
  - Si no trae `fecha_limite`, pone la fecha de la reclamación más `dias_respuesta_reclamacion` días.
- **`trg_reclamacion_nueva`** (AFTER INSERT ON `reclamacion`): crea una alerta `reclamacion_nueva` para su departamento. Además, crea la primera fila de `reclamacion_seguimiento` (cambio de estado a `abierta`, visible para el cliente, con el texto `reclamacion.registrada`).
- **`trg_reclamacion_upd`** (BEFORE UPDATE ON `reclamacion`):
  - Una reclamación resuelta o rechazada solo puede volver a `en_curso` (`error.reclamacion.solo_reabrir`).
  - Al resolverla o rechazarla pone `fecha_resolucion`; al reabrirla la vuelve a dejar a `NULL`.
- **`trg_reclamacion_historial`** (AFTER UPDATE ON `reclamacion`):
  - Si cambia el estado, añade un seguimiento `cambio_estado`.
  - Si cambian el departamento o la persona asignada, añade un seguimiento `reasignacion` y crea una alerta para el nuevo departamento o la nueva persona.
  - El usuario del seguimiento sale de `@id_usuario_app`.
- **`trg_solicitud_respuesta_upd`** (BEFORE UPDATE ON `solicitud`): para pasar a `respondida` hacen falta `respuesta` y `respondido_por` (`error.solicitud.falta_respuesta`). Rellena `fecha_respuesta` si viene vacía.
- **`trg_solicitud_respondida`** (AFTER UPDATE ON `solicitud`): al pasar a `respondida`, crea una alerta `respuesta_solicitud` para quien la pidió.
- **`trg_cliente_alerta_datos`** (AFTER UPDATE ON `cliente`) y **`trg_proveedor_alerta_datos`** (AFTER UPDATE ON `proveedor`): si cambia algún dato importante del cliente o del proveedor, crean una alerta `cambio_datos` para el departamento de `departamento_alertas_datos`.

**Documentos, textos, imágenes y manual**
- **`trg_documento_version_validar`** (BEFORE UPDATE ON `documento`): la versión no puede bajar (`error.documento.version_no_puede_bajar`). Si cambia el fichero y no se ha subido la versión, la sube en 1.
- **`trg_documento_version_ins`** / **`trg_documento_version_upd`** (AFTER INSERT / UPDATE ON `documento`): copian cada versión nueva del documento a `documento_version`.
- **`trg_idioma_upd`** (BEFORE UPDATE ON `idioma`): el idioma por defecto no se puede desactivar (`error.contenido.idioma_defecto_inactivo`).
- **`trg_texto_trad_ins`** (BEFORE INSERT ON `texto_traduccion`): el valor no puede pasar de la `longitud_maxima` del texto (`error.contenido.texto_demasiado_largo`).
- **`trg_texto_trad_upd`** (BEFORE UPDATE ON `texto_traduccion`): si cambia el valor, el texto tiene que ser `editable` (`error.contenido.texto_no_editable`) y respetar la longitud máxima. Además lo marca como `revisado = FALSE`.
- **`trg_texto_trad_historial`** (AFTER UPDATE ON `texto_traduccion`): guarda en `contenido_historial` el valor anterior y el nuevo.
- **`trg_imagen_desactivar`** (BEFORE UPDATE ON `imagen`): no se puede desactivar una imagen que usa el manual (`error.contenido.imagen_en_manual`).
- **`trg_imagen_historial`** (AFTER UPDATE ON `imagen`): si cambia `ruta_fichero`, lo guarda en `contenido_historial`.
- **`trg_imagen_trad_historial`** (AFTER UPDATE ON `imagen_traduccion`): guarda en `contenido_historial` los cambios de `texto_alternativo`, `pie` y `ruta_fichero`.
- **`trg_manual_publicar`** (BEFORE UPDATE ON `manual_seccion`): no se publica una sección que no tiene texto en el idioma por defecto (`error.manual.sin_texto_defecto`).
- **`trg_manual_seccion_upd`** (BEFORE UPDATE ON `manual_seccion`): una sección no puede ser su propia madre ni su propia antecesora (`error.manual.seccion_circular`). Sube por `id_seccion_padre` como mucho 50 niveles.

### 3.4 Vistas

- **`v_texto`:** una fila por cada texto activo y cada idioma activo, con estas columnas:
  - `clave`, `idioma` (código), `pantalla` (código) y `tipo`;
  - `valor`: la traducción; si no hay, la del idioma por defecto; si tampoco, la clave;
  - `sin_traducir`: cierto si no hay traducción en ese idioma.
- **`v_contenido_pendiente`:** lo que falta por traducir o revisar, con las columnas `tipo`, `elemento`, `idioma` y `situacion`. Junta con `UNION ALL` tres consultas:
  - textos activos sin traducción (`sin_traducir`) o sin revisar (`sin_revisar`);
  - imágenes activas sin texto alternativo en algún idioma (`sin_texto_alternativo`);
  - secciones del manual sin traducción o sin revisar.

### 3.5 Evento

**`ev_tareas_diarias`**: se ejecuta cada día a las 02:00. Necesita `event_scheduler=ON`. Hace estas tareas:

1. Facturas `pendiente` con `fecha_vencimiento` pasada: crea una alerta para el departamento de `departamento_alertas_facturas` y las pone en `vencida`.
2. Paquetes que llevan más de `dias_plazo_recogida` días `en_punto_recogida`: crea una alerta para el departamento de `departamento_alertas_reparto`.
3. Recalcula la `disponibilidad` de los empleados que la tienen rellena: `vacaciones` o `baja` si hoy tienen una ausencia, y `disponible` si no.
4. Reclamaciones `abierta` o `en_curso` que han pasado su `fecha_limite`: crea una alerta `reclamacion_vencida` para su departamento.
5. Borra los `token_usuario` que caducaron hace más de 30 días.

## 4. Cómo comprobar que habéis llegado

Ejecutad estas consultas en vuestra base, en MariaDB. Si todo coincide con la columna «Servidor», tenéis la misma estructura.

```sql
SELECT 'tablas', COUNT(*) FROM information_schema.TABLES
 WHERE TABLE_SCHEMA = DATABASE() AND TABLE_TYPE = 'BASE TABLE'
UNION ALL SELECT 'vistas', COUNT(*) FROM information_schema.VIEWS WHERE TABLE_SCHEMA = DATABASE()
UNION ALL SELECT 'columnas', COUNT(*) FROM information_schema.COLUMNS c
  JOIN information_schema.TABLES t ON t.TABLE_SCHEMA = c.TABLE_SCHEMA AND t.TABLE_NAME = c.TABLE_NAME
 WHERE c.TABLE_SCHEMA = DATABASE() AND t.TABLE_TYPE = 'BASE TABLE'
UNION ALL SELECT 'claves foráneas', COUNT(*) FROM information_schema.REFERENTIAL_CONSTRAINTS WHERE CONSTRAINT_SCHEMA = DATABASE()
UNION ALL SELECT 'CHECK', COUNT(*) FROM information_schema.CHECK_CONSTRAINTS WHERE CONSTRAINT_SCHEMA = DATABASE()
UNION ALL SELECT 'triggers', COUNT(*) FROM information_schema.TRIGGERS WHERE TRIGGER_SCHEMA = DATABASE()
UNION ALL SELECT 'funciones', COUNT(*) FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA = DATABASE() AND ROUTINE_TYPE = 'FUNCTION'
UNION ALL SELECT 'procedimientos', COUNT(*) FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA = DATABASE() AND ROUTINE_TYPE = 'PROCEDURE'
UNION ALL SELECT 'eventos', COUNT(*) FROM information_schema.EVENTS WHERE EVENT_SCHEMA = DATABASE();
```

| Qué | Servidor |
|---|---|
| tablas | 77 |
| vistas | 2 |
| columnas (solo de tablas) | 683 |
| claves foráneas | 163 (todas RESTRICT) |
| CHECK | 63 (58 con nombre `chk_...` y 5 automáticos de las columnas JSON) |
| triggers | 62 |
| funciones | 14 |
| procedimientos | 2 |
| eventos | 1 |

Que los números coincidan no garantiza que todo esté igual: también hay que revisar los tipos y los ENUM tabla por tabla. Para comparar una tabla concreta con el apartado 2:

```sql
SELECT COLUMN_NAME, COLUMN_TYPE, IS_NULLABLE, COLUMN_DEFAULT, EXTRA
  FROM information_schema.COLUMNS
 WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'paquete'
 ORDER BY ORDINAL_POSITION;
```

Por último, probad que los triggers funcionan. Por ejemplo, un `INSERT` en `empleado` con un usuario que no es corporativo tiene que fallar con `error.empleado.requiere_cuenta_amason`.
