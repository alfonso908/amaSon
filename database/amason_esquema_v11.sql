-- =====================================================================
-- amaSón · Base de datos (MySQL 8) · v11: correo con cuentas @amason.com y un único buzón de empresa
--   v3: lugar de entrega del paquete
--   v4: lista de trabajadores y permiso para escribir fuera
--   v5: "+departamento" opcional al enviar y peticiones con etiqueta
--   v6: los empleados entran con usuario y contraseña de la BD (nunca con los de Gmail);
--       la API envía por SMTP y recibe por IMAP con la cuenta de Gmail de cada empleado;
--       los remitentes externos pasan por una lista de confianza que aprueba administración.
--       Nunca se decide por la forma del correo: todo se comprueba contra la BD.
--   v7: cada paquete tiene un único código QR, el mismo para repartidor, punto, cliente y oficina.
--       El estado del paquete solo cambia registrando un evento (al escanear el QR), y se distingue
--       "en_punto_recogida" (esperando en el punto) de "entregado" (la persona ya lo ha recogido).
--   v8: compras a proveedores y movimientos de stock; líneas de albarán y de factura; imágenes de
--       producto; transacciones REDSYS; plazos de pago; incidencias de entrega; almacén, mantenimiento
--       de vehículos y ausencias de empleados; versiones y permisos de documentos; tokens de sesión y
--       de recuperación de contraseña; avisos por email; alertas por departamento y tareas automáticas.
--   v9: reclamaciones completas: producto, motivo, prioridad, departamento implicado, empleado asignado,
--       plazo de respuesta, resolución y su historial de seguimiento.
--   v10: todos los textos e imágenes de la aplicación se guardan en la BD, en español e inglés
--        (idioma, pantalla, texto, texto_traduccion, imagen, imagen_traduccion, contenido_historial),
--        y también el manual de usuario (manual_seccion, su traducción, sus imágenes y sus versiones).
--        Los avisos, emails y mensajes de error de la BD usan claves de texto, no frases fijas.
--   v11: nuevo diseño del correo (reunión del 14/12/2026). Sustituye lo dicho en v5 y v6 sobre el correo:
--        · Empleados (CEO y repartidores incluidos) entran con una cuenta amaSón usuario@amason.com
--          (tipo_email = 'corporativo'). amason.com NO es un dominio real: es solo un identificador.
--          El admin crea la cuenta con contraseña provisional (debe_cambiar_password).
--        · Correo interno: chat con forma de correo entre cuentas amaSón (sentido = 'interno');
--          solo vive en la BD, nunca pasa por Gmail. Los puntos de recogida no lo usan.
--        · Correo externo: sale y entra por UN único buzón de empresa (cuenta_correo,
--          amason.empresa@gmail.com) con la etiqueta de cada empleado: amason.empresa+juan@gmail.com.
--          Su contraseña de aplicación no se guarda en la BD (va en los secretos de la API).
--        · Los correos que llegan sin etiqueta válida esperan en mensaje_retenido sin destinatario.
--        · Respuestas en hilo (id_respuesta_a) y carpeta del remitente.
--        · Los empleados pueden pedir que se añada un contacto (origen 'solicitud_empleado').
--        · Gmail ignora los puntos: email_base los quita (j.uan@gmail.com = juan@gmail.com).
--        · El bloqueo tras varios intentos de login lo aplica la propia BD con la configuración.
--        · Se quita el "+departamento" (departamento.alias_correo y fn_direccion_envio).
--        · Departamentos y roles iniciales.
--
--   Las tareas automáticas (sección 10) usan el programador de eventos de MySQL:
--   SET GLOBAL event_scheduler = ON;   (lo ejecuta un administrador del servidor)
-- =====================================================================

DROP DATABASE IF EXISTS amason;
CREATE DATABASE amason CHARACTER SET utf8mb4 COLLATE utf8mb4_spanish_ci;
USE amason;

-- ---------------------------------------------------------------------
-- 1 · Usuarios, roles y permisos
-- ---------------------------------------------------------------------

-- Idiomas de la aplicación y del manual (español por defecto, inglés)
CREATE TABLE idioma (
    id_idioma      INT AUTO_INCREMENT PRIMARY KEY,
    codigo         VARCHAR(5)  NOT NULL UNIQUE,   -- es, en…
    nombre         VARCHAR(50) NOT NULL,          -- Español, English (en su propio idioma)
    por_defecto    BOOLEAN     NOT NULL DEFAULT FALSE,
    activo         BOOLEAN     NOT NULL DEFAULT TRUE,
    defecto_unico  TINYINT     AS (IF(por_defecto, 1, NULL)) STORED,   -- solo puede haber un idioma por defecto
    UNIQUE KEY uq_idioma_defecto (defecto_unico)
) ENGINE=InnoDB;

CREATE TABLE departamento (
    id_departamento INT AUTO_INCREMENT PRIMARY KEY,
    nombre          VARCHAR(50)  NOT NULL UNIQUE,
    descripcion     VARCHAR(255)
) ENGINE=InnoDB;

CREATE TABLE rol (
    id_rol          INT AUTO_INCREMENT PRIMARY KEY,
    nombre          VARCHAR(50)  NOT NULL UNIQUE,
    descripcion     VARCHAR(255),
    id_departamento INT NULL,
    es_de_sistema   BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT fk_rol_departamento FOREIGN KEY (id_departamento) REFERENCES departamento (id_departamento)
) ENGINE=InnoDB;

CREATE TABLE permiso (
    id_permiso  INT AUTO_INCREMENT PRIMARY KEY,
    codigo      VARCHAR(50)  NOT NULL UNIQUE,
    modulo      VARCHAR(50)  NOT NULL,
    descripcion VARCHAR(255)
) ENGINE=InnoDB;

-- Plantilla de permisos de cada rol
CREATE TABLE rol_permiso (
    id_rol     INT NOT NULL,
    id_permiso INT NOT NULL,
    nivel      ENUM('leer', 'editar', 'total') NOT NULL DEFAULT 'leer',
    PRIMARY KEY (id_rol, id_permiso),
    CONSTRAINT fk_rolpermiso_rol     FOREIGN KEY (id_rol)     REFERENCES rol (id_rol),
    CONSTRAINT fk_rolpermiso_permiso FOREIGN KEY (id_permiso) REFERENCES permiso (id_permiso)
) ENGINE=InnoDB;

CREATE TABLE usuario (
    id_usuario     INT AUTO_INCREMENT PRIMARY KEY,
    nombre_usuario VARCHAR(50)  NULL UNIQUE,   -- alternativa al correo para entrar (los empleados entran con su cuenta amaSón)
    -- corporativo: cuenta amaSón usuario@amason.com (solo un identificador, no es un buzón real)
    -- personal:    el correo propio de un cliente o de un punto de recogida
    email          VARCHAR(150) NULL UNIQUE,
    tipo_email     ENUM('corporativo', 'personal') NULL,
    password_hash  VARCHAR(255) NOT NULL,      -- contraseña de la aplicación, nunca la de Gmail
    nombre         VARCHAR(100) NOT NULL,
    apellidos      VARCHAR(150),
    dni            VARCHAR(9)   NULL UNIQUE,
    telefono       VARCHAR(20),
    id_rol         INT          NOT NULL,
    activo         BOOLEAN      NOT NULL DEFAULT TRUE,
    validado       BOOLEAN      NOT NULL DEFAULT FALSE,   -- cuenta comprobada por la empresa
    fecha_alta     DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ultimo_acceso  DATETIME     NULL,
    intentos_fallidos           TINYINT  NOT NULL DEFAULT 0,   -- inicios de sesión fallidos seguidos
    bloqueado_hasta             DATETIME NULL,                 -- bloqueo temporal tras demasiados intentos
    fecha_aceptacion_privacidad DATETIME NULL,                 -- aceptación de la política de privacidad (RGPD)
    id_idioma                   INT      NULL,                 -- idioma preferido (vacío: el idioma por defecto)
    debe_cambiar_password       BOOLEAN  NOT NULL DEFAULT FALSE,  -- v11: contraseña provisional puesta por el admin
    sello_seguridad             VARCHAR(64) NULL,                 -- v11: cambia con la contraseña e invalida las sesiones abiertas
    -- v11: etiqueta del correo externo, sale sola de la cuenta amaSón: juan@amason.com -> "juan"
    --      (amason.empresa+juan@gmail.com). Única, no cambia y no se reutiliza (estas cuentas no se borran).
    etiqueta_correo             VARCHAR(64) NULL UNIQUE,
    -- Dirección limpia para comparar: sin "+algo", en minúsculas y, en Gmail, sin puntos
    -- (Gmail los ignora: j.uan@gmail.com es el mismo buzón que juan@gmail.com). Evita dar de alta dos
    -- veces el mismo buzón. Es la misma regla que fn_correo_base (una columna generada no puede llamarla).
    email_base     VARCHAR(150) AS (IF(
                       LOWER(SUBSTRING_INDEX(TRIM(email), '@', -1)) IN ('gmail.com', 'googlemail.com'),
                       CONCAT(REPLACE(LOWER(SUBSTRING_INDEX(SUBSTRING_INDEX(TRIM(email), '@', 1), '+', 1)), '.', ''), '@gmail.com'),
                       LOWER(CONCAT(SUBSTRING_INDEX(SUBSTRING_INDEX(TRIM(email), '@', 1), '+', 1), '@',
                                    SUBSTRING_INDEX(TRIM(email), '@', -1))))) STORED,
    UNIQUE KEY uq_usuario_email_base (email_base),
    CONSTRAINT fk_usuario_rol FOREIGN KEY (id_rol) REFERENCES rol (id_rol),
    CONSTRAINT fk_usuario_idioma FOREIGN KEY (id_idioma) REFERENCES idioma (id_idioma),
    CONSTRAINT chk_usuario_acceso CHECK (email IS NOT NULL OR nombre_usuario IS NOT NULL),
    CONSTRAINT chk_usuario_tipo_email CHECK ((email IS NULL) = (tipo_email IS NULL)),
    -- v11: solo las cuentas amaSón usan @amason.com, y todas las cuentas amaSón lo usan
    CONSTRAINT chk_usuario_dominio CHECK (email IS NULL OR (tipo_email = 'corporativo') = (LOWER(TRIM(email)) LIKE '%@amason.com')),
    -- v11: las cuentas amaSón tienen etiqueta (la parte de usuario del correo) y las demás no
    CONSTRAINT chk_usuario_etiqueta CHECK (
        (tipo_email = 'corporativo' AND etiqueta_correo = LOWER(SUBSTRING_INDEX(TRIM(email), '@', 1)))
        OR ((tipo_email IS NULL OR tipo_email = 'personal') AND etiqueta_correo IS NULL)),
    CONSTRAINT chk_usuario_etiqueta_formato CHECK (
        etiqueta_correo IS NULL OR etiqueta_correo REGEXP '^[a-z0-9]([a-z0-9._-]{0,62}[a-z0-9])?$')
) ENGINE=InnoDB;

CREATE TABLE empleado (
    id_usuario         INT PRIMARY KEY,
    id_departamento    INT          NOT NULL,
    puesto             VARCHAR(100),
    id_responsable     INT          NULL,
    fecha_contratacion DATE,
    disponibilidad     ENUM('disponible', 'baja', 'vacaciones') NULL,   -- solo repartidores
    CONSTRAINT fk_empleado_usuario      FOREIGN KEY (id_usuario)      REFERENCES usuario (id_usuario),
    CONSTRAINT fk_empleado_departamento FOREIGN KEY (id_departamento) REFERENCES departamento (id_departamento),
    CONSTRAINT fk_empleado_responsable  FOREIGN KEY (id_responsable)  REFERENCES empleado (id_usuario)
) ENGINE=InnoDB;

-- Ausencias de los empleados (bajas, vacaciones, permisos). Con ellas se calcula la disponibilidad
CREATE TABLE ausencia_empleado (
    id_ausencia_empleado INT AUTO_INCREMENT PRIMARY KEY,
    id_usuario           INT          NOT NULL,   -- empleado
    tipo                 ENUM('baja', 'vacaciones', 'permiso') NOT NULL,
    fecha_inicio         DATE         NOT NULL,
    fecha_fin            DATE         NULL,       -- vacía si todavía no se sabe
    motivo               VARCHAR(255) NULL,
    registrado_por       INT          NULL,
    CONSTRAINT fk_ausencia_empleado   FOREIGN KEY (id_usuario)     REFERENCES empleado (id_usuario),
    CONSTRAINT fk_ausencia_registrado FOREIGN KEY (registrado_por) REFERENCES empleado (id_usuario),
    CONSTRAINT chk_ausencia_fechas CHECK (fecha_fin IS NULL OR fecha_fin >= fecha_inicio)
) ENGINE=InnoDB;

-- Tokens de sesión (refresco de JWT) y de recuperación de contraseña. Solo se guarda su hash
CREATE TABLE token_usuario (
    id_token_usuario INT AUTO_INCREMENT PRIMARY KEY,
    id_usuario       INT          NOT NULL,
    tipo             ENUM('refresco', 'recuperacion_password') NOT NULL,
    token_hash       VARCHAR(255) NOT NULL UNIQUE,
    fecha_creacion   DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    fecha_caducidad  DATETIME     NOT NULL,
    fecha_uso        DATETIME     NULL,   -- recuperación: cuándo se usó (solo sirve una vez)
    revocado         BOOLEAN      NOT NULL DEFAULT FALSE,
    ip               VARCHAR(45)  NULL,
    CONSTRAINT fk_token_usuario FOREIGN KEY (id_usuario) REFERENCES usuario (id_usuario),
    CONSTRAINT chk_token_fechas CHECK (fecha_caducidad > fecha_creacion),
    INDEX idx_token_usuario_tipo (id_usuario, tipo)
) ENGINE=InnoDB;

-- Permisos reales de cada usuario: los asigna el administrador, nunca automáticamente
CREATE TABLE usuario_permiso (
    id_usuario       INT NOT NULL,
    id_permiso       INT NOT NULL,
    nivel            ENUM('leer', 'editar', 'total') NOT NULL DEFAULT 'leer',
    asignado_por     INT      NOT NULL,
    fecha_asignacion DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (id_usuario, id_permiso),
    CONSTRAINT fk_usuariopermiso_usuario  FOREIGN KEY (id_usuario)   REFERENCES usuario (id_usuario),
    CONSTRAINT fk_usuariopermiso_permiso  FOREIGN KEY (id_permiso)   REFERENCES permiso (id_permiso),
    CONSTRAINT fk_usuariopermiso_asignado FOREIGN KEY (asignado_por) REFERENCES usuario (id_usuario)
) ENGINE=InnoDB;

CREATE TABLE punto_colaborador (
    id_usuario          INT PRIMARY KEY,
    nombre_comercial    VARCHAR(150) NOT NULL,
    cif                 VARCHAR(9)   NOT NULL UNIQUE,
    direccion           VARCHAR(255) NOT NULL,
    ciudad              VARCHAR(100) NOT NULL,
    codigo_postal       VARCHAR(5)   NOT NULL,
    latitud             DECIMAL(9,6) NULL,
    longitud            DECIMAL(9,6) NULL,
    telefono            VARCHAR(20),
    horario             VARCHAR(100),
    propio              BOOLEAN      NOT NULL DEFAULT FALSE,
    porcentaje_comision DECIMAL(5,2) NULL,
    activo              BOOLEAN      NOT NULL DEFAULT TRUE,
    estado              ENUM('pendiente', 'aprobada', 'rechazada') NOT NULL DEFAULT 'pendiente',   -- solicitud de alta
    fecha_solicitud     DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    fecha_aprobacion    DATETIME     NULL,
    aprobado_por        INT          NULL,
    CONSTRAINT fk_punto_usuario  FOREIGN KEY (id_usuario)   REFERENCES usuario (id_usuario),
    CONSTRAINT fk_punto_aprobado FOREIGN KEY (aprobado_por) REFERENCES empleado (id_usuario),
    CONSTRAINT chk_punto_comision CHECK (porcentaje_comision IS NULL OR porcentaje_comision BETWEEN 0 AND 100)
) ENGINE=InnoDB;

-- Lo que ofrece cada punto. El código vuelve a empezar en 1 en cada punto: la clave es el punto y el código juntos
CREATE TABLE servicio (
    id_punto    INT          NOT NULL,
    codigo      INT          NOT NULL,
    nombre      VARCHAR(100) NOT NULL,
    descripcion VARCHAR(255) NULL,
    PRIMARY KEY (id_punto, codigo),
    CONSTRAINT fk_servicio_punto FOREIGN KEY (id_punto) REFERENCES punto_colaborador (id_usuario),
    CONSTRAINT chk_servicio_codigo CHECK (codigo > 0)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- 2 · Clientes y empresas
-- ---------------------------------------------------------------------

CREATE TABLE cliente (
    id_cliente     INT AUTO_INCREMENT PRIMARY KEY,
    id_usuario     INT          NULL UNIQUE,
    tipo           ENUM('particular', 'empresa') NOT NULL,
    nombre         VARCHAR(150) NOT NULL,
    nif_cif        VARCHAR(9)   NOT NULL UNIQUE,
    email          VARCHAR(150) NOT NULL,
    telefono       VARCHAR(20),
    direccion      VARCHAR(255),
    ciudad         VARCHAR(100),
    codigo_postal  VARCHAR(5),
    modalidad_pago ENUM('inmediato', 'acumulado') NOT NULL DEFAULT 'inmediato',
    dia_cobro      TINYINT      NULL,
    iban           VARCHAR(34)  NULL,   -- dónde se le cobra, si la empresa lo ha autorizado
    fecha_mandato  DATE         NULL,   -- cuándo autorizó el cobro en esa cuenta
    especial       BOOLEAN      NOT NULL DEFAULT FALSE,
    activo         BOOLEAN      NOT NULL DEFAULT TRUE,
    fecha_alta     DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_cliente_usuario FOREIGN KEY (id_usuario) REFERENCES usuario (id_usuario),
    CONSTRAINT chk_cliente_dia_cobro CHECK (
        (modalidad_pago = 'inmediato' AND dia_cobro IS NULL) OR
        (modalidad_pago = 'acumulado' AND dia_cobro IS NOT NULL AND dia_cobro BETWEEN 1 AND 31)
    )
) ENGINE=InnoDB;

CREATE TABLE direccion (
    id_direccion  INT AUTO_INCREMENT PRIMARY KEY,
    id_cliente    INT          NOT NULL,
    direccion     VARCHAR(255) NOT NULL,
    ciudad        VARCHAR(100) NOT NULL,
    codigo_postal VARCHAR(5)   NOT NULL,
    provincia     VARCHAR(100),
    principal     BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT fk_direccion_cliente FOREIGN KEY (id_cliente) REFERENCES cliente (id_cliente)
) ENGINE=InnoDB;

-- Formas de pago especiales autorizadas por el administrador (tarjeta y efectivo no hace falta)
CREATE TABLE cliente_forma_pago (
    id_cliente         INT NOT NULL,
    forma_pago         ENUM('plazos', 'fecha_indicada', 'fraccionado') NOT NULL,
    autorizado_por     INT      NOT NULL,
    fecha_autorizacion DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (id_cliente, forma_pago),
    CONSTRAINT fk_formapago_cliente    FOREIGN KEY (id_cliente)     REFERENCES cliente (id_cliente),
    CONSTRAINT fk_formapago_autorizado FOREIGN KEY (autorizado_por) REFERENCES usuario (id_usuario)
) ENGINE=InnoDB;

CREATE TABLE empresa (
    id_empresa     INT AUTO_INCREMENT PRIMARY KEY,
    nombre         VARCHAR(150) NOT NULL,
    cif            VARCHAR(9)   NOT NULL UNIQUE,
    tipo           ENUM('propia', 'colaboradora') NOT NULL,
    email_contacto VARCHAR(150),
    telefono       VARCHAR(20),
    activa         BOOLEAN      NOT NULL DEFAULT TRUE,
    id_cliente     INT          NULL UNIQUE,   -- cliente con el que la empresa colaboradora entra en la aplicación
    CONSTRAINT fk_empresa_cliente FOREIGN KEY (id_cliente) REFERENCES cliente (id_cliente)
) ENGINE=InnoDB;

-- Empresas que venden sus productos en la tienda: su solicitud y, al aprobarla, su permiso para vender
CREATE TABLE vendedor (
    id_cliente        INT           NOT NULL PRIMARY KEY,   -- la cuenta de empresa que lo pide
    descripcion       VARCHAR(1000) NOT NULL,               -- qué quiere vender
    direccion_almacen VARCHAR(255)  NOT NULL,               -- de dónde salen los productos que no guarda amaSón
    ciudad_almacen    VARCHAR(100)  NOT NULL,
    cp_almacen        VARCHAR(5)    NOT NULL,
    estado            ENUM('pendiente', 'aprobada', 'rechazada') NOT NULL DEFAULT 'pendiente',
    motivo_rechazo    VARCHAR(255)  NULL,
    fecha_solicitud   DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    fecha_revision    DATETIME      NULL,
    revisado_por      INT           NULL,
    CONSTRAINT fk_vendedor_cliente  FOREIGN KEY (id_cliente)   REFERENCES cliente (id_cliente),
    CONSTRAINT fk_vendedor_revisado FOREIGN KEY (revisado_por) REFERENCES empleado (id_usuario)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- 3 · Proveedores, productos, reseñas y carrito
-- ---------------------------------------------------------------------

CREATE TABLE proveedor (
    id_proveedor INT AUTO_INCREMENT PRIMARY KEY,
    nombre       VARCHAR(150) NOT NULL,
    cif          VARCHAR(9)   NOT NULL UNIQUE,
    email        VARCHAR(150),
    telefono     VARCHAR(20),
    direccion    VARCHAR(255),
    activo       BOOLEAN      NOT NULL DEFAULT TRUE
) ENGINE=InnoDB;

CREATE TABLE categoria (
    id_categoria INT AUTO_INCREMENT PRIMARY KEY,
    nombre       VARCHAR(50) NOT NULL UNIQUE
) ENGINE=InnoDB;

CREATE TABLE producto (
    id_producto  INT AUTO_INCREMENT PRIMARY KEY,
    id_empresa   INT           NOT NULL,
    sku          VARCHAR(50)   NOT NULL,
    nombre       VARCHAR(150)  NOT NULL,
    descripcion  TEXT,
    id_categoria INT           NULL,
    imagen_url   VARCHAR(255)  NULL,
    precio       DECIMAL(10,2) NULL,   -- productos propios y de vendedores aprobados, sin IVA
    iva_porcentaje DECIMAL(5,2) NOT NULL DEFAULT 21.00,
    stock        INT           NULL,   -- productos propios y de vendedores aprobados
    stock_minimo INT           NULL,   -- solo productos propios
    peso_kg      DECIMAL(6,2)  NOT NULL,
    alto_cm      DECIMAL(6,2),
    ancho_cm     DECIMAL(6,2),
    largo_cm     DECIMAL(6,2),
    fragil       BOOLEAN       NOT NULL DEFAULT FALSE,
    activo       BOOLEAN       NOT NULL DEFAULT TRUE,
    id_proveedor INT           NULL,   -- solo productos propios
    origen_envio ENUM('amason', 'vendedor') NOT NULL DEFAULT 'amason',   -- en qué almacén está: de ahí sale el envío
    UNIQUE KEY uq_producto_empresa_sku (id_empresa, sku),
    CONSTRAINT fk_producto_empresa   FOREIGN KEY (id_empresa)   REFERENCES empresa (id_empresa),
    CONSTRAINT fk_producto_categoria FOREIGN KEY (id_categoria) REFERENCES categoria (id_categoria),
    CONSTRAINT fk_producto_proveedor FOREIGN KEY (id_proveedor) REFERENCES proveedor (id_proveedor),
    CONSTRAINT chk_producto_stock    CHECK (stock IS NULL OR stock >= 0),
    CONSTRAINT chk_producto_precio   CHECK (precio IS NULL OR precio >= 0),
    CONSTRAINT chk_producto_iva      CHECK (iva_porcentaje BETWEEN 0 AND 100)
) ENGINE=InnoDB;

-- Galería de imágenes de un producto (imagen_url de producto es la principal)
CREATE TABLE imagen_producto (
    id_imagen_producto INT AUTO_INCREMENT PRIMARY KEY,
    id_producto        INT          NOT NULL,
    url                VARCHAR(255) NOT NULL,
    orden              SMALLINT     NOT NULL DEFAULT 1,
    texto_alternativo  VARCHAR(150) NULL,   -- para accesibilidad
    CONSTRAINT fk_imagen_producto FOREIGN KEY (id_producto) REFERENCES producto (id_producto),
    UNIQUE KEY uq_imagen_producto_orden (id_producto, orden)
) ENGINE=InnoDB;

-- Compras a proveedores (las gestiona el departamento de compras)
CREATE TABLE compra (
    id_compra        INT AUTO_INCREMENT PRIMARY KEY,
    numero           VARCHAR(20)   NOT NULL UNIQUE,
    id_proveedor     INT           NOT NULL,
    fecha            DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    estado           ENUM('borrador', 'enviada', 'recibida', 'cancelada') NOT NULL DEFAULT 'borrador',
    fecha_prevista   DATE          NULL,
    fecha_recepcion  DATETIME      NULL,
    subtotal         DECIMAL(10,2) NOT NULL DEFAULT 0,
    impuestos        DECIMAL(10,2) NOT NULL DEFAULT 0,
    total            DECIMAL(10,2) NOT NULL DEFAULT 0,
    observaciones    TEXT          NULL,
    registrado_por   INT           NOT NULL,
    CONSTRAINT fk_compra_proveedor  FOREIGN KEY (id_proveedor)   REFERENCES proveedor (id_proveedor),
    CONSTRAINT fk_compra_registrado FOREIGN KEY (registrado_por) REFERENCES empleado (id_usuario)
) ENGINE=InnoDB;

CREATE TABLE linea_compra (
    id_compra       INT           NOT NULL,
    id_producto     INT           NOT NULL,
    cantidad        INT           NOT NULL,
    precio_unitario DECIMAL(10,2) NOT NULL,   -- precio de compra
    PRIMARY KEY (id_compra, id_producto),
    CONSTRAINT fk_lineacompra_compra   FOREIGN KEY (id_compra)   REFERENCES compra (id_compra),
    CONSTRAINT fk_lineacompra_producto FOREIGN KEY (id_producto) REFERENCES producto (id_producto),
    CONSTRAINT chk_lineacompra_cantidad CHECK (cantidad > 0),
    CONSTRAINT chk_lineacompra_precio   CHECK (precio_unitario >= 0)
) ENGINE=InnoDB;

CREATE TABLE resena (
    id_resena   INT AUTO_INCREMENT PRIMARY KEY,
    id_cliente  INT      NOT NULL,
    id_producto INT      NOT NULL,
    puntuacion  TINYINT  NOT NULL,
    comentario  TEXT,
    fecha       DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE KEY uq_resena_cliente_producto (id_cliente, id_producto),
    CONSTRAINT fk_resena_cliente  FOREIGN KEY (id_cliente)  REFERENCES cliente (id_cliente),
    CONSTRAINT fk_resena_producto FOREIGN KEY (id_producto) REFERENCES producto (id_producto),
    CONSTRAINT chk_resena_puntuacion CHECK (puntuacion BETWEEN 1 AND 5)
) ENGINE=InnoDB;

CREATE TABLE carrito (
    id_carrito         INT AUTO_INCREMENT PRIMARY KEY,
    id_cliente         INT      NOT NULL UNIQUE,
    fecha_modificacion DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    CONSTRAINT fk_carrito_cliente FOREIGN KEY (id_cliente) REFERENCES cliente (id_cliente)
) ENGINE=InnoDB;

CREATE TABLE linea_carrito (
    id_carrito   INT     NOT NULL,
    id_producto  INT     NOT NULL,
    cantidad     INT     NOT NULL DEFAULT 1,
    seleccionado BOOLEAN NOT NULL DEFAULT TRUE,
    PRIMARY KEY (id_carrito, id_producto),
    CONSTRAINT fk_lineacarrito_carrito  FOREIGN KEY (id_carrito)  REFERENCES carrito (id_carrito),
    CONSTRAINT fk_lineacarrito_producto FOREIGN KEY (id_producto) REFERENCES producto (id_producto),
    CONSTRAINT chk_lineacarrito_cantidad CHECK (cantidad > 0)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- 4 · Pedidos, albaranes y facturas
-- ---------------------------------------------------------------------

CREATE TABLE pedido (
    id_pedido      INT AUTO_INCREMENT PRIMARY KEY,
    id_cliente     INT           NOT NULL,
    tipo           ENUM('compra', 'envio') NOT NULL DEFAULT 'compra',
    fecha          DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    canal          ENUM('telefono', 'web') NOT NULL,
    estado         ENUM('pendiente', 'en_curso', 'entregado', 'cancelado') NOT NULL DEFAULT 'pendiente',
    forma_pago     ENUM('tarjeta', 'efectivo', 'plazos', 'fecha_indicada', 'fraccionado') NOT NULL,
    subtotal       DECIMAL(10,2) NOT NULL DEFAULT 0,
    coste_envio    DECIMAL(10,2) NOT NULL DEFAULT 0,
    impuestos      DECIMAL(10,2) NOT NULL DEFAULT 0,
    total          DECIMAL(10,2) NOT NULL DEFAULT 0,
    registrado_por INT           NULL,   -- empleado que lo registra (pedidos por teléfono)
    revisado_por   INT           NULL,   -- empleado que lo revisa y confirma
    CONSTRAINT fk_pedido_cliente    FOREIGN KEY (id_cliente)     REFERENCES cliente (id_cliente),
    CONSTRAINT fk_pedido_registrado FOREIGN KEY (registrado_por) REFERENCES empleado (id_usuario),
    CONSTRAINT fk_pedido_revisado   FOREIGN KEY (revisado_por)   REFERENCES empleado (id_usuario)
) ENGINE=InnoDB;

CREATE TABLE linea_pedido (
    id_pedido       INT           NOT NULL,
    id_producto     INT           NOT NULL,
    cantidad        INT           NOT NULL,
    precio_unitario DECIMAL(10,2) NOT NULL,
    PRIMARY KEY (id_pedido, id_producto),
    CONSTRAINT fk_linea_pedido   FOREIGN KEY (id_pedido)   REFERENCES pedido (id_pedido),
    CONSTRAINT fk_linea_producto FOREIGN KEY (id_producto) REFERENCES producto (id_producto),
    CONSTRAINT chk_linea_cantidad CHECK (cantidad > 0)
) ENGINE=InnoDB;

CREATE TABLE albaran (
    id_albaran    INT AUTO_INCREMENT PRIMARY KEY,
    numero        VARCHAR(20) NOT NULL UNIQUE,
    id_pedido     INT         NOT NULL,
    fecha         DATE        NOT NULL,
    observaciones TEXT        NULL,
    CONSTRAINT fk_albaran_pedido FOREIGN KEY (id_pedido) REFERENCES pedido (id_pedido)
) ENGINE=InnoDB;

CREATE TABLE factura (
    id_factura        INT AUTO_INCREMENT PRIMARY KEY,
    numero            VARCHAR(20)   NOT NULL UNIQUE,
    id_albaran        INT           NOT NULL UNIQUE,   -- una factura por albarán (1:1)
    id_cliente        INT           NOT NULL,
    fecha_emision     DATE          NOT NULL,
    base_imponible    DECIMAL(10,2) NOT NULL,
    iva               DECIMAL(10,2) NOT NULL,
    total             DECIMAL(10,2) NOT NULL,
    forma_pago        ENUM('tarjeta', 'efectivo', 'plazos', 'fecha_indicada', 'fraccionado') NOT NULL,
    fecha_vencimiento DATE          NULL,
    estado            ENUM('pendiente', 'pagada', 'vencida', 'anulada') NOT NULL DEFAULT 'pendiente',
    CONSTRAINT fk_factura_albaran FOREIGN KEY (id_albaran) REFERENCES albaran (id_albaran),
    CONSTRAINT fk_factura_cliente FOREIGN KEY (id_cliente) REFERENCES cliente (id_cliente)
) ENGINE=InnoDB;

-- Qué productos (y cuántos) se entregan con cada albarán: un pedido se puede servir en varias entregas
CREATE TABLE linea_albaran (
    id_albaran  INT NOT NULL,
    id_producto INT NOT NULL,
    cantidad    INT NOT NULL,
    PRIMARY KEY (id_albaran, id_producto),
    CONSTRAINT fk_lineaalbaran_albaran  FOREIGN KEY (id_albaran)  REFERENCES albaran (id_albaran),
    CONSTRAINT fk_lineaalbaran_producto FOREIGN KEY (id_producto) REFERENCES producto (id_producto),
    CONSTRAINT chk_lineaalbaran_cantidad CHECK (cantidad > 0)
) ENGINE=InnoDB;

-- Contenido de la factura, fijo en el momento de emitirla (no cambia aunque cambien los precios)
CREATE TABLE linea_factura (
    id_linea_factura INT AUTO_INCREMENT PRIMARY KEY,
    id_factura       INT           NOT NULL,
    id_producto      INT           NULL,   -- vacío en conceptos que no son productos (envío, servicio de reparto…)
    concepto         VARCHAR(200)  NOT NULL,
    cantidad         DECIMAL(10,2) NOT NULL,
    precio_unitario  DECIMAL(10,2) NOT NULL,
    iva_porcentaje   DECIMAL(5,2)  NOT NULL,
    importe          DECIMAL(10,2) NOT NULL,   -- cantidad × precio, sin IVA
    CONSTRAINT fk_lineafactura_factura  FOREIGN KEY (id_factura)  REFERENCES factura (id_factura),
    CONSTRAINT fk_lineafactura_producto FOREIGN KEY (id_producto) REFERENCES producto (id_producto),
    CONSTRAINT chk_lineafactura_cantidad CHECK (cantidad > 0)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- 5 · Envíos, seguimiento y reparto
-- ---------------------------------------------------------------------

CREATE TABLE tarifa (
    id_tarifa   INT AUTO_INCREMENT PRIMARY KEY,
    tipo_envio  ENUM('carta', 'paquete') NOT NULL,
    tamano      ENUM('S', 'M', 'L', 'XL') NOT NULL,
    peso_max_kg DECIMAL(6,2)  NOT NULL,
    precio      DECIMAL(10,2) NOT NULL,
    activa      BOOLEAN       NOT NULL DEFAULT TRUE
) ENGINE=InnoDB;

-- Almacenes de la empresa (hoy hay uno). Son el punto de salida de las rutas
CREATE TABLE almacen (
    id_almacen    INT AUTO_INCREMENT PRIMARY KEY,
    nombre        VARCHAR(100) NOT NULL UNIQUE,
    direccion     VARCHAR(255) NOT NULL,
    ciudad        VARCHAR(100) NOT NULL,
    codigo_postal VARCHAR(5)   NOT NULL,
    latitud       DECIMAL(9,6) NULL,
    longitud      DECIMAL(9,6) NULL,
    activo        BOOLEAN      NOT NULL DEFAULT TRUE
) ENGINE=InnoDB;

CREATE TABLE vehiculo (
    id_vehiculo  INT AUTO_INCREMENT PRIMARY KEY,
    matricula    VARCHAR(10)  NOT NULL UNIQUE,
    tipo         ENUM('furgoneta', 'moto', 'camion', 'monovolumen') NOT NULL,   -- los nuevos, solo furgoneta o monovolumen
    capacidad_kg DECIMAL(8,2) NOT NULL,
    kilometros   INT          NOT NULL DEFAULT 0,
    estado       ENUM('disponible', 'en_ruta', 'taller', 'baja') NOT NULL DEFAULT 'disponible',
    id_almacen   INT          NULL,   -- su base
    CONSTRAINT fk_vehiculo_almacen FOREIGN KEY (id_almacen) REFERENCES almacen (id_almacen)
) ENGINE=InnoDB;

-- Entradas de un vehículo en el taller. Mientras está abierta, el vehículo está en el taller
CREATE TABLE mantenimiento_vehiculo (
    id_mantenimiento_vehiculo INT AUTO_INCREMENT PRIMARY KEY,
    id_vehiculo     INT           NOT NULL,
    fecha_entrada   DATE          NOT NULL,
    fecha_salida    DATE          NULL,
    motivo          VARCHAR(255)  NOT NULL,
    kilometros      INT           NULL,
    coste           DECIMAL(10,2) NULL,
    registrado_por  INT           NULL,
    CONSTRAINT fk_mantenimiento_vehiculo   FOREIGN KEY (id_vehiculo)    REFERENCES vehiculo (id_vehiculo),
    CONSTRAINT fk_mantenimiento_registrado FOREIGN KEY (registrado_por) REFERENCES empleado (id_usuario),
    CONSTRAINT chk_mantenimiento_fechas CHECK (fecha_salida IS NULL OR fecha_salida >= fecha_entrada)
) ENGINE=InnoDB;

CREATE TABLE ruta (
    id_ruta            INT AUTO_INCREMENT PRIMARY KEY,
    id_almacen         INT  NULL,   -- de dónde sale
    id_repartidor      INT  NOT NULL,
    id_vehiculo        INT  NOT NULL,
    fecha              DATE NOT NULL,
    estado             ENUM('planificada', 'en_curso', 'finalizada') NOT NULL DEFAULT 'planificada',
    hora_inicio        TIME NULL,
    hora_fin           TIME NULL,
    distancia_km       DECIMAL(7,2) NULL,
    recorrido_previsto JSON NULL,   -- lista de coordenadas [[lat, lng], ...] para detectar desvíos
    revisada_por       INT  NULL,
    CONSTRAINT fk_ruta_repartidor FOREIGN KEY (id_repartidor) REFERENCES empleado (id_usuario),
    CONSTRAINT fk_ruta_vehiculo   FOREIGN KEY (id_vehiculo)   REFERENCES vehiculo (id_vehiculo),
    CONSTRAINT fk_ruta_revisada   FOREIGN KEY (revisada_por)  REFERENCES empleado (id_usuario),
    CONSTRAINT fk_ruta_almacen    FOREIGN KEY (id_almacen)    REFERENCES almacen (id_almacen),
    INDEX idx_ruta_fecha (fecha)
) ENGINE=InnoDB;

CREATE TABLE paquete (
    id_paquete           INT AUTO_INCREMENT PRIMARY KEY,
    numero_seguimiento   VARCHAR(20)  NOT NULL UNIQUE,
    codigo_qr            VARCHAR(64)  NOT NULL UNIQUE DEFAULT (UUID()),   -- el mismo QR para todos; si no se indica, se genera solo
    codigo_recogida      CHAR(4)      NOT NULL,
    id_empresa           INT          NOT NULL,
    id_cliente           INT          NULL,   -- cliente que lo envía, si lo envía un cliente
    id_pedido            INT          NULL,
    id_tarifa            INT          NOT NULL,
    id_ruta              INT          NULL,
    orden_ruta           SMALLINT     NULL,
    hora_estimada        TIME         NULL,
    tipo_entrega         ENUM('domicilio', 'punto_recogida') NOT NULL DEFAULT 'domicilio',   -- cómo se prevé entregar
    id_punto             INT          NULL,   -- punto colaborador (obligatorio si se entrega en un punto)
    nombre_destinatario  VARCHAR(150) NOT NULL,
    dni_destinatario     VARCHAR(9)   NULL,
    direccion_destino    VARCHAR(255) NOT NULL,
    cp_destino           VARCHAR(5)   NOT NULL,
    telefono_destino     VARCHAR(20),
    email_destinatario   VARCHAR(150) NULL,   -- para avisarle de los cambios de estado
    peso_kg              DECIMAL(6,2) NOT NULL,
    estado               ENUM('en_preparacion', 'enviado', 'en_reparto', 'en_punto_recogida', 'entregado', 'cancelado', 'devuelto') NOT NULL DEFAULT 'en_preparacion',
    fecha_estimada       DATETIME     NULL,
    fecha_entrega        DATETIME     NULL,
    entregado_en         ENUM('domicilio', 'punto_recogida') NULL,   -- dónde lo dejó realmente el repartidor
    dni_receptor         VARCHAR(9)   NULL,
    firma_url            VARCHAR(255) NULL,
    direccion_origen     VARCHAR(255) NULL,   -- almacén del vendedor donde se recoge; vacío: sale del almacén de amaSón
    cp_origen            VARCHAR(5)   NULL,
    orden_recogida       SMALLINT     NULL,   -- parada de la ruta en la que se recoge en ese almacén o en casa de quien lo envía
    contenido            ENUM('carta', 'regalo', 'otro') NULL,   -- solo en los envíos que contrata un cliente
    nombre_origen        VARCHAR(150) NULL,   -- quién lo envía (en direccion_origen y cp_origen, desde dónde)
    telefono_origen      VARCHAR(20)  NULL,
    fecha_recogida       DATE         NULL,   -- recogida a domicilio contratada; vacía en un envío: lo lleva al almacén
    franja_recogida      ENUM('manana', 'tarde') NULL,
    id_punto_origen      INT          NULL,   -- punto en el que lo deja quien lo envía
    CONSTRAINT fk_paquete_empresa FOREIGN KEY (id_empresa) REFERENCES empresa (id_empresa),
    CONSTRAINT fk_paquete_cliente FOREIGN KEY (id_cliente) REFERENCES cliente (id_cliente),
    CONSTRAINT fk_paquete_pedido  FOREIGN KEY (id_pedido)  REFERENCES pedido (id_pedido),
    CONSTRAINT fk_paquete_tarifa  FOREIGN KEY (id_tarifa)  REFERENCES tarifa (id_tarifa),
    CONSTRAINT fk_paquete_ruta    FOREIGN KEY (id_ruta)    REFERENCES ruta (id_ruta),
    CONSTRAINT fk_paquete_punto   FOREIGN KEY (id_punto)   REFERENCES punto_colaborador (id_usuario),
    CONSTRAINT fk_paquete_punto_origen FOREIGN KEY (id_punto_origen) REFERENCES punto_colaborador (id_usuario),
    CONSTRAINT chk_paquete_codigo CHECK (codigo_recogida REGEXP '^[0-9]{4}$'),
    CONSTRAINT chk_paquete_punto_previsto CHECK (tipo_entrega = 'domicilio' OR id_punto IS NOT NULL),
    CONSTRAINT chk_paquete_punto_real     CHECK (entregado_en IS NULL OR entregado_en = 'domicilio' OR id_punto IS NOT NULL),
    CONSTRAINT chk_paquete_entregado      CHECK (estado <> 'entregado' OR entregado_en IS NOT NULL)   -- un paquete entregado debe decir dónde
) ENGINE=InnoDB;

-- En qué paquete va cada producto: un pedido con productos de varios almacenes lleva varios
ALTER TABLE linea_pedido
    ADD COLUMN id_paquete INT NULL,
    ADD CONSTRAINT fk_linea_paquete FOREIGN KEY (id_paquete) REFERENCES paquete (id_paquete);

CREATE TABLE evento_seguimiento (
    id_evento  BIGINT AUTO_INCREMENT PRIMARY KEY,
    id_paquete INT          NOT NULL,
    fecha      DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    estado     ENUM('en_preparacion', 'enviado', 'en_reparto', 'en_punto_recogida', 'entregado', 'cancelado', 'devuelto') NOT NULL,
    ciudad     VARCHAR(100) NULL,
    latitud    DECIMAL(9,6) NULL,
    longitud   DECIMAL(9,6) NULL,
    id_usuario INT          NULL,   -- quien escaneó el QR o registró el cambio
    origen     ENUM('escaneo_qr', 'manual', 'sistema') NOT NULL DEFAULT 'escaneo_qr',
    CONSTRAINT fk_evento_paquete FOREIGN KEY (id_paquete) REFERENCES paquete (id_paquete),
    CONSTRAINT fk_evento_usuario FOREIGN KEY (id_usuario) REFERENCES usuario (id_usuario),
    INDEX idx_evento_paquete_fecha (id_paquete, fecha)
) ENGINE=InnoDB;

-- Problemas al entregar un paquete (cliente ausente, dirección incorrecta…). El paquete sigue en su estado
CREATE TABLE incidencia_paquete (
    id_incidencia_paquete INT AUTO_INCREMENT PRIMARY KEY,
    id_paquete  INT          NOT NULL,
    tipo        ENUM('ausente', 'direccion_incorrecta', 'rechazado', 'danado', 'perdido', 'otro') NOT NULL,
    descripcion VARCHAR(255) NULL,
    foto_url    VARCHAR(255) NULL,
    fecha       DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    latitud     DECIMAL(9,6) NULL,
    longitud    DECIMAL(9,6) NULL,
    id_usuario  INT          NULL,   -- quien la registra (normalmente el repartidor)
    resuelta    BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT fk_incidencia_paquete FOREIGN KEY (id_paquete) REFERENCES paquete (id_paquete),
    CONSTRAINT fk_incidencia_usuario FOREIGN KEY (id_usuario) REFERENCES usuario (id_usuario)
) ENGINE=InnoDB;

CREATE TABLE posicion_vehiculo (
    id_posicion BIGINT AUTO_INCREMENT PRIMARY KEY,
    id_vehiculo INT          NOT NULL,
    id_ruta     INT          NULL,
    fecha_hora  DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    latitud     DECIMAL(9,6) NOT NULL,
    longitud    DECIMAL(9,6) NOT NULL,
    simulada    BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT fk_posicion_vehiculo FOREIGN KEY (id_vehiculo) REFERENCES vehiculo (id_vehiculo),
    CONSTRAINT fk_posicion_ruta     FOREIGN KEY (id_ruta)     REFERENCES ruta (id_ruta),
    INDEX idx_posicion_vehiculo_fecha (id_vehiculo, fecha_hora)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- 6 · Devoluciones, pagos y comisiones
-- ---------------------------------------------------------------------

CREATE TABLE devolucion (
    id_devolucion     INT AUTO_INCREMENT PRIMARY KEY,
    id_paquete        INT           NOT NULL,
    id_punto          INT           NULL,
    fecha_solicitud   DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    motivo            VARCHAR(255),
    estado            ENUM('pendiente', 'recogida', 'recibida', 'reembolsada') NOT NULL DEFAULT 'pendiente',
    importe           DECIMAL(10,2) NULL,   -- lo que paga el cliente
    importe_reembolso DECIMAL(10,2) NULL,
    fecha_reembolso   DATETIME      NULL,
    reembolsado_por   INT           NULL,
    id_ruta           INT           NULL,   -- ruta en la que el repartidor la recoge
    orden_ruta        SMALLINT      NULL,
    CONSTRAINT fk_devolucion_ruta        FOREIGN KEY (id_ruta)         REFERENCES ruta (id_ruta),
    CONSTRAINT fk_devolucion_paquete     FOREIGN KEY (id_paquete)      REFERENCES paquete (id_paquete),
    CONSTRAINT fk_devolucion_punto       FOREIGN KEY (id_punto)        REFERENCES punto_colaborador (id_usuario),
    CONSTRAINT fk_devolucion_reembolsado FOREIGN KEY (reembolsado_por) REFERENCES empleado (id_usuario)
) ENGINE=InnoDB;

-- Un pago corresponde a una factura, a un pedido o a una devolución (solo a uno)
CREATE TABLE pago (
    id_pago           INT AUTO_INCREMENT PRIMARY KEY,
    id_factura        INT           NULL,
    id_pedido         INT           NULL,
    id_devolucion     INT           NULL,
    fecha             DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    importe           DECIMAL(10,2) NOT NULL,
    metodo            ENUM('efectivo', 'tarjeta', 'transferencia') NOT NULL,
    estado            ENUM('pendiente', 'pagado', 'fallido', 'reembolsado') NOT NULL DEFAULT 'pendiente',
    referencia_redsys VARCHAR(50)   NULL,
    numero_plazo      TINYINT       NULL,   -- 1, 2, 3… si el pago se divide en plazos
    fecha_prevista    DATE          NULL,   -- cuándo vence ese plazo o la fecha indicada
    CONSTRAINT fk_pago_factura    FOREIGN KEY (id_factura)    REFERENCES factura (id_factura),
    CONSTRAINT fk_pago_pedido     FOREIGN KEY (id_pedido)     REFERENCES pedido (id_pedido),
    CONSTRAINT fk_pago_devolucion FOREIGN KEY (id_devolucion) REFERENCES devolucion (id_devolucion),
    CONSTRAINT chk_pago_origen CHECK (
        (id_factura IS NOT NULL) + (id_pedido IS NOT NULL) + (id_devolucion IS NOT NULL) = 1
    ),
    CONSTRAINT chk_pago_importe CHECK (importe > 0)
) ENGINE=InnoDB;

-- Cada operación con la pasarela REDSYS (sandbox), para poder revisar qué respondió
CREATE TABLE transaccion_redsys (
    id_transaccion_redsys INT AUTO_INCREMENT PRIMARY KEY,
    id_pago          INT           NOT NULL,
    ds_order         VARCHAR(12)   NOT NULL UNIQUE,   -- número de pedido enviado a REDSYS
    tipo             ENUM('pago', 'devolucion') NOT NULL DEFAULT 'pago',
    importe          DECIMAL(10,2) NOT NULL,
    estado           ENUM('iniciada', 'autorizada', 'denegada', 'error') NOT NULL DEFAULT 'iniciada',
    codigo_respuesta VARCHAR(10)   NULL,   -- Ds_Response
    codigo_autorizacion VARCHAR(20) NULL,
    datos_respuesta  JSON          NULL,
    fecha            DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_transaccion_pago FOREIGN KEY (id_pago) REFERENCES pago (id_pago)
) ENGINE=InnoDB;

-- Entradas y salidas de stock de los productos propios. El stock del producto se actualiza solo
CREATE TABLE movimiento_stock (
    id_movimiento_stock BIGINT AUTO_INCREMENT PRIMARY KEY,
    id_producto  INT          NOT NULL,
    tipo         ENUM('entrada', 'salida', 'ajuste') NOT NULL,
    cantidad     INT          NOT NULL,   -- positiva en entradas, negativa en salidas; en ajustes, la diferencia
    motivo       VARCHAR(255) NULL,
    id_compra    INT          NULL,
    id_pedido    INT          NULL,
    id_usuario   INT          NULL,
    fecha        DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_movimiento_producto FOREIGN KEY (id_producto) REFERENCES producto (id_producto),
    CONSTRAINT fk_movimiento_compra   FOREIGN KEY (id_compra)   REFERENCES compra (id_compra),
    CONSTRAINT fk_movimiento_pedido   FOREIGN KEY (id_pedido)   REFERENCES pedido (id_pedido),
    CONSTRAINT fk_movimiento_usuario  FOREIGN KEY (id_usuario)  REFERENCES usuario (id_usuario),
    CONSTRAINT chk_movimiento_cantidad CHECK (
        cantidad <> 0 AND (tipo <> 'entrada' OR cantidad > 0) AND (tipo <> 'salida' OR cantidad < 0)
    ),
    INDEX idx_movimiento_producto_fecha (id_producto, fecha)
) ENGINE=InnoDB;

CREATE TABLE comision (
    id_comision INT AUTO_INCREMENT PRIMARY KEY,
    id_punto    INT           NOT NULL,
    id_paquete  INT           NOT NULL,
    importe     DECIMAL(10,2) NOT NULL,
    fecha       DATE          NOT NULL,
    pagada      BOOLEAN       NOT NULL DEFAULT FALSE,
    CONSTRAINT fk_comision_punto   FOREIGN KEY (id_punto)   REFERENCES punto_colaborador (id_usuario),
    CONSTRAINT fk_comision_paquete FOREIGN KEY (id_paquete) REFERENCES paquete (id_paquete)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- 7 · Documentos, reclamaciones, correo, solicitudes y alertas
-- ---------------------------------------------------------------------

CREATE TABLE documento (
    id_documento    INT AUTO_INCREMENT PRIMARY KEY,
    nombre          VARCHAR(150) NOT NULL,
    tipo            ENUM('factura', 'albaran', 'reclamacion', 'otro') NOT NULL,
    ruta_fichero    VARCHAR(255) NOT NULL,
    id_departamento INT          NOT NULL,
    subido_por      INT          NOT NULL,
    fecha_subida    DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    version         INT          NOT NULL DEFAULT 1,
    eliminado       BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT fk_documento_departamento FOREIGN KEY (id_departamento) REFERENCES departamento (id_departamento),
    CONSTRAINT fk_documento_usuario      FOREIGN KEY (subido_por)      REFERENCES usuario (id_usuario)
) ENGINE=InnoDB;

-- Historial de versiones de un documento
CREATE TABLE documento_version (
    id_documento_version INT AUTO_INCREMENT PRIMARY KEY,
    id_documento INT          NOT NULL,
    version      INT          NOT NULL,
    ruta_fichero VARCHAR(255) NOT NULL,
    subido_por   INT          NOT NULL,
    fecha_subida DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    comentario   VARCHAR(255) NULL,
    UNIQUE KEY uq_documento_version (id_documento, version),
    CONSTRAINT fk_docversion_documento FOREIGN KEY (id_documento) REFERENCES documento (id_documento),
    CONSTRAINT fk_docversion_usuario   FOREIGN KEY (subido_por)   REFERENCES usuario (id_usuario)
) ENGINE=InnoDB;

-- Con qué otros departamentos o personas se comparte un documento, y con qué nivel
-- (el departamento propietario del documento tiene acceso según los permisos de cada usuario)
CREATE TABLE documento_permiso (
    id_documento_permiso INT AUTO_INCREMENT PRIMARY KEY,
    id_documento    INT NOT NULL,
    id_departamento INT NULL,
    id_usuario      INT NULL,
    nivel           ENUM('leer', 'editar', 'total') NOT NULL DEFAULT 'leer',
    asignado_por    INT NOT NULL,
    fecha           DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_docpermiso_documento    FOREIGN KEY (id_documento)    REFERENCES documento (id_documento),
    CONSTRAINT fk_docpermiso_departamento FOREIGN KEY (id_departamento) REFERENCES departamento (id_departamento),
    CONSTRAINT fk_docpermiso_usuario      FOREIGN KEY (id_usuario)      REFERENCES usuario (id_usuario),
    CONSTRAINT fk_docpermiso_asignado     FOREIGN KEY (asignado_por)    REFERENCES usuario (id_usuario),
    CONSTRAINT chk_docpermiso_uno CHECK ((id_departamento IS NULL) <> (id_usuario IS NULL)),
    UNIQUE KEY uq_docpermiso (id_documento, id_departamento, id_usuario)
) ENGINE=InnoDB;

-- Reclamaciones de los clientes. Las registra un empleado (llegan por teléfono, email, web o en persona)
CREATE TABLE reclamacion (
    id_reclamacion       INT AUTO_INCREMENT PRIMARY KEY,
    numero               VARCHAR(20)   NOT NULL UNIQUE,   -- referencia que se da al cliente (ej. REC-2026-0001)
    id_cliente           INT           NOT NULL,
    id_pedido            INT           NULL,
    id_paquete           INT           NULL,
    id_producto          INT           NULL,   -- producto afectado, si la reclamación es sobre un producto
    canal                ENUM('telefono', 'email', 'web', 'presencial') NOT NULL,   -- medio por el que llega
    motivo               ENUM('retraso', 'paquete_danado', 'paquete_perdido', 'producto_defectuoso',
                              'producto_equivocado', 'cobro_incorrecto', 'atencion_recibida', 'otro') NOT NULL,
    asunto               VARCHAR(200)  NOT NULL,
    descripcion          TEXT          NOT NULL,
    prioridad            ENUM('baja', 'media', 'alta', 'urgente') NOT NULL DEFAULT 'media',
    estado               ENUM('abierta', 'en_curso', 'resuelta', 'rechazada') NOT NULL DEFAULT 'abierta',
    id_departamento      INT           NOT NULL,   -- departamento implicado, que tiene que resolverla
    asignado_a           INT           NULL,       -- empleado que la lleva
    fecha                DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    fecha_limite         DATE          NULL,       -- se calcula sola con dias_respuesta_reclamacion
    resolucion           TEXT          NULL,       -- qué se ha decidido y por qué
    tipo_resolucion      ENUM('reembolso', 'reenvio', 'sustitucion', 'compensacion', 'sin_accion') NULL,
    importe_compensacion DECIMAL(10,2) NULL,
    fecha_resolucion     DATETIME      NULL,
    registrado_por       INT           NULL,
    id_documento         INT           NULL,
    CONSTRAINT fk_reclamacion_cliente      FOREIGN KEY (id_cliente)      REFERENCES cliente (id_cliente),
    CONSTRAINT fk_reclamacion_pedido       FOREIGN KEY (id_pedido)       REFERENCES pedido (id_pedido),
    CONSTRAINT fk_reclamacion_paquete      FOREIGN KEY (id_paquete)      REFERENCES paquete (id_paquete),
    CONSTRAINT fk_reclamacion_producto     FOREIGN KEY (id_producto)     REFERENCES producto (id_producto),
    CONSTRAINT fk_reclamacion_departamento FOREIGN KEY (id_departamento) REFERENCES departamento (id_departamento),
    CONSTRAINT fk_reclamacion_asignado     FOREIGN KEY (asignado_a)      REFERENCES empleado (id_usuario),
    CONSTRAINT fk_reclamacion_registrado   FOREIGN KEY (registrado_por)  REFERENCES empleado (id_usuario),
    CONSTRAINT fk_reclamacion_documento    FOREIGN KEY (id_documento)    REFERENCES documento (id_documento),
    CONSTRAINT chk_reclamacion_cerrada CHECK (
        estado NOT IN ('resuelta', 'rechazada') OR (resolucion IS NOT NULL AND fecha_resolucion IS NOT NULL)),
    CONSTRAINT chk_reclamacion_resuelta CHECK (estado <> 'resuelta' OR tipo_resolucion IS NOT NULL),
    CONSTRAINT chk_reclamacion_compensacion CHECK (importe_compensacion IS NULL OR importe_compensacion >= 0),
    INDEX idx_reclamacion_estado (estado, prioridad),
    INDEX idx_reclamacion_departamento (id_departamento, estado)
) ENGINE=InnoDB;

-- Historial de una reclamación: cada comentario, cambio de estado, reasignación o contacto con el cliente
CREATE TABLE reclamacion_seguimiento (
    id_reclamacion_seguimiento INT AUTO_INCREMENT PRIMARY KEY,
    id_reclamacion       INT      NOT NULL,
    fecha                DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    id_usuario           INT      NULL,   -- quien lo hace (vacío si lo registra el sistema)
    tipo                 ENUM('comentario', 'cambio_estado', 'reasignacion', 'contacto_cliente') NOT NULL,
    estado_anterior      ENUM('abierta', 'en_curso', 'resuelta', 'rechazada') NULL,
    estado_nuevo         ENUM('abierta', 'en_curso', 'resuelta', 'rechazada') NULL,
    id_departamento      INT      NULL,   -- departamento al que se reasigna
    asignado_a           INT      NULL,   -- empleado al que se reasigna
    comentario           TEXT     NULL,
    visible_cliente      BOOLEAN  NOT NULL DEFAULT FALSE,   -- si el cliente puede verlo
    CONSTRAINT fk_recseg_reclamacion  FOREIGN KEY (id_reclamacion)  REFERENCES reclamacion (id_reclamacion),
    CONSTRAINT fk_recseg_usuario      FOREIGN KEY (id_usuario)      REFERENCES usuario (id_usuario),
    CONSTRAINT fk_recseg_departamento FOREIGN KEY (id_departamento) REFERENCES departamento (id_departamento),
    CONSTRAINT fk_recseg_asignado     FOREIGN KEY (asignado_a)      REFERENCES empleado (id_usuario),
    INDEX idx_recseg_reclamacion (id_reclamacion, fecha)
) ENGINE=InnoDB;

-- v11: buzón de Gmail de la EMPRESA (amason.empresa@gmail.com), por el que sale y entra todo el
-- correo externo. Cada empleado usa su etiqueta: amason.empresa+juan@gmail.com. Solo puede haber
-- uno activo. Su contraseña de aplicación NO se guarda aquí: va en los secretos de la API.
CREATE TABLE cuenta_correo (
    id_cuenta_correo        INT AUTO_INCREMENT PRIMARY KEY,
    email                   VARCHAR(150)  NOT NULL,
    email_base              VARCHAR(150) AS (IF(
                                LOWER(SUBSTRING_INDEX(TRIM(email), '@', -1)) IN ('gmail.com', 'googlemail.com'),
                                CONCAT(REPLACE(LOWER(SUBSTRING_INDEX(SUBSTRING_INDEX(TRIM(email), '@', 1), '+', 1)), '.', ''), '@gmail.com'),
                                LOWER(CONCAT(SUBSTRING_INDEX(SUBSTRING_INDEX(TRIM(email), '@', 1), '+', 1), '@',
                                             SUBSTRING_INDEX(TRIM(email), '@', -1))))) STORED,
    activa                  BOOLEAN       NOT NULL DEFAULT TRUE,
    activa_unica            TINYINT AS (IF(activa, 1, NULL)) STORED,   -- solo puede haber un buzón activo
    ultima_sincronizacion   DATETIME      NULL,        -- última revisión por IMAP
    ultimo_uid_imap         BIGINT        NULL,        -- último mensaje leído, para no repetir
    uid_validity_imap       BIGINT        NULL,        -- si Gmail lo cambia, los UID anteriores ya no valen
    UNIQUE KEY uq_cuenta_correo_email_base (email_base),
    UNIQUE KEY uq_cuenta_correo_activa (activa_unica),
    CONSTRAINT chk_cuenta_correo_formato CHECK (email LIKE '_%@_%._%' AND email NOT LIKE '%+%'),
    CONSTRAINT chk_cuenta_correo_no_amason CHECK (LOWER(TRIM(email)) NOT LIKE '%@amason.com')
) ENGINE=InnoDB;

-- Lista de confianza: direcciones de fuera de la empresa a las que se puede escribir
-- y cuyos correos se entregan. Las aprueba, rechaza o revoca quien tiene el permiso lista_confianza.
CREATE TABLE contacto_externo (
    id_contacto_externo INT AUTO_INCREMENT PRIMARY KEY,
    email               VARCHAR(150) NOT NULL,   -- tal como se escribió (en minúsculas)
    email_base          VARCHAR(150) AS (IF(     -- v11: la que se compara (misma regla que usuario.email_base)
                            LOWER(SUBSTRING_INDEX(TRIM(email), '@', -1)) IN ('gmail.com', 'googlemail.com'),
                            CONCAT(REPLACE(LOWER(SUBSTRING_INDEX(SUBSTRING_INDEX(TRIM(email), '@', 1), '+', 1)), '.', ''), '@gmail.com'),
                            LOWER(CONCAT(SUBSTRING_INDEX(SUBSTRING_INDEX(TRIM(email), '@', 1), '+', 1), '@',
                                         SUBSTRING_INDEX(TRIM(email), '@', -1))))) STORED,
    nombre              VARCHAR(150) NULL,
    origen              ENUM('correo_recibido', 'punto_recogida', 'cliente', 'manual', 'solicitud_empleado') NOT NULL,
    id_usuario          INT          NULL,   -- si es un punto de recogida u otro usuario de la app
    id_cliente          INT          NULL,   -- si es un cliente
    solicitado_por      INT          NULL,   -- v11: empleado que pidió añadirlo (origen 'solicitud_empleado')
    motivo              VARCHAR(255) NULL,   -- v11: por qué se pide, o por qué se rechaza / revoca
    estado              ENUM('pendiente', 'aprobado', 'rechazado', 'revocado') NOT NULL DEFAULT 'pendiente',
    fecha_alta          DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    revisado_por        INT          NULL,
    fecha_revision      DATETIME     NULL,
    UNIQUE KEY uq_contacto_email_base (email_base),
    CONSTRAINT fk_contacto_usuario   FOREIGN KEY (id_usuario)     REFERENCES usuario (id_usuario),
    CONSTRAINT fk_contacto_cliente   FOREIGN KEY (id_cliente)     REFERENCES cliente (id_cliente),
    CONSTRAINT fk_contacto_revisado  FOREIGN KEY (revisado_por)   REFERENCES empleado (id_usuario),
    CONSTRAINT fk_contacto_solicitado FOREIGN KEY (solicitado_por) REFERENCES empleado (id_usuario),
    CONSTRAINT chk_contacto_solicitud CHECK ((origen = 'solicitud_empleado') = (solicitado_por IS NOT NULL)),
    CONSTRAINT chk_contacto_no_amason CHECK (LOWER(TRIM(email)) NOT LIKE '%@amason.com'),
    INDEX idx_contacto_estado (estado)
) ENGINE=InnoDB;

-- Mensajes del correo.
--   interno:  chat entre cuentas amaSón; solo vive en la BD, nunca pasa por Gmail (v11)
--   saliente: un empleado escribe a contactos externos aprobados; sale por el buzón de empresa con su etiqueta
--   entrante: llega de fuera por IMAP
-- Un mensaje no mezcla destinatarios internos y externos: lo decide su sentido.
CREATE TABLE mensaje (
    id_mensaje          INT AUTO_INCREMENT PRIMARY KEY,
    sentido             ENUM('interno', 'saliente', 'entrante') NOT NULL,
    id_remitente        INT          NULL,   -- empleado que lo escribe (interno y saliente)
    id_contacto_externo INT          NULL,   -- remitente de fuera (entrante)
    asunto              VARCHAR(200) NOT NULL,
    cuerpo              TEXT,                -- el de fuera se muestra siempre como texto, nunca como HTML
    fecha               DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    borrador            BOOLEAN      NOT NULL DEFAULT FALSE,
    message_id          VARCHAR(255) NULL UNIQUE,   -- identificador del correo en Gmail, para no duplicarlo
    id_respuesta_a      INT          NULL,   -- v11: mensaje al que responde (hilos)
    carpeta_remitente   ENUM('enviados', 'archivados', 'papelera') NOT NULL DEFAULT 'enviados',   -- v11: dónde lo ve quien lo escribió
    CONSTRAINT fk_mensaje_remitente FOREIGN KEY (id_remitente)        REFERENCES usuario (id_usuario),
    CONSTRAINT fk_mensaje_contacto  FOREIGN KEY (id_contacto_externo) REFERENCES contacto_externo (id_contacto_externo),
    CONSTRAINT fk_mensaje_respuesta FOREIGN KEY (id_respuesta_a)      REFERENCES mensaje (id_mensaje),
    CONSTRAINT chk_mensaje_remitente CHECK (
        (sentido IN ('interno', 'saliente') AND id_remitente IS NOT NULL AND id_contacto_externo IS NULL) OR
        (sentido = 'entrante' AND id_contacto_externo IS NOT NULL)
    ),
    CONSTRAINT chk_mensaje_interno_sin_gmail CHECK (sentido <> 'interno' OR message_id IS NULL),
    INDEX idx_mensaje_remitente (id_remitente, carpeta_remitente)
) ENGINE=InnoDB;

-- Cada destinatario es un empleado O un contacto externo aprobado, nunca los dos.
--   interno:  solo cuentas amaSón       saliente: solo contactos aprobados       entrante: un empleado
CREATE TABLE mensaje_destinatario (
    id_mensaje_destinatario INT AUTO_INCREMENT PRIMARY KEY,
    id_mensaje              INT          NOT NULL,
    id_usuario              INT          NULL,
    id_contacto_externo     INT          NULL,
    direccion_envio         VARCHAR(150) NULL,   -- dirección usada: la cuenta amaSón, el correo del contacto o amason.empresa+etiqueta@gmail.com
    leido                   BOOLEAN      NOT NULL DEFAULT FALSE,
    carpeta                 ENUM('entrada', 'archivados', 'papelera') NOT NULL DEFAULT 'entrada',
    CONSTRAINT fk_destinatario_mensaje  FOREIGN KEY (id_mensaje)          REFERENCES mensaje (id_mensaje),
    CONSTRAINT fk_destinatario_usuario  FOREIGN KEY (id_usuario)          REFERENCES usuario (id_usuario),
    CONSTRAINT fk_destinatario_contacto FOREIGN KEY (id_contacto_externo) REFERENCES contacto_externo (id_contacto_externo),
    CONSTRAINT chk_destinatario_uno CHECK ((id_usuario IS NULL) <> (id_contacto_externo IS NULL))
) ENGINE=InnoDB;

-- Correos recibidos que no se pueden entregar todavía. Esperan aquí:
--   · si el remitente no está aprobado, hasta que se aprueba (se entregan) o se rechaza (se descartan);
--   · si llegaron sin etiqueta válida (id_destinatario vacío), hasta que administración elige a quién
--     entregarlos (sp_entregar_retenido).
CREATE TABLE mensaje_retenido (
    id_mensaje_retenido INT AUTO_INCREMENT PRIMARY KEY,
    id_cuenta_correo    INT          NOT NULL,   -- buzón de empresa que lo recibió
    id_contacto_externo INT          NOT NULL,   -- remitente
    id_destinatario     INT          NULL,       -- v11: empleado de la etiqueta; vacío = sin etiqueta válida
    direccion_para      VARCHAR(150) NOT NULL,   -- v11: dirección a la que escribió (amason.empresa+juan@gmail.com)
    asunto              VARCHAR(200) NOT NULL,
    cuerpo              TEXT,
    fecha_recepcion     DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    message_id          VARCHAR(255) NULL UNIQUE,
    estado              ENUM('retenido', 'entregado', 'descartado') NOT NULL DEFAULT 'retenido',
    id_mensaje          INT          NULL,   -- mensaje creado al entregarlo
    CONSTRAINT fk_retenido_cuenta   FOREIGN KEY (id_cuenta_correo)    REFERENCES cuenta_correo (id_cuenta_correo),
    CONSTRAINT fk_retenido_contacto FOREIGN KEY (id_contacto_externo) REFERENCES contacto_externo (id_contacto_externo),
    CONSTRAINT fk_retenido_destinatario FOREIGN KEY (id_destinatario) REFERENCES empleado (id_usuario),
    CONSTRAINT fk_retenido_mensaje  FOREIGN KEY (id_mensaje)          REFERENCES mensaje (id_mensaje),
    CONSTRAINT chk_retenido_entregado CHECK ((estado = 'entregado') = (id_mensaje IS NOT NULL)),
    INDEX idx_retenido_estado (estado, id_destinatario)
) ENGINE=InnoDB;

-- Peticiones a administración. La etiqueta permite filtrarlas por tipo.
CREATE TABLE solicitud (
    id_solicitud    INT AUTO_INCREMENT PRIMARY KEY,
    id_usuario      INT          NOT NULL,   -- quien la envía
    etiqueta        ENUM('presupuesto', 'cambio_datos', 'incidencia', 'otro') NOT NULL DEFAULT 'otro',
    asunto          VARCHAR(200) NOT NULL,
    mensaje         TEXT         NOT NULL,
    fecha           DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    estado          ENUM('enviada', 'en_curso', 'respondida') NOT NULL DEFAULT 'enviada',
    respuesta       TEXT         NULL,
    respondido_por  INT          NULL,
    fecha_respuesta DATETIME     NULL,
    CONSTRAINT fk_solicitud_usuario    FOREIGN KEY (id_usuario)     REFERENCES usuario (id_usuario),
    CONSTRAINT fk_solicitud_respondido FOREIGN KEY (respondido_por) REFERENCES empleado (id_usuario),
    INDEX idx_solicitud_etiqueta_estado (etiqueta, estado)
) ENGINE=InnoDB;

-- Ficheros adjuntos de un mensaje, un mensaje retenido o una solicitud (de uno solo)
CREATE TABLE adjunto (
    id_adjunto          INT AUTO_INCREMENT PRIMARY KEY,
    id_mensaje          INT          NULL,
    id_mensaje_retenido INT          NULL,
    id_solicitud        INT          NULL,
    nombre_fichero      VARCHAR(150) NOT NULL,
    ruta_fichero        VARCHAR(255) NOT NULL,
    tipo_mime           VARCHAR(100) NULL,
    tamano_bytes        BIGINT       NOT NULL,
    CONSTRAINT fk_adjunto_mensaje   FOREIGN KEY (id_mensaje)          REFERENCES mensaje (id_mensaje),
    CONSTRAINT fk_adjunto_retenido  FOREIGN KEY (id_mensaje_retenido) REFERENCES mensaje_retenido (id_mensaje_retenido),
    CONSTRAINT fk_adjunto_solicitud FOREIGN KEY (id_solicitud)        REFERENCES solicitud (id_solicitud),
    CONSTRAINT chk_adjunto_uno CHECK (
        (id_mensaje IS NOT NULL) + (id_mensaje_retenido IS NOT NULL) + (id_solicitud IS NOT NULL) = 1
    )
) ENGINE=InnoDB;

CREATE TABLE alerta (
    id_alerta  INT AUTO_INCREMENT PRIMARY KEY,
    id_usuario      INT NULL,   -- a quién avisa: una persona…
    id_departamento INT NULL,   -- …o un departamento entero (la ven todos sus miembros)
    tipo       ENUM('stock_bajo', 'factura_pendiente', 'cambio_datos', 'desvio_ruta',
                    'cambio_estado_paquete', 'pedido_cancelado', 'respuesta_solicitud',
                    'incidencia_paquete', 'paquete_sin_recoger', 'contacto_pendiente',
                    'reclamacion_nueva', 'reclamacion_vencida') NOT NULL,
    id_reclamacion  INT NULL,
    clave_texto VARCHAR(150) NULL,   -- clave del texto del aviso, para mostrarlo en el idioma de quien lo lee
    parametros  JSON         NULL,   -- valores que se ponen en el texto ({numero}, {producto}…)
    mensaje    VARCHAR(255) NOT NULL,   -- el aviso ya montado en el idioma del destinatario (o el de por defecto)
    id_paquete INT          NULL,
    fecha      DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    leida      BOOLEAN      NOT NULL DEFAULT FALSE,
    CONSTRAINT fk_alerta_usuario FOREIGN KEY (id_usuario) REFERENCES usuario (id_usuario),
    CONSTRAINT fk_alerta_paquete FOREIGN KEY (id_paquete) REFERENCES paquete (id_paquete),
    CONSTRAINT fk_alerta_departamento FOREIGN KEY (id_departamento) REFERENCES departamento (id_departamento),
    CONSTRAINT fk_alerta_reclamacion  FOREIGN KEY (id_reclamacion)  REFERENCES reclamacion (id_reclamacion),
    CONSTRAINT chk_alerta_destino CHECK ((id_usuario IS NULL) <> (id_departamento IS NULL)),
    INDEX idx_alerta_usuario_leida (id_usuario, leida)
) ENGINE=InnoDB;

-- Avisos por email pendientes de enviar (clientes sin cuenta, destinatarios de paquetes…).
-- La API los envía y marca el resultado
CREATE TABLE notificacion_email (
    id_notificacion_email INT AUTO_INCREMENT PRIMARY KEY,
    email_destino  VARCHAR(150) NOT NULL,
    id_idioma      INT          NULL,
    clave_texto    VARCHAR(150) NULL,
    parametros     JSON         NULL,
    asunto         VARCHAR(200) NOT NULL,
    cuerpo         TEXT         NOT NULL,
    id_paquete     INT          NULL,
    estado         ENUM('pendiente', 'enviada', 'error') NOT NULL DEFAULT 'pendiente',
    intentos       TINYINT      NOT NULL DEFAULT 0,
    error          VARCHAR(255) NULL,
    fecha_creacion DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    fecha_envio    DATETIME     NULL,
    CONSTRAINT fk_notificacion_paquete FOREIGN KEY (id_paquete) REFERENCES paquete (id_paquete),
    CONSTRAINT fk_notificacion_idioma  FOREIGN KEY (id_idioma)  REFERENCES idioma (id_idioma),
    INDEX idx_notificacion_estado (estado)
) ENGINE=InnoDB;

-- ---------------------------------------------------------------------
-- 8 · Informes, configuración y caja negra
-- ---------------------------------------------------------------------

CREATE TABLE informe (
    id_informe       INT AUTO_INCREMENT PRIMARY KEY,
    tipo             ENUM('historial_pedidos', 'historial_ventas') NOT NULL,
    fecha_inicio     DATE          NOT NULL,
    fecha_fin        DATE          NOT NULL,
    numero_pedidos   INT           NOT NULL DEFAULT 0,
    total_ventas     DECIMAL(12,2) NOT NULL DEFAULT 0,
    contenido        JSON          NULL,
    generado_por     INT           NOT NULL,
    fecha_generacion DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_informe_usuario FOREIGN KEY (generado_por) REFERENCES usuario (id_usuario),
    CONSTRAINT chk_informe_fechas CHECK (fecha_fin >= fecha_inicio)
) ENGINE=InnoDB;

CREATE TABLE configuracion (
    id_configuracion   INT AUTO_INCREMENT PRIMARY KEY,
    clave              VARCHAR(50)  NOT NULL UNIQUE,
    valor              VARCHAR(255) NOT NULL,
    descripcion        VARCHAR(255),
    modificado_por     INT          NULL,
    fecha_modificacion DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    CONSTRAINT fk_configuracion_usuario FOREIGN KEY (modificado_por) REFERENCES usuario (id_usuario)
) ENGINE=InnoDB;


-- ---------------------------------------------------------------------
-- 8 bis · Contenidos de la aplicación y manual de usuario (v10)
-- Todos los textos e imágenes que se muestran están aquí, para cambiarlos sin tocar el código.
-- ---------------------------------------------------------------------

-- Pantallas de la aplicación (web y Android), para agrupar sus textos e imágenes
CREATE TABLE pantalla (
    id_pantalla INT AUTO_INCREMENT PRIMARY KEY,
    codigo      VARCHAR(60)  NOT NULL UNIQUE,   -- inicio, seguimiento, carrito…
    nombre      VARCHAR(100) NOT NULL,
    area        ENUM('comun', 'publica', 'cliente', 'empresa', 'punto', 'repartidor', 'logistica', 'administracion') NOT NULL,
    plataforma  ENUM('web', 'android', 'ambas') NOT NULL DEFAULT 'ambas',
    ruta        VARCHAR(150) NULL,   -- dirección de la pantalla en la aplicación (/seguimiento)
    descripcion VARCHAR(255) NULL,
    orden       SMALLINT     NOT NULL DEFAULT 0
) ENGINE=InnoDB;

-- Cada texto de la aplicación, identificado por una clave (inicio.titulo, error.stock.insuficiente…)
CREATE TABLE texto (
    id_texto        INT AUTO_INCREMENT PRIMARY KEY,
    clave           VARCHAR(150) NOT NULL UNIQUE,
    id_pantalla     INT          NULL,   -- vacío si se usa en varias pantallas
    tipo            ENUM('titulo', 'subtitulo', 'parrafo', 'etiqueta', 'boton', 'enlace', 'menu', 'mensaje',
                         'error', 'ayuda', 'estado', 'aviso', 'email', 'otro') NOT NULL,
    descripcion     VARCHAR(255) NULL,   -- dónde sale y para qué, para quien lo edita o lo traduce
    longitud_maxima SMALLINT     NULL,   -- para que el texto quepa en su sitio
    editable        BOOLEAN      NOT NULL DEFAULT TRUE,   -- los textos técnicos se pueden bloquear
    activo          BOOLEAN      NOT NULL DEFAULT TRUE,
    CONSTRAINT fk_texto_pantalla FOREIGN KEY (id_pantalla) REFERENCES pantalla (id_pantalla),
    CONSTRAINT chk_texto_longitud CHECK (longitud_maxima IS NULL OR longitud_maxima > 0)
) ENGINE=InnoDB;

-- El texto en cada idioma. Puede llevar marcadores {nombre} que se rellenan al mostrarlo
CREATE TABLE texto_traduccion (
    id_texto           INT      NOT NULL,
    id_idioma          INT      NOT NULL,
    valor              TEXT     NOT NULL,
    revisado           BOOLEAN  NOT NULL DEFAULT FALSE,   -- si alguien ha comprobado la traducción
    modificado_por     INT      NULL,
    fecha_modificacion DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (id_texto, id_idioma),
    CONSTRAINT fk_textotrad_texto   FOREIGN KEY (id_texto)       REFERENCES texto (id_texto),
    CONSTRAINT fk_textotrad_idioma  FOREIGN KEY (id_idioma)      REFERENCES idioma (id_idioma),
    CONSTRAINT fk_textotrad_usuario FOREIGN KEY (modificado_por) REFERENCES usuario (id_usuario)
) ENGINE=InnoDB;

-- Cada imagen de la aplicación (logos, ilustraciones, iconos, fondos…) y las capturas del manual
CREATE TABLE imagen (
    id_imagen          INT AUTO_INCREMENT PRIMARY KEY,
    clave              VARCHAR(150) NOT NULL UNIQUE,   -- logo.principal, inicio.ilustracion…
    id_pantalla        INT          NULL,
    tipo               ENUM('logo', 'ilustracion', 'icono', 'fondo', 'foto', 'captura_manual', 'otro') NOT NULL,
    ruta_fichero       VARCHAR(255) NOT NULL,   -- versión común a todos los idiomas
    tipo_mime          VARCHAR(100) NOT NULL,
    ancho_px           INT          NULL,
    alto_px            INT          NULL,
    tamano_bytes       BIGINT       NULL,
    activa             BOOLEAN      NOT NULL DEFAULT TRUE,
    subido_por         INT          NULL,
    fecha_subida       DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    fecha_modificacion DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    CONSTRAINT fk_imagen_pantalla FOREIGN KEY (id_pantalla) REFERENCES pantalla (id_pantalla),
    CONSTRAINT fk_imagen_usuario  FOREIGN KEY (subido_por)  REFERENCES usuario (id_usuario),
    CONSTRAINT chk_imagen_medidas CHECK ((ancho_px IS NULL OR ancho_px > 0) AND (alto_px IS NULL OR alto_px > 0))
) ENGINE=InnoDB;

-- Lo que cambia de una imagen según el idioma: texto alternativo, pie y, si hace falta, otra versión
-- (por ejemplo, una captura de pantalla con los textos en inglés)
CREATE TABLE imagen_traduccion (
    id_imagen          INT          NOT NULL,
    id_idioma          INT          NOT NULL,
    texto_alternativo  VARCHAR(255) NOT NULL,   -- accesibilidad
    pie                VARCHAR(255) NULL,       -- pie de imagen (sobre todo en el manual)
    ruta_fichero       VARCHAR(255) NULL,       -- versión de la imagen en este idioma, si es distinta
    modificado_por     INT          NULL,
    fecha_modificacion DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (id_imagen, id_idioma),
    CONSTRAINT fk_imagentrad_imagen  FOREIGN KEY (id_imagen)      REFERENCES imagen (id_imagen),
    CONSTRAINT fk_imagentrad_idioma  FOREIGN KEY (id_idioma)      REFERENCES idioma (id_idioma),
    CONSTRAINT fk_imagentrad_usuario FOREIGN KEY (modificado_por) REFERENCES usuario (id_usuario)
) ENGINE=InnoDB;

-- Historial de cambios de textos e imágenes, para saber quién cambió qué y poder volver atrás
CREATE TABLE contenido_historial (
    id_contenido_historial BIGINT AUTO_INCREMENT PRIMARY KEY,
    id_texto       INT      NULL,
    id_imagen      INT      NULL,
    id_idioma      INT      NULL,   -- vacío si el cambio no depende del idioma (fichero común de una imagen)
    campo          VARCHAR(50) NOT NULL,   -- valor, ruta_fichero, texto_alternativo…
    valor_anterior TEXT     NULL,
    valor_nuevo    TEXT     NULL,
    id_usuario     INT      NULL,
    fecha          DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_conthist_texto   FOREIGN KEY (id_texto)   REFERENCES texto (id_texto),
    CONSTRAINT fk_conthist_imagen  FOREIGN KEY (id_imagen)  REFERENCES imagen (id_imagen),
    CONSTRAINT fk_conthist_idioma  FOREIGN KEY (id_idioma)  REFERENCES idioma (id_idioma),
    CONSTRAINT fk_conthist_usuario FOREIGN KEY (id_usuario) REFERENCES usuario (id_usuario),
    CONSTRAINT chk_conthist_uno CHECK ((id_texto IS NULL) <> (id_imagen IS NULL)),
    INDEX idx_conthist_fecha (fecha)
) ENGINE=InnoDB;

-- Manual de usuario: secciones en árbol (capítulos y apartados), cada una sobre un área o una pantalla
CREATE TABLE manual_seccion (
    id_manual_seccion  INT AUTO_INCREMENT PRIMARY KEY,
    id_seccion_padre   INT          NULL,   -- vacío en los capítulos principales
    codigo             VARCHAR(80)  NOT NULL UNIQUE,
    orden              SMALLINT     NOT NULL DEFAULT 1,
    area               ENUM('general', 'publica', 'cliente', 'empresa', 'punto', 'repartidor', 'logistica',
                            'administracion', 'gestion_contenidos') NOT NULL,
    plataforma         ENUM('web', 'android', 'ambas') NOT NULL DEFAULT 'ambas',
    id_pantalla        INT          NULL,   -- pantalla que explica, si es una sola
    publicada          BOOLEAN      NOT NULL DEFAULT FALSE,
    fecha_modificacion DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    CONSTRAINT fk_manual_padre    FOREIGN KEY (id_seccion_padre) REFERENCES manual_seccion (id_manual_seccion),
    CONSTRAINT fk_manual_pantalla FOREIGN KEY (id_pantalla)      REFERENCES pantalla (id_pantalla),
    INDEX idx_manual_padre_orden (id_seccion_padre, orden)
) ENGINE=InnoDB;

-- Título y contenido de cada sección en cada idioma (el contenido va en Markdown)
CREATE TABLE manual_seccion_traduccion (
    id_manual_seccion  INT          NOT NULL,
    id_idioma          INT          NOT NULL,
    titulo             VARCHAR(200) NOT NULL,
    resumen            VARCHAR(255) NULL,
    contenido          MEDIUMTEXT   NOT NULL,
    revisado           BOOLEAN      NOT NULL DEFAULT FALSE,
    modificado_por     INT          NULL,
    fecha_modificacion DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
    PRIMARY KEY (id_manual_seccion, id_idioma),
    CONSTRAINT fk_manualtrad_seccion FOREIGN KEY (id_manual_seccion) REFERENCES manual_seccion (id_manual_seccion),
    CONSTRAINT fk_manualtrad_idioma  FOREIGN KEY (id_idioma)         REFERENCES idioma (id_idioma),
    CONSTRAINT fk_manualtrad_usuario FOREIGN KEY (modificado_por)    REFERENCES usuario (id_usuario)
) ENGINE=InnoDB;

-- Capturas e imágenes de cada sección del manual, en orden (el pie va en imagen_traduccion)
CREATE TABLE manual_seccion_imagen (
    id_manual_seccion INT      NOT NULL,
    id_imagen         INT      NOT NULL,
    orden             SMALLINT NOT NULL DEFAULT 1,
    PRIMARY KEY (id_manual_seccion, id_imagen),
    CONSTRAINT fk_manualimg_seccion FOREIGN KEY (id_manual_seccion) REFERENCES manual_seccion (id_manual_seccion),
    CONSTRAINT fk_manualimg_imagen  FOREIGN KEY (id_imagen)         REFERENCES imagen (id_imagen)
) ENGINE=InnoDB;

-- Versiones publicadas del manual (por ejemplo, el PDF generado en cada idioma)
CREATE TABLE manual_version (
    id_manual_version INT AUTO_INCREMENT PRIMARY KEY,
    id_idioma         INT          NOT NULL,
    version           VARCHAR(20)  NOT NULL,   -- 1.0, 1.1…
    fecha_publicacion DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    ruta_fichero      VARCHAR(255) NULL,       -- PDF exportado
    notas             TEXT         NULL,       -- qué ha cambiado
    publicado_por     INT          NULL,
    UNIQUE KEY uq_manual_version (id_idioma, version),
    CONSTRAINT fk_manualver_idioma  FOREIGN KEY (id_idioma)     REFERENCES idioma (id_idioma),
    CONSTRAINT fk_manualver_usuario FOREIGN KEY (publicado_por) REFERENCES usuario (id_usuario)
) ENGINE=InnoDB;

-- Caja negra: también registra los accesos a documentos (tabla_afectada = 'documento')
CREATE TABLE registro_actividad (
    id_registro    BIGINT AUTO_INCREMENT PRIMARY KEY,
    id_usuario     INT         NULL,   -- vacío en las acciones automáticas del sistema
    accion         VARCHAR(50) NOT NULL,
    tabla_afectada VARCHAR(50),
    id_afectado    BIGINT,
    detalle        TEXT,
    resultado      ENUM('correcto', 'error') NOT NULL DEFAULT 'correcto',
    fecha          DATETIME    NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT fk_registro_usuario FOREIGN KEY (id_usuario) REFERENCES usuario (id_usuario),
    INDEX idx_registro_fecha (fecha)
) ENGINE=InnoDB;

-- Ajustes que deben existir desde el principio
INSERT INTO configuracion (clave, valor, descripcion) VALUES
    ('distancia_desvio_km',   '5',  'Distancia máxima de desvío de una ruta, en km'),
    ('dias_entrega',          '3',  'Días de entrega de un paquete'),
    ('iva_general',           '21', 'IVA general, en %'),
    ('sepa_iban',             '',   'IBAN de amaSón donde se cobran los recibos de las empresas'),
    ('sepa_identificador',    '',   'Identificador de acreedor SEPA de amaSón; lo da el banco'),
    ('minutos_revision_imap', '1',  'Cada cuántos minutos se revisan las cuentas de correo por IMAP'),
    ('coste_envio_domicilio', '4.95', 'Coste de envío a domicilio, en euros'),
    ('coste_envio_punto',     '2.95', 'Coste de envío a un punto de recogida, en euros'),
    ('dias_plazo_recogida',   '7',  'Días que un paquete espera en un punto antes de avisar a logística'),
    ('hora_inicio_reparto',   '08:00', 'Hora a la que empiezan las rutas'),
    ('intentos_login_maximos','5',  'Inicios de sesión fallidos seguidos antes de bloquear la cuenta'),
    ('minutos_bloqueo_login', '15', 'Minutos que dura el bloqueo tras demasiados intentos'),
    ('departamento_alertas_stock',    'Compras',        'Departamento que recibe las alertas de stock bajo'),
    ('departamento_alertas_facturas', 'Contabilidad',   'Departamento que recibe las alertas de facturas vencidas'),
    ('departamento_alertas_datos',    'Administración', 'Departamento que recibe las alertas de cambios de datos'),
    ('departamento_alertas_reparto',  'Logística',      'Departamento que recibe las alertas de reparto e incidencias'),
    ('departamento_alertas_correo',   'Administración', 'Departamento que recibe los contactos externos pendientes'),
    ('dias_respuesta_reclamacion',    '15', 'Días que hay para resolver una reclamación');

-- Permisos del correo (los asigna el administrador)
INSERT INTO permiso (codigo, modulo, descripcion) VALUES
    ('correo_externo',   'correo', 'Escribir correos a contactos externos aprobados'),
    ('lista_confianza',  'correo', 'Aprobar, rechazar y revocar contactos externos de la lista de confianza'),
    ('gestionar_contenidos', 'contenidos', 'Editar los textos e imágenes de la aplicación'),
    ('gestionar_manual',     'contenidos', 'Editar y publicar el manual de usuario');

-- v11: departamentos y roles iniciales. Los nombres de los roles son los que usa la API
-- (claim de rol en el login). Los departamentos coinciden con los de la configuración de alertas.
INSERT INTO departamento (nombre, descripcion) VALUES
    ('Dirección',      'Dirección de la empresa'),
    ('Administración', 'Administración: cuentas, lista de confianza del correo y datos'),
    ('Logística',      'Equipo y jefatura de logística'),
    ('Reparto',        'Repartidores'),
    ('Compras',        'Compras a proveedores y stock'),
    ('Contabilidad',   'Facturas y pagos');

INSERT INTO rol (nombre, descripcion, id_departamento, es_de_sistema)
SELECT v.nombre, v.descripcion, d.id_departamento, TRUE
FROM (
    SELECT 'Ceo' AS nombre, 'Director general' AS descripcion, 'Dirección' AS departamento
    UNION ALL SELECT 'JefeAdministracion', 'Jefe de administración: gestiona cuentas y la lista de confianza', 'Administración'
    UNION ALL SELECT 'JefeLogistica', 'Jefe de logística', 'Logística'
    UNION ALL SELECT 'Logistica', 'Equipo de logística', 'Logística'
    UNION ALL SELECT 'Repartidor', 'Repartidor', 'Reparto'
    UNION ALL SELECT 'PuntoRecogida', 'Punto de recogida colaborador (entra con su correo personal)', NULL
    UNION ALL SELECT 'Cliente', 'Cliente de la tienda', NULL
) v
LEFT JOIN departamento d ON d.nombre = v.departamento;

-- Plantilla de permisos del correo por rol (los permisos reales los asigna el administrador en usuario_permiso)
INSERT INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT r.id_rol, p.id_permiso, 'total'
FROM rol r JOIN permiso p
  ON (r.nombre = 'JefeAdministracion' AND p.codigo IN ('lista_confianza', 'correo_externo'))
  OR (r.nombre = 'Ceo' AND p.codigo = 'correo_externo');

-- v11: el buzón de empresa por el que sale y entra todo el correo externo
INSERT INTO cuenta_correo (email) VALUES ('amason.empresa@gmail.com');

-- ---------------------------------------------------------------------
-- 9 · Reglas que no se pueden expresar con CHECK
-- ---------------------------------------------------------------------

DELIMITER //

-- Dirección limpia para comparar: sin "+lo que sea", en minúsculas y, en Gmail, sin puntos
-- (J.Uan+ventas@Gmail.com -> juan@gmail.com). Es la misma regla que las columnas email_base.
CREATE FUNCTION fn_correo_base(p_email VARCHAR(150))
RETURNS VARCHAR(150) DETERMINISTIC
BEGIN
    DECLARE v_usuario VARCHAR(150) DEFAULT LOWER(SUBSTRING_INDEX(SUBSTRING_INDEX(TRIM(p_email), '@', 1), '+', 1));
    DECLARE v_dominio VARCHAR(150) DEFAULT LOWER(SUBSTRING_INDEX(TRIM(p_email), '@', -1));
    IF p_email IS NULL THEN
        RETURN NULL;
    END IF;
    IF v_dominio IN ('gmail.com', 'googlemail.com') THEN
        RETURN CONCAT(REPLACE(v_usuario, '.', ''), '@gmail.com');
    END IF;
    RETURN CONCAT(v_usuario, '@', v_dominio);
END//

-- v11: ¿tiene el usuario este permiso asignado por el administrador?
CREATE FUNCTION fn_tiene_permiso(p_id_usuario INT, p_codigo VARCHAR(50))
RETURNS BOOLEAN READS SQL DATA
BEGIN
    RETURN EXISTS (SELECT 1 FROM usuario_permiso up JOIN permiso p ON p.id_permiso = up.id_permiso
                   WHERE up.id_usuario = p_id_usuario AND p.codigo = p_codigo);
END//

-- v11: ¿es una cuenta amaSón activa? (empleado con usuario@amason.com). Son las que usan el correo interno
CREATE FUNCTION fn_es_cuenta_amason_activa(p_id_usuario INT)
RETURNS BOOLEAN READS SQL DATA
BEGIN
    RETURN EXISTS (SELECT 1 FROM usuario u JOIN empleado e ON e.id_usuario = u.id_usuario
                   WHERE u.id_usuario = p_id_usuario AND u.activo = TRUE AND u.tipo_email = 'corporativo');
END//

-- v11: ¿puede escribir fuera y recibir correo de fuera? (cuenta amaSón activa con el permiso correo_externo)
CREATE FUNCTION fn_puede_correo_externo(p_id_usuario INT)
RETURNS BOOLEAN READS SQL DATA
BEGIN
    RETURN fn_es_cuenta_amason_activa(p_id_usuario) AND fn_tiene_permiso(p_id_usuario, 'correo_externo');
END//

-- v11: dirección con la que un empleado escribe fuera y a la que le responden: el buzón de empresa
-- con su etiqueta (amason.empresa+juan@gmail.com). NULL si no tiene etiqueta o no hay buzón activo.
CREATE FUNCTION fn_direccion_externa(p_id_usuario INT)
RETURNS VARCHAR(150) READS SQL DATA
BEGIN
    DECLARE v_buzon VARCHAR(150) DEFAULT (SELECT email FROM cuenta_correo WHERE activa = TRUE LIMIT 1);
    DECLARE v_etiqueta VARCHAR(64) DEFAULT (SELECT etiqueta_correo FROM usuario WHERE id_usuario = p_id_usuario);
    IF v_buzon IS NULL OR v_etiqueta IS NULL THEN
        RETURN NULL;
    END IF;
    RETURN CONCAT(SUBSTRING_INDEX(v_buzon, '@', 1), '+', v_etiqueta, '@', SUBSTRING_INDEX(v_buzon, '@', -1));
END//

-- v11: el buzón de empresa no puede ser el correo de un usuario ni de un contacto, y no cambia de dirección
-- (las etiquetas de los correos ya enviados apuntan a él): para cambiarlo, se desactiva y se crea otro.
CREATE TRIGGER trg_cuenta_correo_ins BEFORE INSERT ON cuenta_correo
FOR EACH ROW
BEGIN
    SET NEW.email = LOWER(TRIM(NEW.email));
    IF EXISTS (SELECT 1 FROM usuario WHERE email_base = fn_correo_base(NEW.email))
       OR EXISTS (SELECT 1 FROM contacto_externo WHERE email_base = fn_correo_base(NEW.email)) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.buzon_ya_usado';
    END IF;
END//

CREATE TRIGGER trg_cuenta_correo_upd BEFORE UPDATE ON cuenta_correo
FOR EACH ROW
BEGIN
    IF NOT (LOWER(TRIM(NEW.email)) <=> OLD.email) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.buzon_no_cambia';
    END IF;
END//

-- v11: al crear una cuenta
--   · solo las cuentas amaSón (corporativo) usan @amason.com, y todas lo usan;
--   · la etiqueta sale sola de la cuenta amaSón (juan@amason.com -> "juan") y no puede estar usada;
--   · las cuentas amaSón las crea el admin: empiezan validadas y con contraseña provisional.
CREATE TRIGGER trg_usuario_ins BEFORE INSERT ON usuario
FOR EACH ROW
BEGIN
    SET NEW.email = LOWER(TRIM(NEW.email));
    IF NEW.email IS NOT NULL AND (NEW.tipo_email = 'corporativo') <> (NEW.email LIKE '%@amason.com') THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.usuario.dominio_amason';
    END IF;
    IF NEW.tipo_email = 'corporativo' THEN
        SET NEW.etiqueta_correo = SUBSTRING_INDEX(NEW.email, '@', 1);
        IF NOT (NEW.etiqueta_correo REGEXP '^[a-z0-9]([a-z0-9._-]{0,62}[a-z0-9])?$') THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.usuario.etiqueta_no_valida';
        END IF;
        IF EXISTS (SELECT 1 FROM usuario WHERE etiqueta_correo = NEW.etiqueta_correo) THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.usuario.etiqueta_usada';
        END IF;
        SET NEW.validado = TRUE;
        SET NEW.debe_cambiar_password = TRUE;
    ELSE
        SET NEW.etiqueta_correo = NULL;
    END IF;
    IF NEW.sello_seguridad IS NULL THEN
        SET NEW.sello_seguridad = UUID();
    END IF;
END//

-- Al modificar una cuenta
CREATE TRIGGER trg_usuario_upd BEFORE UPDATE ON usuario
FOR EACH ROW
BEGIN
    DECLARE v_maximo  INT;
    DECLARE v_minutos INT;
    SET NEW.email = LOWER(TRIM(NEW.email));

    -- Un correo corporativo solo lo puede tener un empleado
    IF NEW.tipo_email = 'corporativo'
       AND NOT EXISTS (SELECT 1 FROM empleado WHERE id_usuario = NEW.id_usuario) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.usuario.correo_corporativo_solo_empleados';
    END IF;
    -- v11: la cuenta amaSón y su etiqueta no cambian nunca (las respuestas llegarían a otra persona)
    IF (OLD.tipo_email = 'corporativo' OR NEW.tipo_email = 'corporativo')
       AND NOT (NEW.email <=> OLD.email AND NEW.tipo_email <=> OLD.tipo_email) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.usuario.cuenta_amason_no_cambia';
    END IF;
    IF NOT (NEW.etiqueta_correo <=> OLD.etiqueta_correo) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.usuario.etiqueta_no_cambia';
    END IF;
    IF NEW.email IS NOT NULL AND (NEW.tipo_email = 'corporativo') <> (NEW.email LIKE '%@amason.com') THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.usuario.dominio_amason';
    END IF;
    -- Si cambia el buzón personal, la cuenta deja de estar validada
    IF NOT (fn_correo_base(NEW.email) <=> OLD.email_base) THEN
        SET NEW.validado = FALSE;
    END IF;
    -- v11: bloqueo tras demasiados intentos fallidos seguidos, con los valores de configuracion
    IF NEW.intentos_fallidos > OLD.intentos_fallidos THEN
        SET v_maximo  = COALESCE((SELECT CAST(valor AS UNSIGNED) FROM configuracion WHERE clave = 'intentos_login_maximos'), 5);
        SET v_minutos = COALESCE((SELECT CAST(valor AS UNSIGNED) FROM configuracion WHERE clave = 'minutos_bloqueo_login'), 15);
        IF NEW.intentos_fallidos >= v_maximo THEN
            SET NEW.bloqueado_hasta = NOW() + INTERVAL v_minutos MINUTE;
            SET NEW.intentos_fallidos = 0;
        END IF;
    END IF;
    -- v11: al cambiar la contraseña cambia el sello de seguridad (si la API no lo ha cambiado ya),
    -- así se cierran las sesiones abiertas con la contraseña anterior
    IF NOT (NEW.password_hash <=> OLD.password_hash) AND NEW.sello_seguridad <=> OLD.sello_seguridad THEN
        SET NEW.sello_seguridad = UUID();
    END IF;
END//

-- v11: una cuenta amaSón no se borra (se desactiva): su etiqueta queda reservada para siempre
CREATE TRIGGER trg_usuario_del BEFORE DELETE ON usuario
FOR EACH ROW
BEGIN
    IF OLD.etiqueta_correo IS NOT NULL THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.usuario.cuenta_amason_no_se_borra';
    END IF;
END//

-- v11: todos los empleados (también los repartidores) tienen cuenta amaSón
CREATE TRIGGER trg_empleado_ins BEFORE INSERT ON empleado
FOR EACH ROW
BEGIN
    IF NOT EXISTS (SELECT 1 FROM usuario WHERE id_usuario = NEW.id_usuario AND tipo_email = 'corporativo') THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.empleado.requiere_cuenta_amason';
    END IF;
END//

-- Clientes y puntos de recogida usan siempre su correo personal
CREATE TRIGGER trg_cliente_tipo_email BEFORE INSERT ON cliente
FOR EACH ROW
BEGIN
    IF NEW.id_usuario IS NOT NULL
       AND (SELECT tipo_email FROM usuario WHERE id_usuario = NEW.id_usuario) = 'corporativo' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.cliente.correo_corporativo';
    END IF;
END//

CREATE TRIGGER trg_punto_tipo_email BEFORE INSERT ON punto_colaborador
FOR EACH ROW
BEGIN
    IF (SELECT tipo_email FROM usuario WHERE id_usuario = NEW.id_usuario) = 'corporativo' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.punto.correo_personal';
    END IF;
END//

-- Al aprobar un punto de recogida, su cuenta queda validada (v11: ya puede entrar) y se propone
-- automáticamente para la lista de confianza. Si se rechaza, la cuenta queda sin validar.
CREATE TRIGGER trg_punto_propuesta_lista AFTER UPDATE ON punto_colaborador
FOR EACH ROW
BEGIN
    DECLARE v_email VARCHAR(150);
    IF NEW.estado <> OLD.estado THEN
        UPDATE usuario SET validado = (NEW.estado = 'aprobada') WHERE id_usuario = NEW.id_usuario;
    END IF;
    IF NEW.estado = 'aprobada' AND OLD.estado <> 'aprobada' THEN
        SET v_email = (SELECT email FROM usuario WHERE id_usuario = NEW.id_usuario);
        IF v_email IS NOT NULL
           AND NOT EXISTS (SELECT 1 FROM contacto_externo WHERE email_base = fn_correo_base(v_email)) THEN
            INSERT INTO contacto_externo (email, nombre, origen, id_usuario)
            VALUES (v_email, NEW.nombre_comercial, 'punto_recogida', NEW.id_usuario);
        END IF;
    END IF;
END//

-- v11: direcciones que no pueden ser un contacto externo
CREATE PROCEDURE sp_validar_email_contacto(IN p_email VARCHAR(150))
BEGIN
    IF p_email IS NULL OR p_email NOT LIKE '_%@_%._%' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.email_no_valido';
    END IF;
    -- @amason.com no es un dominio real: nunca se escribe ahí por Gmail
    IF LOWER(TRIM(p_email)) LIKE '%@amason.com' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.contacto_amason';
    END IF;
    IF EXISTS (SELECT 1 FROM cuenta_correo WHERE email_base = fn_correo_base(p_email)) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.contacto_es_cuenta_empresa';
    END IF;
    IF EXISTS (SELECT 1 FROM usuario u JOIN empleado e ON e.id_usuario = u.id_usuario
               WHERE u.email_base = fn_correo_base(p_email)) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.contacto_es_empleado';
    END IF;
END//

-- Contactos externos: el email se guarda en minúsculas y se comprueba; aprobar / rechazar / revocar
-- exige saber quién lo hace, y (v11) que tenga el permiso lista_confianza
CREATE TRIGGER trg_contacto_ins BEFORE INSERT ON contacto_externo
FOR EACH ROW
BEGIN
    SET NEW.email = LOWER(TRIM(NEW.email));
    CALL sp_validar_email_contacto(NEW.email);
    IF NEW.estado <> 'pendiente' THEN
        IF NEW.revisado_por IS NULL THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.falta_revisor';
        END IF;
        IF NOT fn_tiene_permiso(NEW.revisado_por, 'lista_confianza') THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.revisor_sin_permiso';
        END IF;
        SET NEW.fecha_revision = NOW();
    END IF;
END//

CREATE TRIGGER trg_contacto_upd BEFORE UPDATE ON contacto_externo
FOR EACH ROW
BEGIN
    SET NEW.email = LOWER(TRIM(NEW.email));
    IF NOT (NEW.email <=> OLD.email) THEN
        CALL sp_validar_email_contacto(NEW.email);
    END IF;
    IF NEW.estado <> OLD.estado THEN
        IF NEW.revisado_por IS NULL THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.falta_revisor';
        END IF;
        IF NOT fn_tiene_permiso(NEW.revisado_por, 'lista_confianza') THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.revisor_sin_permiso';
        END IF;
        IF NEW.estado = 'revocado' AND OLD.estado <> 'aprobado' THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.revocar_solo_aprobado';
        END IF;
        SET NEW.fecha_revision = NOW();
    END IF;
END//

-- v11: entrega un correo retenido a un empleado: crea el mensaje entrante y le pasa los adjuntos.
-- La usa el trigger al aprobar un contacto, y administración para los que llegaron sin etiqueta.
-- Lo que llega no pasa por la lista de confianza: basta con que el remitente no esté rechazado.
-- Comprueba todo antes de escribir nada.
CREATE PROCEDURE sp_entregar_retenido(IN p_id_retenido INT, IN p_id_destinatario INT)
BEGIN
    DECLARE v_id_mensaje INT;
    IF NOT EXISTS (SELECT 1 FROM mensaje_retenido WHERE id_mensaje_retenido = p_id_retenido AND estado = 'retenido') THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.retenido_no_pendiente';
    END IF;
    IF NOT EXISTS (SELECT 1 FROM mensaje_retenido r JOIN contacto_externo c ON c.id_contacto_externo = r.id_contacto_externo
                   WHERE r.id_mensaje_retenido = p_id_retenido AND c.estado <> 'rechazado') THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.remitente_rechazado';
    END IF;
    IF NOT fn_puede_correo_externo(p_id_destinatario) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.destinatario_sin_correo_externo';
    END IF;

    INSERT INTO mensaje (sentido, id_contacto_externo, asunto, cuerpo, fecha, message_id)
        SELECT 'entrante', id_contacto_externo, asunto, cuerpo, fecha_recepcion, message_id
        FROM mensaje_retenido WHERE id_mensaje_retenido = p_id_retenido;
    SET v_id_mensaje = LAST_INSERT_ID();
    INSERT INTO mensaje_destinatario (id_mensaje, id_usuario) VALUES (v_id_mensaje, p_id_destinatario);
    UPDATE adjunto SET id_mensaje = v_id_mensaje, id_mensaje_retenido = NULL
        WHERE id_mensaje_retenido = p_id_retenido;
    UPDATE mensaje_retenido SET estado = 'entregado', id_mensaje = v_id_mensaje, id_destinatario = p_id_destinatario
        WHERE id_mensaje_retenido = p_id_retenido;
END//

-- Al aprobar un contacto se entregan sus mensajes retenidos que tienen destinatario (v11: los que
-- llegaron sin etiqueta los reparte administración); al rechazarlo se descartan
CREATE TRIGGER trg_contacto_entregar_retenidos AFTER UPDATE ON contacto_externo
FOR EACH ROW
BEGIN
    DECLARE v_fin BOOLEAN DEFAULT FALSE;
    DECLARE v_id_retenido INT;
    DECLARE v_id_destinatario INT;
    DECLARE c_retenidos CURSOR FOR
        SELECT id_mensaje_retenido, id_destinatario
        FROM mensaje_retenido
        WHERE id_contacto_externo = NEW.id_contacto_externo AND estado = 'retenido' AND id_destinatario IS NOT NULL;
    DECLARE CONTINUE HANDLER FOR NOT FOUND SET v_fin = TRUE;

    IF NEW.estado = 'aprobado' AND OLD.estado <> 'aprobado' THEN
        OPEN c_retenidos;
        bucle: LOOP
            FETCH c_retenidos INTO v_id_retenido, v_id_destinatario;
            IF v_fin THEN LEAVE bucle; END IF;
            IF fn_puede_correo_externo(v_id_destinatario) THEN
                CALL sp_entregar_retenido(v_id_retenido, v_id_destinatario);
            ELSE
                -- ese empleado ya no puede recibir correo de fuera: lo reparte administración
                UPDATE mensaje_retenido SET id_destinatario = NULL WHERE id_mensaje_retenido = v_id_retenido;
            END IF;
        END LOOP;
        CLOSE c_retenidos;
    ELSEIF NEW.estado = 'rechazado' AND OLD.estado <> 'rechazado' THEN
        UPDATE mensaje_retenido SET estado = 'descartado'
            WHERE id_contacto_externo = NEW.id_contacto_externo AND estado = 'retenido';
    END IF;
END//

-- ---------------------------------------------------------------------
-- Estados del paquete: solo cambian registrando un evento de seguimiento (al escanear el QR)
--   en_preparacion -> enviado -> en_reparto -> entregado                        (a domicilio)
--   en_preparacion -> enviado -> en_reparto -> en_punto_recogida -> entregado   (en un punto)
--   cancelado: desde cualquier estado antes de entregado
--   devuelto:  desde entregado (devolución) o desde en_punto_recogida (nadie lo recogió)
-- ---------------------------------------------------------------------

CREATE FUNCTION fn_transicion_valida(p_actual VARCHAR(20), p_nuevo VARCHAR(20), p_tipo_entrega VARCHAR(20))
RETURNS BOOLEAN DETERMINISTIC
BEGIN
    RETURN CASE p_nuevo
        WHEN 'enviado'           THEN p_actual = 'en_preparacion'
        WHEN 'en_reparto'        THEN p_actual = 'enviado'
        WHEN 'en_punto_recogida' THEN p_actual = 'en_reparto' AND p_tipo_entrega = 'punto_recogida'
        WHEN 'entregado'         THEN (p_actual = 'en_reparto' AND p_tipo_entrega = 'domicilio')
                                   OR p_actual = 'en_punto_recogida'
        WHEN 'cancelado'         THEN p_actual IN ('en_preparacion', 'enviado', 'en_reparto', 'en_punto_recogida')
        WHEN 'devuelto'          THEN p_actual IN ('entregado', 'en_punto_recogida')
        ELSE FALSE
    END;
END//

-- Al crear un paquete se registra su primer evento
CREATE TRIGGER trg_paquete_primer_evento AFTER INSERT ON paquete
FOR EACH ROW
BEGIN
    INSERT INTO evento_seguimiento (id_paquete, estado, origen) VALUES (NEW.id_paquete, NEW.estado, 'sistema');
END//

-- El estado no se puede cambiar a mano: solo a través de un evento
CREATE TRIGGER trg_paquete_estado_upd BEFORE UPDATE ON paquete
FOR EACH ROW
BEGIN
    IF NEW.estado <> OLD.estado AND @cambio_por_evento IS NULL THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.paquete.estado_solo_por_qr';
    END IF;
END//

-- Antes de registrar un evento se comprueba que el cambio de estado es posible
CREATE TRIGGER trg_evento_validar BEFORE INSERT ON evento_seguimiento
FOR EACH ROW
BEGIN
    DECLARE v_actual VARCHAR(20);
    DECLARE v_tipo_entrega VARCHAR(20);
    DECLARE v_punto INT;
    DECLARE v_dni VARCHAR(9);
    DECLARE v_firma VARCHAR(255);

    SELECT estado, tipo_entrega, id_punto, dni_receptor, firma_url
      INTO v_actual, v_tipo_entrega, v_punto, v_dni, v_firma
      FROM paquete WHERE id_paquete = NEW.id_paquete;

    IF NEW.estado = v_actual THEN
        -- Solo se admite repetir el estado en el primer evento del paquete
        IF EXISTS (SELECT 1 FROM evento_seguimiento WHERE id_paquete = NEW.id_paquete) THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.paquete.mismo_estado';
        END IF;
    ELSEIF NOT fn_transicion_valida(v_actual, NEW.estado, v_tipo_entrega) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.paquete.transicion_no_valida';
    END IF;

    -- Llega al punto de recogida: si lo escanea un punto, tiene que ser el suyo
    IF NEW.estado = 'en_punto_recogida' AND NEW.id_usuario IS NOT NULL
       AND EXISTS (SELECT 1 FROM punto_colaborador WHERE id_usuario = NEW.id_usuario)
       AND NEW.id_usuario <> v_punto THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.paquete.punto_incorrecto';
    END IF;

    IF NEW.estado = 'entregado' THEN
        -- Recogido por la persona: hacen falta su DNI y su firma
        IF v_dni IS NULL OR v_firma IS NULL THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.paquete.falta_dni_firma';
        END IF;
        -- En un punto, solo lo entrega ese punto
        IF v_actual = 'en_punto_recogida' AND (NEW.id_usuario IS NULL OR NEW.id_usuario <> v_punto) THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.paquete.solo_entrega_el_punto';
        END IF;
    END IF;
END//

-- Al registrar el evento, el paquete cambia de estado solo
CREATE TRIGGER trg_evento_actualiza_paquete AFTER INSERT ON evento_seguimiento
FOR EACH ROW
BEGIN
    DECLARE v_actual VARCHAR(20);
    DECLARE v_usuario_cliente INT;
    DECLARE v_email_cliente VARCHAR(150);
    DECLARE v_email_destinatario VARCHAR(150);
    DECLARE v_seguimiento VARCHAR(20);
    DECLARE v_repartidor INT;
    DECLARE v_clave VARCHAR(150);
    DECLARE v_param JSON;

    SELECT p.estado, c.id_usuario, c.email, p.email_destinatario, p.numero_seguimiento, r.id_repartidor
      INTO v_actual, v_usuario_cliente, v_email_cliente, v_email_destinatario, v_seguimiento, v_repartidor
      FROM paquete p
      LEFT JOIN pedido pe ON pe.id_pedido = p.id_pedido
      LEFT JOIN cliente c ON c.id_cliente = COALESCE(pe.id_cliente, p.id_cliente)
      LEFT JOIN ruta r    ON r.id_ruta = p.id_ruta
     WHERE p.id_paquete = NEW.id_paquete;

    IF NEW.estado <> v_actual THEN
        SET @cambio_por_evento = 1;
        UPDATE paquete
           SET estado        = NEW.estado,
               fecha_entrega = IF(NEW.estado = 'entregado', NEW.fecha, fecha_entrega),
               entregado_en  = IF(NEW.estado = 'entregado',
                                  IF(v_actual = 'en_punto_recogida', 'punto_recogida', 'domicilio'),
                                  entregado_en)
         WHERE id_paquete = NEW.id_paquete;
        SET @cambio_por_evento = NULL;

        SET v_clave = CONCAT('aviso.paquete.', NEW.estado);
        SET v_param = JSON_OBJECT('numero', v_seguimiento);

        -- Aviso al cliente: en la aplicación si tiene cuenta; por email si no la tiene
        IF v_usuario_cliente IS NOT NULL THEN
            INSERT INTO alerta (id_usuario, tipo, clave_texto, parametros, mensaje, id_paquete)
            VALUES (v_usuario_cliente, 'cambio_estado_paquete', v_clave, v_param,
                    fn_formatear(v_clave, fn_idioma_usuario(v_usuario_cliente), v_param), NEW.id_paquete);
        ELSEIF v_email_cliente IS NOT NULL THEN
            INSERT INTO notificacion_email (email_destino, id_idioma, clave_texto, parametros, asunto, cuerpo, id_paquete)
            VALUES (v_email_cliente, fn_idioma_defecto(), v_clave, v_param,
                    fn_formatear(CONCAT(v_clave, '.asunto'), NULL, v_param),
                    fn_formatear(CONCAT(v_clave, '.cuerpo'), NULL, v_param), NEW.id_paquete);
        END IF;

        -- Aviso por email al destinatario, si se conoce su email y no es el mismo cliente
        IF v_email_destinatario IS NOT NULL AND NOT (v_email_destinatario <=> v_email_cliente) THEN
            INSERT INTO notificacion_email (email_destino, id_idioma, clave_texto, parametros, asunto, cuerpo, id_paquete)
            VALUES (v_email_destinatario, fn_idioma_defecto(), v_clave, v_param,
                    fn_formatear(CONCAT(v_clave, '.asunto'), NULL, v_param),
                    fn_formatear(CONCAT(v_clave, '.cuerpo'), NULL, v_param), NEW.id_paquete);
        END IF;

        -- Aviso al repartidor si se cancela un paquete de su ruta
        IF NEW.estado = 'cancelado' AND v_actual = 'en_reparto' AND v_repartidor IS NOT NULL THEN
            INSERT INTO alerta (id_usuario, tipo, clave_texto, parametros, mensaje, id_paquete)
            VALUES (v_repartidor, 'pedido_cancelado', 'alerta.paquete_cancelado_repartidor', JSON_OBJECT('numero', v_seguimiento),
                    fn_formatear('alerta.paquete_cancelado_repartidor', fn_idioma_usuario(v_repartidor), JSON_OBJECT('numero', v_seguimiento)), NEW.id_paquete);
        END IF;
    END IF;
END//

-- Un correo se retiene si el remitente no está aprobado (v11: o si llegó sin etiqueta válida,
-- id_destinatario vacío). Si tiene destinatario, tiene que ser alguien que puede recibir correo de fuera.
CREATE TRIGGER trg_retenido_ins BEFORE INSERT ON mensaje_retenido
FOR EACH ROW
BEGIN
    IF NEW.id_destinatario IS NOT NULL AND NOT fn_puede_correo_externo(NEW.id_destinatario) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.destinatario_sin_correo_externo';
    END IF;
    IF NEW.id_destinatario IS NOT NULL
       AND (SELECT estado FROM contacto_externo WHERE id_contacto_externo = NEW.id_contacto_externo) = 'aprobado' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.remitente_aprobado';
    END IF;
END//

-- Quién puede escribir cada mensaje (v11):
--   entrante: de cualquier contacto que no esté rechazado (la lista de confianza solo limita lo que sale)
--   interno:  una cuenta amaSón activa (los puntos de recogida no)
--   saliente: una cuenta amaSón activa con el permiso correo_externo, y tiene que haber buzón de empresa
--   una respuesta sigue en el mismo tipo de conversación (interna o externa)
CREATE TRIGGER trg_mensaje_entrante_ins BEFORE INSERT ON mensaje
FOR EACH ROW
BEGIN
    DECLARE v_sentido_original VARCHAR(10);
    IF NEW.sentido = 'entrante'
       AND (SELECT estado FROM contacto_externo WHERE id_contacto_externo = NEW.id_contacto_externo) = 'rechazado' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.remitente_rechazado';
    END IF;
    IF NEW.sentido IN ('interno', 'saliente') AND NOT fn_es_cuenta_amason_activa(NEW.id_remitente) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.remitente_sin_cuenta_amason';
    END IF;
    IF NEW.sentido = 'saliente' THEN
        IF NOT fn_tiene_permiso(NEW.id_remitente, 'correo_externo') THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.sin_permiso_externo';
        END IF;
        IF NOT EXISTS (SELECT 1 FROM cuenta_correo WHERE activa = TRUE) THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.sin_cuenta_empresa';
        END IF;
    END IF;
    IF NEW.id_respuesta_a IS NOT NULL THEN
        SET v_sentido_original = (SELECT sentido FROM mensaje WHERE id_mensaje = NEW.id_respuesta_a);
        IF (NEW.sentido = 'interno') <> (v_sentido_original = 'interno') THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.respuesta_otro_tipo';
        END IF;
    END IF;
END//

-- La caja negra no se puede modificar ni borrar
CREATE TRIGGER trg_registro_no_update BEFORE UPDATE ON registro_actividad
FOR EACH ROW
BEGIN
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.actividad.no_se_puede_modificar';
END//

CREATE TRIGGER trg_registro_no_delete BEFORE DELETE ON registro_actividad
FOR EACH ROW
BEGIN
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.actividad.no_se_puede_borrar';
END//

-- A quién puede ir cada mensaje (v11). Un mensaje no mezcla internos y externos:
--   interno:  solo cuentas amaSón activas                       (dirección: la cuenta amaSón)
--   saliente: solo contactos aprobados, con el permiso correo_externo   (dirección: la del contacto)
--   entrante: un empleado que puede recibir correo de fuera     (dirección: amason.empresa+etiqueta@gmail.com)
CREATE TRIGGER trg_destinatario_permitido BEFORE INSERT ON mensaje_destinatario
FOR EACH ROW
BEGIN
    DECLARE v_sentido   VARCHAR(10);
    DECLARE v_remitente INT;
    SELECT sentido, id_remitente INTO v_sentido, v_remitente FROM mensaje WHERE id_mensaje = NEW.id_mensaje;

    IF v_sentido = 'interno' THEN
        IF NEW.id_usuario IS NULL THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.interno_solo_cuentas_amason';
        END IF;
        IF NOT fn_es_cuenta_amason_activa(NEW.id_usuario) THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.destinatario_no_empleado';
        END IF;
        SET NEW.direccion_envio = (SELECT email FROM usuario WHERE id_usuario = NEW.id_usuario);
    ELSEIF v_sentido = 'saliente' THEN
        IF NEW.id_contacto_externo IS NULL THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.externo_solo_contactos';
        END IF;
        IF (SELECT estado FROM contacto_externo WHERE id_contacto_externo = NEW.id_contacto_externo) <> 'aprobado' THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.contacto_no_aprobado';
        END IF;
        IF NOT fn_tiene_permiso(v_remitente, 'correo_externo') THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.sin_permiso_externo';
        END IF;
        SET NEW.direccion_envio = (SELECT email FROM contacto_externo WHERE id_contacto_externo = NEW.id_contacto_externo);
    ELSE
        IF NEW.id_usuario IS NULL THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.entrante_solo_empleados';
        END IF;
        IF NOT fn_puede_correo_externo(NEW.id_usuario) THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.correo.destinatario_sin_correo_externo';
        END IF;
        SET NEW.direccion_envio = fn_direccion_externa(NEW.id_usuario);
    END IF;
END//

-- ¿Es una empresa con permiso para vender en la tienda?
CREATE FUNCTION fn_empresa_vende(p_id_empresa INT)
RETURNS BOOLEAN READS SQL DATA
BEGIN
    RETURN EXISTS (SELECT 1 FROM empresa e JOIN vendedor v ON v.id_cliente = e.id_cliente
                   WHERE e.id_empresa = p_id_empresa AND v.estado = 'aprobada');
END//

-- Precio, stock y proveedor: obligatorios en productos propios. Los de otras empresas solo llevan precio y stock
-- (los dos) si la empresa es vendedora aprobada, y nunca stock mínimo ni proveedor
CREATE TRIGGER trg_producto_propio_ins BEFORE INSERT ON producto
FOR EACH ROW
BEGIN
    IF (SELECT tipo FROM empresa WHERE id_empresa = NEW.id_empresa) = 'propia' THEN
        IF NEW.precio IS NULL OR NEW.stock IS NULL OR NEW.id_proveedor IS NULL THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.producto.propio_requiere_precio';
        END IF;
    ELSEIF NEW.stock_minimo IS NOT NULL OR NEW.id_proveedor IS NOT NULL OR (NEW.precio IS NULL) <> (NEW.stock IS NULL)
       OR (NEW.precio IS NOT NULL AND NOT fn_empresa_vende(NEW.id_empresa)) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.producto.ajeno_sin_precio';
    END IF;
END//

CREATE TRIGGER trg_producto_propio_upd BEFORE UPDATE ON producto
FOR EACH ROW
BEGIN
    IF (SELECT tipo FROM empresa WHERE id_empresa = NEW.id_empresa) = 'propia' THEN
        IF NEW.precio IS NULL OR NEW.stock IS NULL OR NEW.id_proveedor IS NULL THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.producto.propio_requiere_precio';
        END IF;
    ELSEIF NEW.stock_minimo IS NOT NULL OR NEW.id_proveedor IS NOT NULL OR (NEW.precio IS NULL) <> (NEW.stock IS NULL)
       OR (NEW.precio IS NOT NULL AND NOT fn_empresa_vende(NEW.id_empresa)) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.producto.ajeno_sin_precio';
    END IF;
END//


-- ---------------------------------------------------------------------
-- 10 · Reglas de compras, stock, pedidos, facturas, reparto y avisos (v8)
-- ---------------------------------------------------------------------

-- Departamento configurado para recibir un tipo de alerta (por su nombre en configuracion)
CREATE FUNCTION fn_departamento_alertas(p_clave VARCHAR(50))
RETURNS INT READS SQL DATA
BEGIN
    RETURN (SELECT d.id_departamento FROM departamento d
            JOIN configuracion c ON c.valor = d.nombre
            WHERE c.clave = p_clave LIMIT 1);
END//

-- ¿Es un producto propio de amaSón (con stock)?
CREATE FUNCTION fn_es_producto_propio(p_id_producto INT)
RETURNS BOOLEAN READS SQL DATA
BEGIN
    RETURN EXISTS (SELECT 1 FROM producto pr JOIN empresa e ON e.id_empresa = pr.id_empresa
                   WHERE pr.id_producto = p_id_producto AND e.tipo = 'propia');
END//

-- ¿Se vende en la tienda (propio o de un vendedor) y por tanto tiene stock?
CREATE FUNCTION fn_es_producto_de_tienda(p_id_producto INT)
RETURNS BOOLEAN READS SQL DATA
BEGIN
    RETURN EXISTS (SELECT 1 FROM producto pr JOIN empresa e ON e.id_empresa = pr.id_empresa
                   WHERE pr.id_producto = p_id_producto
                     AND (e.tipo = 'propia' OR (pr.precio IS NOT NULL AND pr.stock IS NOT NULL)));
END//

-- Stock: solo productos de la tienda y nunca por debajo de 0
CREATE TRIGGER trg_movimiento_validar BEFORE INSERT ON movimiento_stock
FOR EACH ROW
BEGIN
    IF NOT fn_es_producto_de_tienda(NEW.id_producto) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.stock.solo_productos_propios';
    END IF;
    IF (SELECT stock FROM producto WHERE id_producto = NEW.id_producto) + NEW.cantidad < 0 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.stock.insuficiente';
    END IF;
END//

CREATE TRIGGER trg_movimiento_actualiza_stock AFTER INSERT ON movimiento_stock
FOR EACH ROW
BEGIN
    UPDATE producto SET stock = stock + NEW.cantidad WHERE id_producto = NEW.id_producto;
END//

-- Alertas de producto: stock bajo (al bajar del mínimo) y cambios de datos
CREATE TRIGGER trg_producto_alertas AFTER UPDATE ON producto
FOR EACH ROW
BEGIN
    DECLARE v_dep INT;
    IF NEW.stock_minimo IS NOT NULL AND NEW.stock < NEW.stock_minimo
       AND NOT (OLD.stock < OLD.stock_minimo) THEN
        SET v_dep = fn_departamento_alertas('departamento_alertas_stock');
        IF v_dep IS NOT NULL THEN
            INSERT INTO alerta (id_departamento, tipo, clave_texto, parametros, mensaje)
            VALUES (v_dep, 'stock_bajo', 'alerta.stock_bajo', JSON_OBJECT('producto', NEW.nombre, 'stock', NEW.stock),
                    fn_formatear('alerta.stock_bajo', NULL, JSON_OBJECT('producto', NEW.nombre, 'stock', NEW.stock)));
        END IF;
    END IF;
    IF NOT (NEW.nombre <=> OLD.nombre AND NEW.precio <=> OLD.precio AND NEW.iva_porcentaje <=> OLD.iva_porcentaje
            AND NEW.id_proveedor <=> OLD.id_proveedor AND NEW.activo <=> OLD.activo AND NEW.sku <=> OLD.sku) THEN
        SET v_dep = fn_departamento_alertas('departamento_alertas_datos');
        IF v_dep IS NOT NULL THEN
            INSERT INTO alerta (id_departamento, tipo, clave_texto, parametros, mensaje)
            VALUES (v_dep, 'cambio_datos', 'alerta.cambio_datos.producto', JSON_OBJECT('nombre', NEW.nombre),
                    fn_formatear('alerta.cambio_datos.producto', NULL, JSON_OBJECT('nombre', NEW.nombre)));
        END IF;
    END IF;
END//

-- Alertas de cambios de datos de clientes y proveedores
CREATE TRIGGER trg_cliente_alerta_datos AFTER UPDATE ON cliente
FOR EACH ROW
BEGIN
    DECLARE v_dep INT;
    IF NOT (NEW.nombre <=> OLD.nombre AND NEW.nif_cif <=> OLD.nif_cif AND NEW.email <=> OLD.email
            AND NEW.telefono <=> OLD.telefono AND NEW.direccion <=> OLD.direccion
            AND NEW.modalidad_pago <=> OLD.modalidad_pago AND NEW.dia_cobro <=> OLD.dia_cobro
            AND NEW.especial <=> OLD.especial AND NEW.activo <=> OLD.activo) THEN
        SET v_dep = fn_departamento_alertas('departamento_alertas_datos');
        IF v_dep IS NOT NULL THEN
            INSERT INTO alerta (id_departamento, tipo, clave_texto, parametros, mensaje)
            VALUES (v_dep, 'cambio_datos', 'alerta.cambio_datos.cliente', JSON_OBJECT('nombre', NEW.nombre),
                    fn_formatear('alerta.cambio_datos.cliente', NULL, JSON_OBJECT('nombre', NEW.nombre)));
        END IF;
    END IF;
END//

CREATE TRIGGER trg_proveedor_alerta_datos AFTER UPDATE ON proveedor
FOR EACH ROW
BEGIN
    DECLARE v_dep INT;
    IF NOT (NEW.nombre <=> OLD.nombre AND NEW.cif <=> OLD.cif AND NEW.email <=> OLD.email
            AND NEW.telefono <=> OLD.telefono AND NEW.direccion <=> OLD.direccion AND NEW.activo <=> OLD.activo) THEN
        SET v_dep = fn_departamento_alertas('departamento_alertas_datos');
        IF v_dep IS NOT NULL THEN
            INSERT INTO alerta (id_departamento, tipo, clave_texto, parametros, mensaje)
            VALUES (v_dep, 'cambio_datos', 'alerta.cambio_datos.proveedor', JSON_OBJECT('nombre', NEW.nombre),
                    fn_formatear('alerta.cambio_datos.proveedor', NULL, JSON_OBJECT('nombre', NEW.nombre)));
        END IF;
    END IF;
END//

-- Compras: solo de productos propios; al recibirla, entra el stock
CREATE TRIGGER trg_linea_compra_validar BEFORE INSERT ON linea_compra
FOR EACH ROW
BEGIN
    IF NOT fn_es_producto_propio(NEW.id_producto) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.compra.solo_productos_propios';
    END IF;
    IF (SELECT estado FROM compra WHERE id_compra = NEW.id_compra) IN ('recibida', 'cancelada') THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.compra.cerrada_sin_lineas';
    END IF;
END//

CREATE TRIGGER trg_compra_upd BEFORE UPDATE ON compra
FOR EACH ROW
BEGIN
    IF OLD.estado IN ('recibida', 'cancelada') AND NEW.estado <> OLD.estado THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.compra.cerrada_sin_cambios';
    END IF;
    IF NEW.estado = 'recibida' AND OLD.estado <> 'recibida' AND NEW.fecha_recepcion IS NULL THEN
        SET NEW.fecha_recepcion = NOW();
    END IF;
END//

CREATE TRIGGER trg_compra_recibida AFTER UPDATE ON compra
FOR EACH ROW
BEGIN
    IF NEW.estado = 'recibida' AND OLD.estado <> 'recibida' THEN
        INSERT INTO movimiento_stock (id_producto, tipo, cantidad, motivo, id_compra, id_usuario)
            SELECT id_producto, 'entrada', cantidad, fn_formatear('stock.motivo.compra', NULL, JSON_OBJECT('numero', NEW.numero)), NEW.id_compra, NEW.registrado_por
            FROM linea_compra WHERE id_compra = NEW.id_compra;
    END IF;
END//

-- Pedidos: solo se venden productos de la tienda y activos, y solo en pedidos de compra
CREATE TRIGGER trg_linea_pedido_validar BEFORE INSERT ON linea_pedido
FOR EACH ROW
BEGIN
    IF NOT fn_es_producto_de_tienda(NEW.id_producto)
       OR NOT (SELECT activo FROM producto WHERE id_producto = NEW.id_producto) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.pedido.solo_productos_propios';
    END IF;
    IF (SELECT tipo FROM pedido WHERE id_pedido = NEW.id_pedido) <> 'compra' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.pedido.envio_sin_productos';
    END IF;
END//

-- Pedidos: al confirmarlo sale el stock; si se cancela después, vuelve
CREATE TRIGGER trg_pedido_stock AFTER UPDATE ON pedido
FOR EACH ROW
BEGIN
    IF NEW.tipo = 'compra' AND NEW.estado = 'en_curso' AND OLD.estado = 'pendiente' THEN
        INSERT INTO movimiento_stock (id_producto, tipo, cantidad, motivo, id_pedido, id_usuario)
            SELECT id_producto, 'salida', -cantidad, fn_formatear('stock.motivo.pedido', NULL, JSON_OBJECT('numero', NEW.id_pedido)), NEW.id_pedido, NEW.revisado_por
            FROM linea_pedido WHERE id_pedido = NEW.id_pedido;
    ELSEIF NEW.tipo = 'compra' AND NEW.estado = 'cancelado' AND OLD.estado = 'en_curso' THEN
        INSERT INTO movimiento_stock (id_producto, tipo, cantidad, motivo, id_pedido, id_usuario)
            SELECT id_producto, 'entrada', cantidad, fn_formatear('stock.motivo.cancelacion', NULL, JSON_OBJECT('numero', NEW.id_pedido)), NEW.id_pedido, NEW.revisado_por
            FROM linea_pedido WHERE id_pedido = NEW.id_pedido;
    END IF;
END//

-- Un pedido pasa a entregado cuando se han entregado todos sus paquetes
CREATE TRIGGER trg_paquete_pedido_entregado AFTER UPDATE ON paquete
FOR EACH ROW
BEGIN
    IF NEW.estado = 'entregado' AND OLD.estado <> 'entregado' AND NEW.id_pedido IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM paquete WHERE id_pedido = NEW.id_pedido AND estado NOT IN ('entregado', 'cancelado'))
       AND (SELECT estado FROM pedido WHERE id_pedido = NEW.id_pedido) = 'en_curso' THEN
        UPDATE pedido SET estado = 'entregado' WHERE id_pedido = NEW.id_pedido;
    END IF;
END//

-- Albaranes: solo productos del pedido y sin pasarse de la cantidad pedida
CREATE TRIGGER trg_linea_albaran_validar BEFORE INSERT ON linea_albaran
FOR EACH ROW
BEGIN
    DECLARE v_pedido INT;
    DECLARE v_pedida INT;
    DECLARE v_servida INT;
    SELECT id_pedido INTO v_pedido FROM albaran WHERE id_albaran = NEW.id_albaran;
    SELECT cantidad INTO v_pedida FROM linea_pedido WHERE id_pedido = v_pedido AND id_producto = NEW.id_producto;
    IF v_pedida IS NULL THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.albaran.producto_no_esta_en_pedido';
    END IF;
    SELECT COALESCE(SUM(la.cantidad), 0) INTO v_servida
      FROM linea_albaran la JOIN albaran a ON a.id_albaran = la.id_albaran
     WHERE a.id_pedido = v_pedido AND la.id_producto = NEW.id_producto;
    IF v_servida + NEW.cantidad > v_pedida THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.albaran.supera_cantidad';
    END IF;
END//

-- Facturas: solo de pedidos entregados y para el cliente del pedido
CREATE TRIGGER trg_factura_validar BEFORE INSERT ON factura
FOR EACH ROW
BEGIN
    DECLARE v_estado VARCHAR(20);
    DECLARE v_cliente INT;
    SELECT p.estado, p.id_cliente INTO v_estado, v_cliente
      FROM albaran a JOIN pedido p ON p.id_pedido = a.id_pedido WHERE a.id_albaran = NEW.id_albaran;
    IF v_estado <> 'entregado' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.factura.pedido_no_entregado';
    END IF;
    IF NEW.id_cliente <> v_cliente THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.factura.cliente_distinto';
    END IF;
END//

-- Una factura queda pagada cuando la suma de sus pagos cobrados llega al total
CREATE TRIGGER trg_pago_factura_ins AFTER INSERT ON pago
FOR EACH ROW
BEGIN
    IF NEW.id_factura IS NOT NULL AND NEW.estado = 'pagado'
       AND (SELECT COALESCE(SUM(importe), 0) FROM pago WHERE id_factura = NEW.id_factura AND estado = 'pagado')
           >= (SELECT total FROM factura WHERE id_factura = NEW.id_factura) THEN
        UPDATE factura SET estado = 'pagada' WHERE id_factura = NEW.id_factura AND estado IN ('pendiente', 'vencida');
    END IF;
END//

CREATE TRIGGER trg_pago_factura_upd AFTER UPDATE ON pago
FOR EACH ROW
BEGIN
    IF NEW.id_factura IS NOT NULL AND NEW.estado = 'pagado' AND OLD.estado <> 'pagado'
       AND (SELECT COALESCE(SUM(importe), 0) FROM pago WHERE id_factura = NEW.id_factura AND estado = 'pagado')
           >= (SELECT total FROM factura WHERE id_factura = NEW.id_factura) THEN
        UPDATE factura SET estado = 'pagada' WHERE id_factura = NEW.id_factura AND estado IN ('pendiente', 'vencida');
    END IF;
END//

-- Rutas: solo con repartidores disponibles ese día y vehículos utilizables
CREATE TRIGGER trg_ruta_validar BEFORE INSERT ON ruta
FOR EACH ROW
BEGIN
    IF (SELECT disponibilidad FROM empleado WHERE id_usuario = NEW.id_repartidor) IN ('baja', 'vacaciones')
       OR EXISTS (SELECT 1 FROM ausencia_empleado WHERE id_usuario = NEW.id_repartidor
                  AND NEW.fecha BETWEEN fecha_inicio AND COALESCE(fecha_fin, NEW.fecha)) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.ruta.repartidor_no_disponible';
    END IF;
    IF (SELECT estado FROM vehiculo WHERE id_vehiculo = NEW.id_vehiculo) IN ('taller', 'baja') THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.ruta.vehiculo_no_disponible';
    END IF;
END//

-- Ausencias: si empieza hoy o ya ha empezado, el empleado deja de estar disponible
CREATE TRIGGER trg_ausencia_ins AFTER INSERT ON ausencia_empleado
FOR EACH ROW
BEGIN
    IF CURDATE() BETWEEN NEW.fecha_inicio AND COALESCE(NEW.fecha_fin, CURDATE()) THEN
        UPDATE empleado SET disponibilidad = IF(NEW.tipo = 'vacaciones', 'vacaciones', 'baja')
         WHERE id_usuario = NEW.id_usuario AND disponibilidad IS NOT NULL;
    END IF;
END//

-- Taller: al entrar, el vehículo pasa a "taller"; al salir, vuelve a "disponible"
CREATE TRIGGER trg_mantenimiento_ins AFTER INSERT ON mantenimiento_vehiculo
FOR EACH ROW
BEGIN
    IF NEW.fecha_salida IS NULL THEN
        UPDATE vehiculo SET estado = 'taller' WHERE id_vehiculo = NEW.id_vehiculo AND estado <> 'baja';
    END IF;
END//

CREATE TRIGGER trg_mantenimiento_upd AFTER UPDATE ON mantenimiento_vehiculo
FOR EACH ROW
BEGIN
    IF NEW.fecha_salida IS NOT NULL AND OLD.fecha_salida IS NULL
       AND NOT EXISTS (SELECT 1 FROM mantenimiento_vehiculo
                       WHERE id_vehiculo = NEW.id_vehiculo AND fecha_salida IS NULL) THEN
        UPDATE vehiculo SET estado = 'disponible',
                            kilometros = GREATEST(kilometros, COALESCE(NEW.kilometros, 0))
         WHERE id_vehiculo = NEW.id_vehiculo AND estado = 'taller';
    END IF;
END//

-- Incidencias de entrega: avisan a logística
CREATE TRIGGER trg_incidencia_alerta AFTER INSERT ON incidencia_paquete
FOR EACH ROW
BEGIN
    DECLARE v_dep INT DEFAULT fn_departamento_alertas('departamento_alertas_reparto');
    IF v_dep IS NOT NULL THEN
        INSERT INTO alerta (id_departamento, tipo, clave_texto, parametros, mensaje, id_paquete)
            VALUES (v_dep, 'incidencia_paquete', 'alerta.incidencia_paquete', JSON_OBJECT('tipo', NEW.tipo),
                    fn_formatear('alerta.incidencia_paquete', NULL, JSON_OBJECT('tipo', NEW.tipo)), NEW.id_paquete);
    END IF;
END//

-- Contactos externos nuevos pendientes: avisan a administración
CREATE TRIGGER trg_contacto_alerta AFTER INSERT ON contacto_externo
FOR EACH ROW
BEGIN
    DECLARE v_dep INT DEFAULT fn_departamento_alertas('departamento_alertas_correo');
    IF NEW.estado = 'pendiente' AND v_dep IS NOT NULL THEN
        INSERT INTO alerta (id_departamento, tipo, clave_texto, parametros, mensaje)
            VALUES (v_dep, 'contacto_pendiente', 'alerta.contacto_pendiente', JSON_OBJECT('email', NEW.email),
                    fn_formatear('alerta.contacto_pendiente', NULL, JSON_OBJECT('email', NEW.email)));
    END IF;
END//

-- Al responder una solicitud, se avisa a quien la envió
CREATE TRIGGER trg_solicitud_respondida AFTER UPDATE ON solicitud
FOR EACH ROW
BEGIN
    IF NEW.estado = 'respondida' AND OLD.estado <> 'respondida' THEN
        INSERT INTO alerta (id_usuario, tipo, clave_texto, parametros, mensaje)
            VALUES (NEW.id_usuario, 'respuesta_solicitud', 'alerta.respuesta_solicitud', JSON_OBJECT('asunto', NEW.asunto),
                    fn_formatear('alerta.respuesta_solicitud', fn_idioma_usuario(NEW.id_usuario), JSON_OBJECT('asunto', NEW.asunto)));
    END IF;
END//

CREATE TRIGGER trg_solicitud_respuesta_upd BEFORE UPDATE ON solicitud
FOR EACH ROW
BEGIN
    IF NEW.estado = 'respondida' AND OLD.estado <> 'respondida' THEN
        IF NEW.respuesta IS NULL OR NEW.respondido_por IS NULL THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.solicitud.falta_respuesta';
        END IF;
        SET NEW.fecha_respuesta = COALESCE(NEW.fecha_respuesta, NOW());
    END IF;
END//

-- Documentos: cada versión queda guardada en el historial
CREATE TRIGGER trg_documento_version_ins AFTER INSERT ON documento
FOR EACH ROW
BEGIN
    INSERT INTO documento_version (id_documento, version, ruta_fichero, subido_por, fecha_subida)
    VALUES (NEW.id_documento, NEW.version, NEW.ruta_fichero, NEW.subido_por, NEW.fecha_subida);
END//

CREATE TRIGGER trg_documento_version_upd AFTER UPDATE ON documento
FOR EACH ROW
BEGIN
    IF NEW.version <> OLD.version THEN
        INSERT INTO documento_version (id_documento, version, ruta_fichero, subido_por)
        VALUES (NEW.id_documento, NEW.version, NEW.ruta_fichero, NEW.subido_por);
    END IF;
END//

CREATE TRIGGER trg_documento_version_validar BEFORE UPDATE ON documento
FOR EACH ROW
BEGIN
    IF NEW.version < OLD.version THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.documento.version_no_puede_bajar';
    END IF;
    IF NEW.ruta_fichero <> OLD.ruta_fichero AND NEW.version = OLD.version THEN
        SET NEW.version = OLD.version + 1;   -- un fichero nuevo es una versión nueva
    END IF;
END//

-- ---------------------------------------------------------------------
-- 11 · Tareas automáticas diarias (necesitan event_scheduler = ON)
-- ---------------------------------------------------------------------

CREATE EVENT ev_tareas_diarias
ON SCHEDULE EVERY 1 DAY STARTS (CURRENT_DATE + INTERVAL 1 DAY + INTERVAL 2 HOUR)
DO
BEGIN
    DECLARE v_dep_facturas INT DEFAULT fn_departamento_alertas('departamento_alertas_facturas');
    DECLARE v_dep_reparto  INT DEFAULT fn_departamento_alertas('departamento_alertas_reparto');
    DECLARE v_plazo INT DEFAULT (SELECT CAST(valor AS UNSIGNED) FROM configuracion WHERE clave = 'dias_plazo_recogida');

    -- Facturas vencidas: se avisa a contabilidad y se marcan como vencidas
    IF v_dep_facturas IS NOT NULL THEN
        INSERT INTO alerta (id_departamento, tipo, clave_texto, parametros, mensaje)
            SELECT v_dep_facturas, 'factura_pendiente', 'alerta.factura_vencida', JSON_OBJECT('numero', numero),
                   fn_formatear('alerta.factura_vencida', NULL, JSON_OBJECT('numero', numero))
            FROM factura WHERE estado = 'pendiente' AND fecha_vencimiento < CURDATE();
    END IF;
    UPDATE factura SET estado = 'vencida' WHERE estado = 'pendiente' AND fecha_vencimiento < CURDATE();

    -- Paquetes que llevan demasiado tiempo esperando en un punto de recogida
    IF v_dep_reparto IS NOT NULL THEN
        INSERT INTO alerta (id_departamento, tipo, clave_texto, parametros, mensaje, id_paquete)
            SELECT v_dep_reparto, 'paquete_sin_recoger', 'alerta.paquete_sin_recoger',
                   JSON_OBJECT('numero', p.numero_seguimiento, 'dias', v_plazo),
                   fn_formatear('alerta.paquete_sin_recoger', NULL, JSON_OBJECT('numero', p.numero_seguimiento, 'dias', v_plazo)),
                   p.id_paquete
            FROM paquete p
            WHERE p.estado = 'en_punto_recogida'
              AND (SELECT MAX(e.fecha) FROM evento_seguimiento e
                   WHERE e.id_paquete = p.id_paquete AND e.estado = 'en_punto_recogida') < NOW() - INTERVAL v_plazo DAY;
    END IF;

    -- Disponibilidad de los repartidores según sus ausencias
    UPDATE empleado e
       SET e.disponibilidad = COALESCE(
               (SELECT IF(a.tipo = 'vacaciones', 'vacaciones', 'baja') FROM ausencia_empleado a
                 WHERE a.id_usuario = e.id_usuario
                   AND CURDATE() BETWEEN a.fecha_inicio AND COALESCE(a.fecha_fin, CURDATE())
                 ORDER BY a.fecha_inicio DESC LIMIT 1),
               'disponible')
     WHERE e.disponibilidad IS NOT NULL;

    -- Reclamaciones sin resolver que han pasado su fecha límite: aviso al departamento implicado
    INSERT INTO alerta (id_departamento, tipo, clave_texto, parametros, mensaje, id_reclamacion)
        SELECT id_departamento, 'reclamacion_vencida', 'alerta.reclamacion_vencida',
               JSON_OBJECT('numero', numero, 'fecha', DATE_FORMAT(fecha_limite, '%d/%m/%Y')),
               fn_formatear('alerta.reclamacion_vencida', NULL, JSON_OBJECT('numero', numero, 'fecha', DATE_FORMAT(fecha_limite, '%d/%m/%Y'))),
               id_reclamacion
        FROM reclamacion
        WHERE estado IN ('abierta', 'en_curso') AND fecha_limite < CURDATE();

    -- Tokens caducados
    DELETE FROM token_usuario WHERE fecha_caducidad < NOW() - INTERVAL 30 DAY;
END//


-- ---------------------------------------------------------------------
-- 12 · Reclamaciones (v9)
-- ---------------------------------------------------------------------

-- Al registrarla: datos coherentes con el pedido, fecha límite y prioridad por defecto según el motivo
CREATE TRIGGER trg_reclamacion_ins BEFORE INSERT ON reclamacion
FOR EACH ROW
BEGIN
    IF NEW.id_pedido IS NOT NULL
       AND (SELECT id_cliente FROM pedido WHERE id_pedido = NEW.id_pedido) <> NEW.id_cliente THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.reclamacion.pedido_no_es_del_cliente';
    END IF;
    IF NEW.id_paquete IS NOT NULL AND NEW.id_pedido IS NOT NULL
       AND NOT ((SELECT id_pedido FROM paquete WHERE id_paquete = NEW.id_paquete) <=> NEW.id_pedido) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.reclamacion.paquete_no_es_del_pedido';
    END IF;
    IF NEW.id_producto IS NOT NULL AND NEW.id_pedido IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM linea_pedido WHERE id_pedido = NEW.id_pedido AND id_producto = NEW.id_producto) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.reclamacion.producto_no_esta_en_pedido';
    END IF;
    IF NEW.estado <> 'abierta' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.reclamacion.nueva_abierta';
    END IF;
    IF NEW.fecha_limite IS NULL THEN
        SET NEW.fecha_limite = DATE(NEW.fecha) + INTERVAL
            COALESCE((SELECT CAST(valor AS UNSIGNED) FROM configuracion WHERE clave = 'dias_respuesta_reclamacion'), 15) DAY;
    END IF;
END//

-- Al registrarla: aviso al departamento implicado y primera entrada del historial
CREATE TRIGGER trg_reclamacion_nueva AFTER INSERT ON reclamacion
FOR EACH ROW
BEGIN
    INSERT INTO alerta (id_departamento, tipo, clave_texto, parametros, mensaje, id_reclamacion)
            VALUES (NEW.id_departamento, 'reclamacion_nueva', 'alerta.reclamacion_nueva', JSON_OBJECT('numero', NEW.numero, 'prioridad', NEW.prioridad, 'asunto', NEW.asunto),
                    fn_formatear('alerta.reclamacion_nueva', NULL, JSON_OBJECT('numero', NEW.numero, 'prioridad', NEW.prioridad, 'asunto', NEW.asunto)), NEW.id_reclamacion);
    INSERT INTO reclamacion_seguimiento (id_reclamacion, id_usuario, tipo, estado_nuevo, id_departamento, asignado_a, comentario, visible_cliente)
    VALUES (NEW.id_reclamacion, NEW.registrado_por, 'cambio_estado', 'abierta', NEW.id_departamento, NEW.asignado_a,
            fn_texto('reclamacion.registrada', NULL), TRUE);
END//

-- Cambios de estado: una reclamación cerrada (resuelta o rechazada) solo puede reabrirse; la fecha de resolución se pone sola
CREATE TRIGGER trg_reclamacion_upd BEFORE UPDATE ON reclamacion
FOR EACH ROW
BEGIN
    IF NEW.estado <> OLD.estado THEN
        IF OLD.estado IN ('resuelta', 'rechazada') AND NEW.estado <> 'en_curso' THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.reclamacion.solo_reabrir';
        END IF;
        IF NEW.estado IN ('resuelta', 'rechazada') AND NEW.fecha_resolucion IS NULL THEN
            SET NEW.fecha_resolucion = NOW();
        END IF;
        IF NEW.estado = 'en_curso' AND OLD.estado IN ('resuelta', 'rechazada') THEN
            SET NEW.fecha_resolucion = NULL;   -- se reabre
        END IF;
    END IF;
END//

-- Cada cambio de estado o reasignación queda en el historial, y se avisa al nuevo departamento o empleado
CREATE TRIGGER trg_reclamacion_historial AFTER UPDATE ON reclamacion
FOR EACH ROW
BEGIN
    IF NEW.estado <> OLD.estado THEN
        INSERT INTO reclamacion_seguimiento (id_reclamacion, id_usuario, tipo, estado_anterior, estado_nuevo, comentario, visible_cliente)
        VALUES (NEW.id_reclamacion, @id_usuario_app, 'cambio_estado', OLD.estado, NEW.estado,
                IF(NEW.estado IN ('resuelta', 'rechazada'), NEW.resolucion, NULL), TRUE);
    END IF;
    IF NOT (NEW.id_departamento <=> OLD.id_departamento) OR NOT (NEW.asignado_a <=> OLD.asignado_a) THEN
        INSERT INTO reclamacion_seguimiento (id_reclamacion, id_usuario, tipo, id_departamento, asignado_a)
        VALUES (NEW.id_reclamacion, @id_usuario_app, 'reasignacion', NEW.id_departamento, NEW.asignado_a);
        IF NOT (NEW.id_departamento <=> OLD.id_departamento) THEN
            INSERT INTO alerta (id_departamento, tipo, clave_texto, parametros, mensaje, id_reclamacion)
            VALUES (NEW.id_departamento, 'reclamacion_nueva', 'alerta.reclamacion_reasignada', JSON_OBJECT('numero', NEW.numero, 'asunto', NEW.asunto),
                    fn_formatear('alerta.reclamacion_reasignada', NULL, JSON_OBJECT('numero', NEW.numero, 'asunto', NEW.asunto)), NEW.id_reclamacion);
        END IF;
        IF NEW.asignado_a IS NOT NULL AND NOT (NEW.asignado_a <=> OLD.asignado_a) THEN
            INSERT INTO alerta (id_usuario, tipo, clave_texto, parametros, mensaje, id_reclamacion)
            VALUES (NEW.asignado_a, 'reclamacion_nueva', 'alerta.reclamacion_asignada', JSON_OBJECT('numero', NEW.numero, 'asunto', NEW.asunto),
                    fn_formatear('alerta.reclamacion_asignada', fn_idioma_usuario(NEW.asignado_a), JSON_OBJECT('numero', NEW.numero, 'asunto', NEW.asunto)), NEW.id_reclamacion);
        END IF;
    END IF;
END//


-- ---------------------------------------------------------------------
-- 13 · Contenidos multiidioma y manual (v10)
-- ---------------------------------------------------------------------

CREATE FUNCTION fn_idioma_defecto()
RETURNS INT READS SQL DATA
BEGIN
    RETURN (SELECT id_idioma FROM idioma WHERE por_defecto = TRUE LIMIT 1);
END//

-- Idioma de un usuario: el suyo o, si no tiene, el de por defecto
CREATE FUNCTION fn_idioma_usuario(p_id_usuario INT)
RETURNS INT READS SQL DATA
BEGIN
    RETURN COALESCE((SELECT id_idioma FROM usuario WHERE id_usuario = p_id_usuario), fn_idioma_defecto());
END//

-- Texto de una clave en un idioma. Si falta, se usa el idioma por defecto; si tampoco existe, la propia clave
CREATE FUNCTION fn_texto(p_clave VARCHAR(150), p_id_idioma INT)
RETURNS TEXT READS SQL DATA
BEGIN
    DECLARE v_valor TEXT;
    SELECT tt.valor INTO v_valor FROM texto t JOIN texto_traduccion tt ON tt.id_texto = t.id_texto
     WHERE t.clave = p_clave AND t.activo = TRUE AND tt.id_idioma = COALESCE(p_id_idioma, fn_idioma_defecto());
    IF v_valor IS NULL THEN
        SELECT tt.valor INTO v_valor FROM texto t JOIN texto_traduccion tt ON tt.id_texto = t.id_texto
         WHERE t.clave = p_clave AND t.activo = TRUE AND tt.id_idioma = fn_idioma_defecto();
    END IF;
    RETURN COALESCE(v_valor, p_clave);
END//

-- Texto con sus marcadores rellenos: fn_formatear('alerta.stock_bajo', NULL, '{"producto":"Mochila","stock":2}')
CREATE FUNCTION fn_formatear(p_clave VARCHAR(150), p_id_idioma INT, p_parametros JSON)
RETURNS TEXT READS SQL DATA
BEGIN
    DECLARE v_texto TEXT DEFAULT fn_texto(p_clave, p_id_idioma);
    DECLARE v_claves JSON;
    DECLARE v_clave VARCHAR(100);
    DECLARE i INT DEFAULT 0;
    IF p_parametros IS NOT NULL THEN
        SET v_claves = JSON_KEYS(p_parametros);
        WHILE i < JSON_LENGTH(v_claves) DO
            SET v_clave = JSON_UNQUOTE(JSON_EXTRACT(v_claves, CONCAT('$[', i, ']')));
            SET v_texto = REPLACE(v_texto, CONCAT('{', v_clave, '}'),
                                  COALESCE(JSON_UNQUOTE(JSON_EXTRACT(p_parametros, CONCAT('$."', v_clave, '"'))), ''));
            SET i = i + 1;
        END WHILE;
    END IF;
    RETURN v_texto;
END//

-- Un texto no puede pasar de su longitud máxima, y los textos bloqueados no se editan
CREATE TRIGGER trg_texto_trad_ins BEFORE INSERT ON texto_traduccion
FOR EACH ROW
BEGIN
    IF CHAR_LENGTH(NEW.valor) > COALESCE((SELECT longitud_maxima FROM texto WHERE id_texto = NEW.id_texto), 65535) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.contenido.texto_demasiado_largo';
    END IF;
END//

CREATE TRIGGER trg_texto_trad_upd BEFORE UPDATE ON texto_traduccion
FOR EACH ROW
BEGIN
    IF NEW.valor <> OLD.valor THEN
        IF NOT (SELECT editable FROM texto WHERE id_texto = NEW.id_texto) THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.contenido.texto_no_editable';
        END IF;
        IF CHAR_LENGTH(NEW.valor) > COALESCE((SELECT longitud_maxima FROM texto WHERE id_texto = NEW.id_texto), 65535) THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.contenido.texto_demasiado_largo';
        END IF;
        SET NEW.revisado = FALSE;   -- un texto cambiado hay que volver a revisarlo
    END IF;
END//

-- Historial de cambios de textos e imágenes
CREATE TRIGGER trg_texto_trad_historial AFTER UPDATE ON texto_traduccion
FOR EACH ROW
BEGIN
    IF NEW.valor <> OLD.valor THEN
        INSERT INTO contenido_historial (id_texto, id_idioma, campo, valor_anterior, valor_nuevo, id_usuario)
        VALUES (NEW.id_texto, NEW.id_idioma, 'valor', OLD.valor, NEW.valor, NEW.modificado_por);
    END IF;
END//

CREATE TRIGGER trg_imagen_historial AFTER UPDATE ON imagen
FOR EACH ROW
BEGIN
    IF NEW.ruta_fichero <> OLD.ruta_fichero THEN
        INSERT INTO contenido_historial (id_imagen, campo, valor_anterior, valor_nuevo, id_usuario)
        VALUES (NEW.id_imagen, 'ruta_fichero', OLD.ruta_fichero, NEW.ruta_fichero, NEW.subido_por);
    END IF;
END//

CREATE TRIGGER trg_imagen_trad_historial AFTER UPDATE ON imagen_traduccion
FOR EACH ROW
BEGIN
    IF NOT (NEW.texto_alternativo <=> OLD.texto_alternativo) THEN
        INSERT INTO contenido_historial (id_imagen, id_idioma, campo, valor_anterior, valor_nuevo, id_usuario)
        VALUES (NEW.id_imagen, NEW.id_idioma, 'texto_alternativo', OLD.texto_alternativo, NEW.texto_alternativo, NEW.modificado_por);
    END IF;
    IF NOT (NEW.pie <=> OLD.pie) THEN
        INSERT INTO contenido_historial (id_imagen, id_idioma, campo, valor_anterior, valor_nuevo, id_usuario)
        VALUES (NEW.id_imagen, NEW.id_idioma, 'pie', OLD.pie, NEW.pie, NEW.modificado_por);
    END IF;
    IF NOT (NEW.ruta_fichero <=> OLD.ruta_fichero) THEN
        INSERT INTO contenido_historial (id_imagen, id_idioma, campo, valor_anterior, valor_nuevo, id_usuario)
        VALUES (NEW.id_imagen, NEW.id_idioma, 'ruta_fichero', OLD.ruta_fichero, NEW.ruta_fichero, NEW.modificado_por);
    END IF;
END//

-- No se puede desactivar una imagen que usa el manual
CREATE TRIGGER trg_imagen_desactivar BEFORE UPDATE ON imagen
FOR EACH ROW
BEGIN
    IF NEW.activa = FALSE AND OLD.activa = TRUE
       AND EXISTS (SELECT 1 FROM manual_seccion_imagen WHERE id_imagen = NEW.id_imagen) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.contenido.imagen_en_manual';
    END IF;
END//

-- El idioma por defecto no se puede desactivar
CREATE TRIGGER trg_idioma_upd BEFORE UPDATE ON idioma
FOR EACH ROW
BEGIN
    IF NEW.por_defecto = TRUE AND NEW.activo = FALSE THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.contenido.idioma_defecto_inactivo';
    END IF;
END//

-- Manual: una sección no puede colgar de sí misma ni de una de sus subsecciones
CREATE TRIGGER trg_manual_seccion_upd BEFORE UPDATE ON manual_seccion
FOR EACH ROW
BEGIN
    DECLARE v_actual INT DEFAULT NEW.id_seccion_padre;
    DECLARE v_pasos INT DEFAULT 0;
    WHILE v_actual IS NOT NULL AND v_pasos < 50 DO
        IF v_actual = NEW.id_manual_seccion THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.manual.seccion_circular';
        END IF;
        SET v_actual = (SELECT id_seccion_padre FROM manual_seccion WHERE id_manual_seccion = v_actual);
        SET v_pasos = v_pasos + 1;
    END WHILE;
END//

-- Manual: solo se publica una sección que tiene su texto en el idioma por defecto
CREATE TRIGGER trg_manual_publicar BEFORE UPDATE ON manual_seccion
FOR EACH ROW
BEGIN
    IF NEW.publicada = TRUE AND OLD.publicada = FALSE
       AND NOT EXISTS (SELECT 1 FROM manual_seccion_traduccion
                       WHERE id_manual_seccion = NEW.id_manual_seccion AND id_idioma = fn_idioma_defecto()) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'error.manual.sin_texto_defecto';
    END IF;
END//

DELIMITER ;

-- ---------------------------------------------------------------------
-- 14 · Vistas de contenidos
-- ---------------------------------------------------------------------

-- Todos los textos en todos los idiomas activos, con el idioma por defecto cuando falta la traducción
CREATE VIEW v_texto AS
SELECT t.clave, i.codigo AS idioma, p.codigo AS pantalla, t.tipo,
       COALESCE(tt.valor, td.valor, t.clave) AS valor,
       (tt.valor IS NULL) AS sin_traducir
FROM texto t
CROSS JOIN idioma i
LEFT JOIN pantalla p          ON p.id_pantalla = t.id_pantalla
LEFT JOIN texto_traduccion tt ON tt.id_texto = t.id_texto AND tt.id_idioma = i.id_idioma
LEFT JOIN texto_traduccion td ON td.id_texto = t.id_texto
                             AND td.id_idioma = (SELECT id_idioma FROM idioma WHERE por_defecto = TRUE)
WHERE t.activo = TRUE AND i.activo = TRUE;

-- Lo que falta por traducir o revisar, en textos, imágenes y manual
CREATE VIEW v_contenido_pendiente AS
SELECT 'texto' AS tipo, t.clave AS elemento, i.codigo AS idioma,
       IF(tt.id_texto IS NULL, 'sin_traducir', 'sin_revisar') AS situacion
FROM texto t CROSS JOIN idioma i
LEFT JOIN texto_traduccion tt ON tt.id_texto = t.id_texto AND tt.id_idioma = i.id_idioma
WHERE t.activo = TRUE AND i.activo = TRUE AND (tt.id_texto IS NULL OR tt.revisado = FALSE)
UNION ALL
SELECT 'imagen', im.clave, i.codigo, 'sin_texto_alternativo'
FROM imagen im CROSS JOIN idioma i
LEFT JOIN imagen_traduccion it ON it.id_imagen = im.id_imagen AND it.id_idioma = i.id_idioma
WHERE im.activa = TRUE AND i.activo = TRUE AND it.id_imagen IS NULL
UNION ALL
SELECT 'manual', ms.codigo, i.codigo,
       IF(mt.id_manual_seccion IS NULL, 'sin_traducir', 'sin_revisar')
FROM manual_seccion ms CROSS JOIN idioma i
LEFT JOIN manual_seccion_traduccion mt ON mt.id_manual_seccion = ms.id_manual_seccion AND mt.id_idioma = i.id_idioma
WHERE i.activo = TRUE AND (mt.id_manual_seccion IS NULL OR mt.revisado = FALSE);

-- ---------------------------------------------------------------------
-- 15 · Datos iniciales de contenidos: idiomas y textos que usa la propia base de datos
--      (errores de los triggers, avisos y emails). El resto de textos de las pantallas
--      se cargan con los datos de la aplicación.
-- ---------------------------------------------------------------------

INSERT INTO idioma (codigo, nombre, por_defecto) VALUES ('es', 'Español', TRUE), ('en', 'English', FALSE);

INSERT INTO texto (clave, tipo, descripcion, editable) VALUES
    ('error.correo.contacto_no_aprobado', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.destinatario_no_empleado', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.paquete.estado_solo_por_qr', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.reclamacion.paquete_no_es_del_pedido', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.paquete.mismo_estado', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.reclamacion.pedido_no_es_del_cliente', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.reclamacion.producto_no_esta_en_pedido', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.actividad.no_se_puede_borrar', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.actividad.no_se_puede_modificar', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.remitente_aprobado', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.remitente_no_aprobado', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.remitente_rechazado', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.ruta.repartidor_no_disponible', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.ruta.vehiculo_no_disponible', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.paquete.transicion_no_valida', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.contacto_es_empleado', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.albaran.producto_no_esta_en_pedido', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.paquete.punto_incorrecto', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.falta_revisor', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.usuario.dominio_amason', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.usuario.etiqueta_no_valida', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.usuario.etiqueta_usada', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.usuario.cuenta_amason_no_cambia', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.usuario.etiqueta_no_cambia', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.usuario.cuenta_amason_no_se_borra', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.empleado.requiere_cuenta_amason', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.buzon_ya_usado', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.buzon_no_cambia', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.email_no_valido', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.contacto_amason', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.contacto_es_cuenta_empresa', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.revisor_sin_permiso', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.factura.cliente_distinto', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.documento.version_no_puede_bajar', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.albaran.supera_cantidad', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.producto.ajeno_sin_precio', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.producto.propio_requiere_precio', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.stock.insuficiente', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.compra.cerrada_sin_lineas', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.sin_permiso_externo', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.paquete.falta_dni_firma', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.solicitud.falta_respuesta', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.usuario.correo_corporativo_solo_empleados', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.stock.solo_productos_propios', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.compra.solo_productos_propios', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.factura.pedido_no_entregado', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.revocar_solo_aprobado', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.pedido.solo_productos_propios', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.remitente_sin_cuenta_amason', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.sin_cuenta_empresa', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.respuesta_otro_tipo', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.interno_solo_cuentas_amason', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.externo_solo_contactos', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.destinatario_sin_correo_externo', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.retenido_no_pendiente', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.cliente.correo_corporativo', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.correo.entrante_solo_empleados', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.paquete.solo_entrega_el_punto', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.pedido.envio_sin_productos', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.punto.correo_personal', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.compra.cerrada_sin_cambios', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.reclamacion.solo_reabrir', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.reclamacion.nueva_abierta', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.contenido.texto_demasiado_largo', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.contenido.texto_no_editable', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.contenido.imagen_en_manual', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.contenido.idioma_defecto_inactivo', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.manual.seccion_circular', 'error', 'Error que devuelve la base de datos', FALSE),
    ('error.manual.sin_texto_defecto', 'error', 'Error que devuelve la base de datos', FALSE),
    ('aviso.paquete.enviado', 'aviso', 'Aviso al cliente cuando cambia el estado de su paquete', TRUE),
    ('aviso.paquete.enviado.asunto', 'email', 'Asunto del email de cambio de estado', TRUE),
    ('aviso.paquete.enviado.cuerpo', 'email', 'Cuerpo del email de cambio de estado ({numero} = número de seguimiento)', TRUE),
    ('aviso.paquete.en_reparto', 'aviso', 'Aviso al cliente cuando cambia el estado de su paquete', TRUE),
    ('aviso.paquete.en_reparto.asunto', 'email', 'Asunto del email de cambio de estado', TRUE),
    ('aviso.paquete.en_reparto.cuerpo', 'email', 'Cuerpo del email de cambio de estado ({numero} = número de seguimiento)', TRUE),
    ('aviso.paquete.en_punto_recogida', 'aviso', 'Aviso al cliente cuando cambia el estado de su paquete', TRUE),
    ('aviso.paquete.en_punto_recogida.asunto', 'email', 'Asunto del email de cambio de estado', TRUE),
    ('aviso.paquete.en_punto_recogida.cuerpo', 'email', 'Cuerpo del email de cambio de estado ({numero} = número de seguimiento)', TRUE),
    ('aviso.paquete.entregado', 'aviso', 'Aviso al cliente cuando cambia el estado de su paquete', TRUE),
    ('aviso.paquete.entregado.asunto', 'email', 'Asunto del email de cambio de estado', TRUE),
    ('aviso.paquete.entregado.cuerpo', 'email', 'Cuerpo del email de cambio de estado ({numero} = número de seguimiento)', TRUE),
    ('aviso.paquete.cancelado', 'aviso', 'Aviso al cliente cuando cambia el estado de su paquete', TRUE),
    ('aviso.paquete.cancelado.asunto', 'email', 'Asunto del email de cambio de estado', TRUE),
    ('aviso.paquete.cancelado.cuerpo', 'email', 'Cuerpo del email de cambio de estado ({numero} = número de seguimiento)', TRUE),
    ('aviso.paquete.devuelto', 'aviso', 'Aviso al cliente cuando cambia el estado de su paquete', TRUE),
    ('aviso.paquete.devuelto.asunto', 'email', 'Asunto del email de cambio de estado', TRUE),
    ('aviso.paquete.devuelto.cuerpo', 'email', 'Cuerpo del email de cambio de estado ({numero} = número de seguimiento)', TRUE),
    ('aviso.paquete.en_preparacion', 'aviso', 'Aviso al cliente cuando cambia el estado de su paquete', TRUE),
    ('aviso.paquete.en_preparacion.asunto', 'email', 'Asunto del email de cambio de estado', TRUE),
    ('aviso.paquete.en_preparacion.cuerpo', 'email', 'Cuerpo del email de cambio de estado ({numero} = número de seguimiento)', TRUE),
    ('alerta.paquete_cancelado_repartidor', 'aviso', 'Aviso al repartidor ({numero})', TRUE),
    ('alerta.stock_bajo', 'aviso', 'Alerta a compras ({producto}, {stock})', TRUE),
    ('alerta.cambio_datos.producto', 'aviso', 'Alerta de cambio de datos ({nombre})', TRUE),
    ('alerta.cambio_datos.cliente', 'aviso', 'Alerta de cambio de datos ({nombre})', TRUE),
    ('alerta.cambio_datos.proveedor', 'aviso', 'Alerta de cambio de datos ({nombre})', TRUE),
    ('alerta.incidencia_paquete', 'aviso', 'Alerta a logística ({tipo})', TRUE),
    ('alerta.contacto_pendiente', 'aviso', 'Alerta de contacto externo ({email})', TRUE),
    ('alerta.respuesta_solicitud', 'aviso', 'Aviso al que envió la solicitud ({asunto})', TRUE),
    ('alerta.factura_vencida', 'aviso', 'Alerta a contabilidad ({numero})', TRUE),
    ('alerta.paquete_sin_recoger', 'aviso', 'Alerta a logística ({numero}, {dias})', TRUE),
    ('alerta.reclamacion_nueva', 'aviso', 'Alerta de reclamación nueva ({numero}, {prioridad}, {asunto})', TRUE),
    ('alerta.reclamacion_reasignada', 'aviso', 'Alerta al nuevo departamento ({numero}, {asunto})', TRUE),
    ('alerta.reclamacion_asignada', 'aviso', 'Alerta al empleado asignado ({numero}, {asunto})', TRUE),
    ('alerta.reclamacion_vencida', 'aviso', 'Alerta de reclamación vencida ({numero}, {fecha})', TRUE),
    ('reclamacion.registrada', 'mensaje', 'Primera entrada del historial de una reclamación', TRUE),
    ('stock.motivo.compra', 'mensaje', 'Motivo de un movimiento de stock ({numero})', TRUE),
    ('stock.motivo.pedido', 'mensaje', 'Motivo de un movimiento de stock ({numero})', TRUE),
    ('stock.motivo.cancelacion', 'mensaje', 'Motivo de un movimiento de stock ({numero})', TRUE);

INSERT INTO texto_traduccion (id_texto, id_idioma, valor, revisado)
SELECT t.id_texto, i.id_idioma, v.valor, TRUE
FROM (
    SELECT 'error.correo.contacto_no_aprobado' AS clave, 'es' AS idioma, 'El contacto no está aprobado en la lista de confianza' AS valor
    UNION ALL
    SELECT 'error.correo.contacto_no_aprobado', 'en', 'The contact is not approved in the trusted list'
    UNION ALL
    SELECT 'error.correo.destinatario_no_empleado' AS clave, 'es' AS idioma, 'El destinatario no es un empleado activo con cuenta amaSón' AS valor
    UNION ALL
    SELECT 'error.correo.destinatario_no_empleado', 'en', 'The recipient is not an active employee with an amaSón account'
    UNION ALL
    SELECT 'error.paquete.estado_solo_por_qr' AS clave, 'es' AS idioma, 'El estado de un paquete solo cambia escaneando su QR (registrando un evento)' AS valor
    UNION ALL
    SELECT 'error.paquete.estado_solo_por_qr', 'en', 'A parcel status can only change by scanning its QR code'
    UNION ALL
    SELECT 'error.reclamacion.paquete_no_es_del_pedido' AS clave, 'es' AS idioma, 'El paquete no pertenece a ese pedido' AS valor
    UNION ALL
    SELECT 'error.reclamacion.paquete_no_es_del_pedido', 'en', 'The parcel does not belong to that order'
    UNION ALL
    SELECT 'error.paquete.mismo_estado' AS clave, 'es' AS idioma, 'El paquete ya está en ese estado' AS valor
    UNION ALL
    SELECT 'error.paquete.mismo_estado', 'en', 'The parcel is already in that status'
    UNION ALL
    SELECT 'error.reclamacion.pedido_no_es_del_cliente' AS clave, 'es' AS idioma, 'El pedido no es de ese cliente' AS valor
    UNION ALL
    SELECT 'error.reclamacion.pedido_no_es_del_cliente', 'en', 'The order does not belong to that customer'
    UNION ALL
    SELECT 'error.reclamacion.producto_no_esta_en_pedido' AS clave, 'es' AS idioma, 'El producto no está en ese pedido' AS valor
    UNION ALL
    SELECT 'error.reclamacion.producto_no_esta_en_pedido', 'en', 'The product is not in that order'
    UNION ALL
    SELECT 'error.actividad.no_se_puede_borrar' AS clave, 'es' AS idioma, 'El registro de actividad no se puede borrar' AS valor
    UNION ALL
    SELECT 'error.actividad.no_se_puede_borrar', 'en', 'The activity log cannot be deleted'
    UNION ALL
    SELECT 'error.actividad.no_se_puede_modificar' AS clave, 'es' AS idioma, 'El registro de actividad no se puede modificar' AS valor
    UNION ALL
    SELECT 'error.actividad.no_se_puede_modificar', 'en', 'The activity log cannot be modified'
    UNION ALL
    SELECT 'error.correo.remitente_aprobado' AS clave, 'es' AS idioma, 'El remitente está aprobado: el mensaje va a la bandeja, no a pendientes' AS valor
    UNION ALL
    SELECT 'error.correo.remitente_aprobado', 'en', 'The sender is approved: the message goes to the inbox, not to pending'
    UNION ALL
    SELECT 'error.correo.remitente_no_aprobado' AS clave, 'es' AS idioma, 'El remitente no está aprobado: el mensaje debe quedar retenido' AS valor
    UNION ALL
    SELECT 'error.correo.remitente_no_aprobado', 'en', 'The sender is not approved: the message must be held'
    UNION ALL
    SELECT 'error.correo.remitente_rechazado' AS clave, 'es' AS idioma, 'El remitente está rechazado: su correo no se entrega' AS valor
    UNION ALL
    SELECT 'error.correo.remitente_rechazado', 'en', 'The sender is rejected: their email is not delivered'
    UNION ALL
    SELECT 'error.ruta.repartidor_no_disponible' AS clave, 'es' AS idioma, 'El repartidor no está disponible ese día' AS valor
    UNION ALL
    SELECT 'error.ruta.repartidor_no_disponible', 'en', 'The driver is not available on that day'
    UNION ALL
    SELECT 'error.ruta.vehiculo_no_disponible' AS clave, 'es' AS idioma, 'El vehículo está en el taller o de baja' AS valor
    UNION ALL
    SELECT 'error.ruta.vehiculo_no_disponible', 'en', 'The vehicle is in the workshop or decommissioned'
    UNION ALL
    SELECT 'error.paquete.transicion_no_valida' AS clave, 'es' AS idioma, 'Ese cambio de estado no es posible para este paquete' AS valor
    UNION ALL
    SELECT 'error.paquete.transicion_no_valida', 'en', 'That status change is not possible for this parcel'
    UNION ALL
    SELECT 'error.correo.contacto_es_empleado' AS clave, 'es' AS idioma, 'Ese correo es de un empleado, no de un contacto externo' AS valor
    UNION ALL
    SELECT 'error.correo.contacto_es_empleado', 'en', 'That email belongs to an employee, not to an external contact'
    UNION ALL
    SELECT 'error.albaran.producto_no_esta_en_pedido' AS clave, 'es' AS idioma, 'Ese producto no está en el pedido del albarán' AS valor
    UNION ALL
    SELECT 'error.albaran.producto_no_esta_en_pedido', 'en', 'That product is not in the order of the delivery note'
    UNION ALL
    SELECT 'error.paquete.punto_incorrecto' AS clave, 'es' AS idioma, 'Este paquete no es para este punto de recogida' AS valor
    UNION ALL
    SELECT 'error.paquete.punto_incorrecto', 'en', 'This parcel is not for this pickup point'
    UNION ALL
    SELECT 'error.correo.falta_revisor' AS clave, 'es' AS idioma, 'Hay que indicar quién aprueba, rechaza o revoca el contacto' AS valor
    UNION ALL
    SELECT 'error.correo.falta_revisor', 'en', 'You must indicate who approves, rejects or revokes the contact'
    UNION ALL
    SELECT 'error.usuario.dominio_amason' AS clave, 'es' AS idioma, 'Solo las cuentas amaSón usan @amason.com, y todas lo usan' AS valor
    UNION ALL
    SELECT 'error.usuario.dominio_amason', 'en', 'Only amaSón accounts use @amason.com, and all of them do'
    UNION ALL
    SELECT 'error.usuario.etiqueta_no_valida' AS clave, 'es' AS idioma, 'El usuario de la cuenta amaSón solo puede tener letras minúsculas, números, puntos, guiones y guiones bajos' AS valor
    UNION ALL
    SELECT 'error.usuario.etiqueta_no_valida', 'en', 'The amaSón account user name can only contain lowercase letters, numbers, dots, hyphens and underscores'
    UNION ALL
    SELECT 'error.usuario.etiqueta_usada' AS clave, 'es' AS idioma, 'Ese usuario ya lo tiene o lo tuvo otra cuenta amaSón y no se puede reutilizar' AS valor
    UNION ALL
    SELECT 'error.usuario.etiqueta_usada', 'en', 'That user name belongs or belonged to another amaSón account and cannot be reused'
    UNION ALL
    SELECT 'error.usuario.cuenta_amason_no_cambia' AS clave, 'es' AS idioma, 'Una cuenta amaSón no puede cambiar de dirección ni de tipo' AS valor
    UNION ALL
    SELECT 'error.usuario.cuenta_amason_no_cambia', 'en', 'An amaSón account cannot change its address or type'
    UNION ALL
    SELECT 'error.usuario.etiqueta_no_cambia' AS clave, 'es' AS idioma, 'La etiqueta de correo de una cuenta no se puede cambiar' AS valor
    UNION ALL
    SELECT 'error.usuario.etiqueta_no_cambia', 'en', 'The mail tag of an account cannot be changed'
    UNION ALL
    SELECT 'error.usuario.cuenta_amason_no_se_borra' AS clave, 'es' AS idioma, 'Una cuenta amaSón no se borra: se desactiva' AS valor
    UNION ALL
    SELECT 'error.usuario.cuenta_amason_no_se_borra', 'en', 'An amaSón account is not deleted: it is deactivated'
    UNION ALL
    SELECT 'error.empleado.requiere_cuenta_amason' AS clave, 'es' AS idioma, 'Un empleado necesita una cuenta amaSón (usuario@amason.com)' AS valor
    UNION ALL
    SELECT 'error.empleado.requiere_cuenta_amason', 'en', 'An employee needs an amaSón account (user@amason.com)'
    UNION ALL
    SELECT 'error.correo.buzon_ya_usado' AS clave, 'es' AS idioma, 'Esa dirección ya es de un usuario o de un contacto y no puede ser el buzón de la empresa' AS valor
    UNION ALL
    SELECT 'error.correo.buzon_ya_usado', 'en', 'That address already belongs to a user or a contact and cannot be the company mailbox'
    UNION ALL
    SELECT 'error.correo.buzon_no_cambia' AS clave, 'es' AS idioma, 'El buzón de la empresa no cambia de dirección: desactívalo y crea otro' AS valor
    UNION ALL
    SELECT 'error.correo.buzon_no_cambia', 'en', 'The company mailbox cannot change its address: deactivate it and create another one'
    UNION ALL
    SELECT 'error.correo.email_no_valido' AS clave, 'es' AS idioma, 'La dirección de correo no es válida' AS valor
    UNION ALL
    SELECT 'error.correo.email_no_valido', 'en', 'The email address is not valid'
    UNION ALL
    SELECT 'error.correo.contacto_amason' AS clave, 'es' AS idioma, 'Una dirección @amason.com no es un correo real: no puede ser un contacto externo' AS valor
    UNION ALL
    SELECT 'error.correo.contacto_amason', 'en', 'An @amason.com address is not a real mailbox: it cannot be an external contact'
    UNION ALL
    SELECT 'error.correo.contacto_es_cuenta_empresa' AS clave, 'es' AS idioma, 'El buzón de la empresa no puede ser un contacto externo' AS valor
    UNION ALL
    SELECT 'error.correo.contacto_es_cuenta_empresa', 'en', 'The company mailbox cannot be an external contact'
    UNION ALL
    SELECT 'error.correo.revisor_sin_permiso' AS clave, 'es' AS idioma, 'Solo quien tiene el permiso de la lista de confianza puede aprobar, rechazar o revocar contactos' AS valor
    UNION ALL
    SELECT 'error.correo.revisor_sin_permiso', 'en', 'Only someone with the trusted list permission can approve, reject or revoke contacts'
    UNION ALL
    SELECT 'error.factura.cliente_distinto' AS clave, 'es' AS idioma, 'La factura debe ser para el cliente del pedido' AS valor
    UNION ALL
    SELECT 'error.factura.cliente_distinto', 'en', 'The invoice must be for the customer of the order'
    UNION ALL
    SELECT 'error.documento.version_no_puede_bajar' AS clave, 'es' AS idioma, 'La versión de un documento no puede bajar' AS valor
    UNION ALL
    SELECT 'error.documento.version_no_puede_bajar', 'en', 'A document version cannot go down'
    UNION ALL
    SELECT 'error.albaran.supera_cantidad' AS clave, 'es' AS idioma, 'Los albaranes superan la cantidad pedida' AS valor
    UNION ALL
    SELECT 'error.albaran.supera_cantidad', 'en', 'The delivery notes exceed the ordered quantity'
    UNION ALL
    SELECT 'error.producto.ajeno_sin_precio' AS clave, 'es' AS idioma, 'Los productos de otras empresas no llevan precio, stock ni proveedor' AS valor
    UNION ALL
    SELECT 'error.producto.ajeno_sin_precio', 'en', 'Products from other companies have no price, stock or supplier'
    UNION ALL
    SELECT 'error.producto.propio_requiere_precio' AS clave, 'es' AS idioma, 'Los productos propios necesitan precio, stock y proveedor' AS valor
    UNION ALL
    SELECT 'error.producto.propio_requiere_precio', 'en', 'Own products need a price, stock and supplier'
    UNION ALL
    SELECT 'error.stock.insuficiente' AS clave, 'es' AS idioma, 'No hay stock suficiente de este producto' AS valor
    UNION ALL
    SELECT 'error.stock.insuficiente', 'en', 'There is not enough stock of this product'
    UNION ALL
    SELECT 'error.compra.cerrada_sin_lineas' AS clave, 'es' AS idioma, 'No se pueden añadir productos a una compra recibida o cancelada' AS valor
    UNION ALL
    SELECT 'error.compra.cerrada_sin_lineas', 'en', 'Products cannot be added to a received or cancelled purchase'
    UNION ALL
    SELECT 'error.correo.sin_permiso_externo' AS clave, 'es' AS idioma, 'No tienes permiso para escribir fuera de la empresa' AS valor
    UNION ALL
    SELECT 'error.correo.sin_permiso_externo', 'en', 'You do not have permission to write outside the company'
    UNION ALL
    SELECT 'error.paquete.falta_dni_firma' AS clave, 'es' AS idioma, 'Para entregar el paquete hacen falta el DNI y la firma de quien lo recoge' AS valor
    UNION ALL
    SELECT 'error.paquete.falta_dni_firma', 'en', 'To deliver the parcel, the ID and signature of the recipient are required'
    UNION ALL
    SELECT 'error.solicitud.falta_respuesta' AS clave, 'es' AS idioma, 'Para responder una solicitud hacen falta la respuesta y quién responde' AS valor
    UNION ALL
    SELECT 'error.solicitud.falta_respuesta', 'en', 'To answer a request, the answer and who answers are required'
    UNION ALL
    SELECT 'error.usuario.correo_corporativo_solo_empleados' AS clave, 'es' AS idioma, 'Solo los empleados pueden tener un correo corporativo' AS valor
    UNION ALL
    SELECT 'error.usuario.correo_corporativo_solo_empleados', 'en', 'Only employees can have a corporate email'
    UNION ALL
    SELECT 'error.stock.solo_productos_propios' AS clave, 'es' AS idioma, 'Solo los productos propios tienen stock' AS valor
    UNION ALL
    SELECT 'error.stock.solo_productos_propios', 'en', 'Only own products have stock'
    UNION ALL
    SELECT 'error.compra.solo_productos_propios' AS clave, 'es' AS idioma, 'Solo se compran productos propios' AS valor
    UNION ALL
    SELECT 'error.compra.solo_productos_propios', 'en', 'Only own products can be purchased'
    UNION ALL
    SELECT 'error.factura.pedido_no_entregado' AS clave, 'es' AS idioma, 'Solo se puede facturar un pedido entregado' AS valor
    UNION ALL
    SELECT 'error.factura.pedido_no_entregado', 'en', 'Only a delivered order can be invoiced'
    UNION ALL
    SELECT 'error.correo.revocar_solo_aprobado' AS clave, 'es' AS idioma, 'Solo se puede revocar un contacto aprobado' AS valor
    UNION ALL
    SELECT 'error.correo.revocar_solo_aprobado', 'en', 'Only an approved contact can be revoked'
    UNION ALL
    SELECT 'error.pedido.solo_productos_propios' AS clave, 'es' AS idioma, 'Solo se venden productos propios y activos' AS valor
    UNION ALL
    SELECT 'error.pedido.solo_productos_propios', 'en', 'Only own and active products are sold'
    UNION ALL
    SELECT 'error.correo.remitente_sin_cuenta_amason' AS clave, 'es' AS idioma, 'Solo un empleado activo con cuenta amaSón puede escribir mensajes' AS valor
    UNION ALL
    SELECT 'error.correo.remitente_sin_cuenta_amason', 'en', 'Only an active employee with an amaSón account can write messages'
    UNION ALL
    SELECT 'error.correo.sin_cuenta_empresa' AS clave, 'es' AS idioma, 'No hay ningún buzón de empresa activo para enviar correo externo' AS valor
    UNION ALL
    SELECT 'error.correo.sin_cuenta_empresa', 'en', 'There is no active company mailbox to send external mail'
    UNION ALL
    SELECT 'error.correo.respuesta_otro_tipo' AS clave, 'es' AS idioma, 'Una respuesta tiene que seguir en el mismo tipo de conversación (interna o externa)' AS valor
    UNION ALL
    SELECT 'error.correo.respuesta_otro_tipo', 'en', 'A reply must stay in the same kind of conversation (internal or external)'
    UNION ALL
    SELECT 'error.correo.interno_solo_cuentas_amason' AS clave, 'es' AS idioma, 'El correo interno solo va a cuentas amaSón' AS valor
    UNION ALL
    SELECT 'error.correo.interno_solo_cuentas_amason', 'en', 'Internal mail only goes to amaSón accounts'
    UNION ALL
    SELECT 'error.correo.externo_solo_contactos' AS clave, 'es' AS idioma, 'Un correo externo solo va a contactos externos: no se mezcla con destinatarios internos' AS valor
    UNION ALL
    SELECT 'error.correo.externo_solo_contactos', 'en', 'External mail only goes to external contacts: it is not mixed with internal recipients'
    UNION ALL
    SELECT 'error.correo.destinatario_sin_correo_externo' AS clave, 'es' AS idioma, 'Ese empleado no puede recibir correo de fuera de la empresa' AS valor
    UNION ALL
    SELECT 'error.correo.destinatario_sin_correo_externo', 'en', 'That employee cannot receive mail from outside the company'
    UNION ALL
    SELECT 'error.correo.retenido_no_pendiente' AS clave, 'es' AS idioma, 'Ese correo ya no está retenido' AS valor
    UNION ALL
    SELECT 'error.correo.retenido_no_pendiente', 'en', 'That mail is no longer held'
    UNION ALL
    SELECT 'error.cliente.correo_corporativo' AS clave, 'es' AS idioma, 'Un cliente no puede tener un correo corporativo' AS valor
    UNION ALL
    SELECT 'error.cliente.correo_corporativo', 'en', 'A customer cannot have a corporate email'
    UNION ALL
    SELECT 'error.correo.entrante_solo_empleados' AS clave, 'es' AS idioma, 'Un mensaje entrante solo puede ir a un empleado' AS valor
    UNION ALL
    SELECT 'error.correo.entrante_solo_empleados', 'en', 'An incoming message can only go to an employee'
    UNION ALL
    SELECT 'error.paquete.solo_entrega_el_punto' AS clave, 'es' AS idioma, 'Un paquete que está en un punto de recogida solo lo puede entregar ese punto' AS valor
    UNION ALL
    SELECT 'error.paquete.solo_entrega_el_punto', 'en', 'A parcel at a pickup point can only be delivered by that point'
    UNION ALL
    SELECT 'error.pedido.envio_sin_productos' AS clave, 'es' AS idioma, 'Un pedido de envío no lleva productos' AS valor
    UNION ALL
    SELECT 'error.pedido.envio_sin_productos', 'en', 'A shipping order has no products'
    UNION ALL
    SELECT 'error.punto.correo_personal' AS clave, 'es' AS idioma, 'Un punto de recogida se registra con su correo personal' AS valor
    UNION ALL
    SELECT 'error.punto.correo_personal', 'en', 'A pickup point registers with its personal email'
    UNION ALL
    SELECT 'error.compra.cerrada_sin_cambios' AS clave, 'es' AS idioma, 'Una compra recibida o cancelada ya no cambia de estado' AS valor
    UNION ALL
    SELECT 'error.compra.cerrada_sin_cambios', 'en', 'A received or cancelled purchase can no longer change status'
    UNION ALL
    SELECT 'error.reclamacion.solo_reabrir' AS clave, 'es' AS idioma, 'Una reclamación cerrada solo se puede reabrir (en_curso)' AS valor
    UNION ALL
    SELECT 'error.reclamacion.solo_reabrir', 'en', 'A closed claim can only be reopened (in progress)'
    UNION ALL
    SELECT 'error.reclamacion.nueva_abierta' AS clave, 'es' AS idioma, 'Una reclamación nueva empieza siempre abierta' AS valor
    UNION ALL
    SELECT 'error.reclamacion.nueva_abierta', 'en', 'A new claim always starts open'
    UNION ALL
    SELECT 'error.contenido.texto_demasiado_largo' AS clave, 'es' AS idioma, 'El texto supera la longitud máxima permitida' AS valor
    UNION ALL
    SELECT 'error.contenido.texto_demasiado_largo', 'en', 'The text exceeds the maximum length allowed'
    UNION ALL
    SELECT 'error.contenido.texto_no_editable' AS clave, 'es' AS idioma, 'Este texto no se puede editar' AS valor
    UNION ALL
    SELECT 'error.contenido.texto_no_editable', 'en', 'This text cannot be edited'
    UNION ALL
    SELECT 'error.contenido.imagen_en_manual' AS clave, 'es' AS idioma, 'No se puede desactivar una imagen que se usa en el manual' AS valor
    UNION ALL
    SELECT 'error.contenido.imagen_en_manual', 'en', 'An image used in the manual cannot be deactivated'
    UNION ALL
    SELECT 'error.contenido.idioma_defecto_inactivo' AS clave, 'es' AS idioma, 'El idioma por defecto no se puede desactivar' AS valor
    UNION ALL
    SELECT 'error.contenido.idioma_defecto_inactivo', 'en', 'The default language cannot be deactivated'
    UNION ALL
    SELECT 'error.manual.seccion_circular' AS clave, 'es' AS idioma, 'Una sección no puede estar dentro de sí misma' AS valor
    UNION ALL
    SELECT 'error.manual.seccion_circular', 'en', 'A section cannot be inside itself'
    UNION ALL
    SELECT 'error.manual.sin_texto_defecto' AS clave, 'es' AS idioma, 'La sección necesita su texto en el idioma por defecto para publicarse' AS valor
    UNION ALL
    SELECT 'error.manual.sin_texto_defecto', 'en', 'The section needs its text in the default language to be published'
    UNION ALL
    SELECT 'aviso.paquete.enviado' AS clave, 'es' AS idioma, 'Tu paquete ha salido del almacén' AS valor
    UNION ALL
    SELECT 'aviso.paquete.enviado', 'en', 'Your parcel has left the warehouse'
    UNION ALL
    SELECT 'aviso.paquete.enviado.asunto' AS clave, 'es' AS idioma, 'amaSón · Tu paquete ha salido del almacén' AS valor
    UNION ALL
    SELECT 'aviso.paquete.enviado.asunto', 'en', 'amaSón · Your parcel has left the warehouse'
    UNION ALL
    SELECT 'aviso.paquete.enviado.cuerpo' AS clave, 'es' AS idioma, 'Tu paquete ha salido del almacén. Número de seguimiento: {numero}' AS valor
    UNION ALL
    SELECT 'aviso.paquete.enviado.cuerpo', 'en', 'Your parcel has left the warehouse. Tracking number: {numero}'
    UNION ALL
    SELECT 'aviso.paquete.en_reparto' AS clave, 'es' AS idioma, 'Tu paquete está en reparto' AS valor
    UNION ALL
    SELECT 'aviso.paquete.en_reparto', 'en', 'Your parcel is out for delivery'
    UNION ALL
    SELECT 'aviso.paquete.en_reparto.asunto' AS clave, 'es' AS idioma, 'amaSón · Tu paquete está en reparto' AS valor
    UNION ALL
    SELECT 'aviso.paquete.en_reparto.asunto', 'en', 'amaSón · Your parcel is out for delivery'
    UNION ALL
    SELECT 'aviso.paquete.en_reparto.cuerpo' AS clave, 'es' AS idioma, 'Tu paquete está en reparto. Número de seguimiento: {numero}' AS valor
    UNION ALL
    SELECT 'aviso.paquete.en_reparto.cuerpo', 'en', 'Your parcel is out for delivery. Tracking number: {numero}'
    UNION ALL
    SELECT 'aviso.paquete.en_punto_recogida' AS clave, 'es' AS idioma, 'Tu paquete ya está en el punto de recogida' AS valor
    UNION ALL
    SELECT 'aviso.paquete.en_punto_recogida', 'en', 'Your parcel is ready at the pickup point'
    UNION ALL
    SELECT 'aviso.paquete.en_punto_recogida.asunto' AS clave, 'es' AS idioma, 'amaSón · Tu paquete ya está en el punto de recogida' AS valor
    UNION ALL
    SELECT 'aviso.paquete.en_punto_recogida.asunto', 'en', 'amaSón · Your parcel is ready at the pickup point'
    UNION ALL
    SELECT 'aviso.paquete.en_punto_recogida.cuerpo' AS clave, 'es' AS idioma, 'Tu paquete ya está en el punto de recogida. Número de seguimiento: {numero}' AS valor
    UNION ALL
    SELECT 'aviso.paquete.en_punto_recogida.cuerpo', 'en', 'Your parcel is ready at the pickup point. Tracking number: {numero}'
    UNION ALL
    SELECT 'aviso.paquete.entregado' AS clave, 'es' AS idioma, 'Tu paquete se ha entregado' AS valor
    UNION ALL
    SELECT 'aviso.paquete.entregado', 'en', 'Your parcel has been delivered'
    UNION ALL
    SELECT 'aviso.paquete.entregado.asunto' AS clave, 'es' AS idioma, 'amaSón · Tu paquete se ha entregado' AS valor
    UNION ALL
    SELECT 'aviso.paquete.entregado.asunto', 'en', 'amaSón · Your parcel has been delivered'
    UNION ALL
    SELECT 'aviso.paquete.entregado.cuerpo' AS clave, 'es' AS idioma, 'Tu paquete se ha entregado. Número de seguimiento: {numero}' AS valor
    UNION ALL
    SELECT 'aviso.paquete.entregado.cuerpo', 'en', 'Your parcel has been delivered. Tracking number: {numero}'
    UNION ALL
    SELECT 'aviso.paquete.cancelado' AS clave, 'es' AS idioma, 'Tu pedido se ha cancelado' AS valor
    UNION ALL
    SELECT 'aviso.paquete.cancelado', 'en', 'Your order has been cancelled'
    UNION ALL
    SELECT 'aviso.paquete.cancelado.asunto' AS clave, 'es' AS idioma, 'amaSón · Tu pedido se ha cancelado' AS valor
    UNION ALL
    SELECT 'aviso.paquete.cancelado.asunto', 'en', 'amaSón · Your order has been cancelled'
    UNION ALL
    SELECT 'aviso.paquete.cancelado.cuerpo' AS clave, 'es' AS idioma, 'Tu pedido se ha cancelado. Número de seguimiento: {numero}' AS valor
    UNION ALL
    SELECT 'aviso.paquete.cancelado.cuerpo', 'en', 'Your order has been cancelled. Tracking number: {numero}'
    UNION ALL
    SELECT 'aviso.paquete.devuelto' AS clave, 'es' AS idioma, 'Tu paquete se ha devuelto' AS valor
    UNION ALL
    SELECT 'aviso.paquete.devuelto', 'en', 'Your parcel has been returned'
    UNION ALL
    SELECT 'aviso.paquete.devuelto.asunto' AS clave, 'es' AS idioma, 'amaSón · Tu paquete se ha devuelto' AS valor
    UNION ALL
    SELECT 'aviso.paquete.devuelto.asunto', 'en', 'amaSón · Your parcel has been returned'
    UNION ALL
    SELECT 'aviso.paquete.devuelto.cuerpo' AS clave, 'es' AS idioma, 'Tu paquete se ha devuelto. Número de seguimiento: {numero}' AS valor
    UNION ALL
    SELECT 'aviso.paquete.devuelto.cuerpo', 'en', 'Your parcel has been returned. Tracking number: {numero}'
    UNION ALL
    SELECT 'aviso.paquete.en_preparacion' AS clave, 'es' AS idioma, 'Tu paquete se está preparando' AS valor
    UNION ALL
    SELECT 'aviso.paquete.en_preparacion', 'en', 'Your parcel is being prepared'
    UNION ALL
    SELECT 'aviso.paquete.en_preparacion.asunto' AS clave, 'es' AS idioma, 'amaSón · Tu paquete se está preparando' AS valor
    UNION ALL
    SELECT 'aviso.paquete.en_preparacion.asunto', 'en', 'amaSón · Your parcel is being prepared'
    UNION ALL
    SELECT 'aviso.paquete.en_preparacion.cuerpo' AS clave, 'es' AS idioma, 'Tu paquete se está preparando. Número de seguimiento: {numero}' AS valor
    UNION ALL
    SELECT 'aviso.paquete.en_preparacion.cuerpo', 'en', 'Your parcel is being prepared. Tracking number: {numero}'
    UNION ALL
    SELECT 'alerta.paquete_cancelado_repartidor' AS clave, 'es' AS idioma, 'Paquete {numero} cancelado: no lo entregues y devuélvelo al almacén' AS valor
    UNION ALL
    SELECT 'alerta.paquete_cancelado_repartidor', 'en', 'Parcel {numero} cancelled: do not deliver it and return it to the warehouse'
    UNION ALL
    SELECT 'alerta.stock_bajo' AS clave, 'es' AS idioma, 'Stock bajo: {producto} (quedan {stock})' AS valor
    UNION ALL
    SELECT 'alerta.stock_bajo', 'en', 'Low stock: {producto} ({stock} left)'
    UNION ALL
    SELECT 'alerta.cambio_datos.producto' AS clave, 'es' AS idioma, 'Se han modificado los datos del producto {nombre}' AS valor
    UNION ALL
    SELECT 'alerta.cambio_datos.producto', 'en', 'The details of product {nombre} have been changed'
    UNION ALL
    SELECT 'alerta.cambio_datos.cliente' AS clave, 'es' AS idioma, 'Se han modificado los datos del cliente {nombre}' AS valor
    UNION ALL
    SELECT 'alerta.cambio_datos.cliente', 'en', 'The details of customer {nombre} have been changed'
    UNION ALL
    SELECT 'alerta.cambio_datos.proveedor' AS clave, 'es' AS idioma, 'Se han modificado los datos del proveedor {nombre}' AS valor
    UNION ALL
    SELECT 'alerta.cambio_datos.proveedor', 'en', 'The details of supplier {nombre} have been changed'
    UNION ALL
    SELECT 'alerta.incidencia_paquete' AS clave, 'es' AS idioma, 'Incidencia en la entrega: {tipo}' AS valor
    UNION ALL
    SELECT 'alerta.incidencia_paquete', 'en', 'Delivery incident: {tipo}'
    UNION ALL
    SELECT 'alerta.contacto_pendiente' AS clave, 'es' AS idioma, 'Contacto pendiente de aprobar: {email}' AS valor
    UNION ALL
    SELECT 'alerta.contacto_pendiente', 'en', 'Contact pending approval: {email}'
    UNION ALL
    SELECT 'alerta.respuesta_solicitud' AS clave, 'es' AS idioma, 'Han respondido a tu solicitud: {asunto}' AS valor
    UNION ALL
    SELECT 'alerta.respuesta_solicitud', 'en', 'Your request has been answered: {asunto}'
    UNION ALL
    SELECT 'alerta.factura_vencida' AS clave, 'es' AS idioma, 'Factura vencida sin pagar: {numero}' AS valor
    UNION ALL
    SELECT 'alerta.factura_vencida', 'en', 'Overdue unpaid invoice: {numero}'
    UNION ALL
    SELECT 'alerta.paquete_sin_recoger' AS clave, 'es' AS idioma, 'Paquete {numero} sin recoger desde hace más de {dias} días' AS valor
    UNION ALL
    SELECT 'alerta.paquete_sin_recoger', 'en', 'Parcel {numero} not collected for more than {dias} days'
    UNION ALL
    SELECT 'alerta.reclamacion_nueva' AS clave, 'es' AS idioma, 'Nueva reclamación {numero} ({prioridad}): {asunto}' AS valor
    UNION ALL
    SELECT 'alerta.reclamacion_nueva', 'en', 'New claim {numero} ({prioridad}): {asunto}'
    UNION ALL
    SELECT 'alerta.reclamacion_reasignada' AS clave, 'es' AS idioma, 'Te han pasado la reclamación {numero}: {asunto}' AS valor
    UNION ALL
    SELECT 'alerta.reclamacion_reasignada', 'en', 'Claim {numero} has been passed to you: {asunto}'
    UNION ALL
    SELECT 'alerta.reclamacion_asignada' AS clave, 'es' AS idioma, 'Tienes asignada la reclamación {numero}: {asunto}' AS valor
    UNION ALL
    SELECT 'alerta.reclamacion_asignada', 'en', 'You have been assigned claim {numero}: {asunto}'
    UNION ALL
    SELECT 'alerta.reclamacion_vencida' AS clave, 'es' AS idioma, 'Reclamación {numero} sin resolver: venció el {fecha}' AS valor
    UNION ALL
    SELECT 'alerta.reclamacion_vencida', 'en', 'Claim {numero} unresolved: it was due on {fecha}'
    UNION ALL
    SELECT 'reclamacion.registrada' AS clave, 'es' AS idioma, 'Reclamación registrada' AS valor
    UNION ALL
    SELECT 'reclamacion.registrada', 'en', 'Claim registered'
    UNION ALL
    SELECT 'stock.motivo.compra' AS clave, 'es' AS idioma, 'Compra {numero}' AS valor
    UNION ALL
    SELECT 'stock.motivo.compra', 'en', 'Purchase {numero}'
    UNION ALL
    SELECT 'stock.motivo.pedido' AS clave, 'es' AS idioma, 'Pedido {numero}' AS valor
    UNION ALL
    SELECT 'stock.motivo.pedido', 'en', 'Order {numero}'
    UNION ALL
    SELECT 'stock.motivo.cancelacion' AS clave, 'es' AS idioma, 'Cancelación del pedido {numero}' AS valor
    UNION ALL
    SELECT 'stock.motivo.cancelacion', 'en', 'Cancellation of order {numero}'
) v
JOIN texto t  ON t.clave = v.clave
JOIN idioma i ON i.codigo = v.idioma;
