-- =====================================================================
-- amaSón · Base de datos (MySQL 8) · v9: esquema completo con gestión de reclamaciones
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

CREATE TABLE departamento (
    id_departamento INT AUTO_INCREMENT PRIMARY KEY,
    nombre          VARCHAR(50)  NOT NULL UNIQUE,
    descripcion     VARCHAR(255),
    alias_correo    VARCHAR(30)  NULL UNIQUE,   -- "+departamento" opcional y solo estético: nombre.amason+logistica@gmail.com
    CONSTRAINT chk_departamento_alias CHECK (alias_correo IS NULL OR alias_correo REGEXP '^[a-z0-9]+$')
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
    nombre_usuario VARCHAR(50)  NULL UNIQUE,   -- para entrar sin correo (repartidores)
    email          VARCHAR(150) NULL UNIQUE,   -- corporativo (Gmail de la empresa) o personal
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
    -- Dirección limpia, sin "+algo" y en minúsculas: evita dar de alta dos veces el mismo buzón
    email_base     VARCHAR(150) AS (LOWER(CONCAT(
                       SUBSTRING_INDEX(SUBSTRING_INDEX(email, '@', 1), '+', 1), '@',
                       SUBSTRING_INDEX(email, '@', -1)))) STORED,
    UNIQUE KEY uq_usuario_email_base (email_base),
    CONSTRAINT fk_usuario_rol FOREIGN KEY (id_rol) REFERENCES rol (id_rol),
    CONSTRAINT chk_usuario_acceso CHECK (email IS NOT NULL OR nombre_usuario IS NOT NULL),
    CONSTRAINT chk_usuario_tipo_email CHECK ((email IS NULL) = (tipo_email IS NULL))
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
    precio       DECIMAL(10,2) NULL,   -- solo productos propios, sin IVA
    iva_porcentaje DECIMAL(5,2) NOT NULL DEFAULT 21.00,
    stock        INT           NULL,   -- solo productos propios
    stock_minimo INT           NULL,   -- solo productos propios
    peso_kg      DECIMAL(6,2)  NOT NULL,
    alto_cm      DECIMAL(6,2),
    ancho_cm     DECIMAL(6,2),
    largo_cm     DECIMAL(6,2),
    fragil       BOOLEAN       NOT NULL DEFAULT FALSE,
    activo       BOOLEAN       NOT NULL DEFAULT TRUE,
    id_proveedor INT           NULL,   -- solo productos propios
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
    tipo         ENUM('furgoneta', 'moto', 'camion') NOT NULL,
    capacidad_kg DECIMAL(8,2) NOT NULL,
    kilometros   INT          NOT NULL DEFAULT 0,
    estado       ENUM('disponible', 'en_ruta', 'taller', 'baja') NOT NULL DEFAULT 'disponible'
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
    CONSTRAINT fk_paquete_empresa FOREIGN KEY (id_empresa) REFERENCES empresa (id_empresa),
    CONSTRAINT fk_paquete_cliente FOREIGN KEY (id_cliente) REFERENCES cliente (id_cliente),
    CONSTRAINT fk_paquete_pedido  FOREIGN KEY (id_pedido)  REFERENCES pedido (id_pedido),
    CONSTRAINT fk_paquete_tarifa  FOREIGN KEY (id_tarifa)  REFERENCES tarifa (id_tarifa),
    CONSTRAINT fk_paquete_ruta    FOREIGN KEY (id_ruta)    REFERENCES ruta (id_ruta),
    CONSTRAINT fk_paquete_punto   FOREIGN KEY (id_punto)   REFERENCES punto_colaborador (id_usuario),
    CONSTRAINT chk_paquete_codigo CHECK (codigo_recogida REGEXP '^[0-9]{4}$'),
    CONSTRAINT chk_paquete_punto_previsto CHECK (tipo_entrega = 'domicilio' OR id_punto IS NOT NULL),
    CONSTRAINT chk_paquete_punto_real     CHECK (entregado_en IS NULL OR entregado_en = 'domicilio' OR id_punto IS NOT NULL),
    CONSTRAINT chk_paquete_entregado      CHECK (estado <> 'entregado' OR entregado_en IS NOT NULL)   -- un paquete entregado debe decir dónde
) ENGINE=InnoDB;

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

-- Cuenta de Gmail de cada empleado con correo corporativo. La crea la empresa; el empleado nunca
-- conoce su contraseña. La API la usa para enviar (SMTP) y recibir (IMAP).
CREATE TABLE cuenta_correo (
    id_cuenta_correo        INT AUTO_INCREMENT PRIMARY KEY,
    id_usuario              INT           NOT NULL UNIQUE,
    email                   VARCHAR(150)  NOT NULL UNIQUE,
    password_app_cifrada    VARBINARY(512) NOT NULL,   -- contraseña de aplicación de Gmail, cifrada por la API (la clave va en user-secrets, nunca en Git)
    activa                  BOOLEAN       NOT NULL DEFAULT TRUE,
    ultima_sincronizacion   DATETIME      NULL,        -- última revisión por IMAP
    ultimo_uid_imap         BIGINT        NULL,        -- último mensaje leído, para no repetir
    CONSTRAINT fk_cuentacorreo_usuario FOREIGN KEY (id_usuario) REFERENCES usuario (id_usuario)
) ENGINE=InnoDB;

-- Lista de confianza: direcciones de fuera de la empresa a las que se puede escribir
-- y cuyos correos se entregan. Las aprueba, rechaza o revoca el jefe de administración.
CREATE TABLE contacto_externo (
    id_contacto_externo INT AUTO_INCREMENT PRIMARY KEY,
    email               VARCHAR(150) NOT NULL UNIQUE,
    nombre              VARCHAR(150) NULL,
    origen              ENUM('correo_recibido', 'punto_recogida', 'cliente', 'manual') NOT NULL,
    id_usuario          INT          NULL,   -- si es un punto de recogida u otro usuario de la app
    id_cliente          INT          NULL,   -- si es un cliente
    estado              ENUM('pendiente', 'aprobado', 'rechazado', 'revocado') NOT NULL DEFAULT 'pendiente',
    fecha_alta          DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    revisado_por        INT          NULL,
    fecha_revision      DATETIME     NULL,
    CONSTRAINT fk_contacto_usuario  FOREIGN KEY (id_usuario)   REFERENCES usuario (id_usuario),
    CONSTRAINT fk_contacto_cliente  FOREIGN KEY (id_cliente)   REFERENCES cliente (id_cliente),
    CONSTRAINT fk_contacto_revisado FOREIGN KEY (revisado_por) REFERENCES empleado (id_usuario),
    INDEX idx_contacto_estado (estado)
) ENGINE=InnoDB;

-- Mensajes del webmail. Saliente: lo escribe un empleado. Entrante: llega de fuera por IMAP.
CREATE TABLE mensaje (
    id_mensaje          INT AUTO_INCREMENT PRIMARY KEY,
    sentido             ENUM('saliente', 'entrante') NOT NULL,
    id_remitente        INT          NULL,   -- empleado que lo escribe (saliente) o que lo envía desde la app
    id_contacto_externo INT          NULL,   -- remitente de fuera (entrante)
    asunto              VARCHAR(200) NOT NULL,
    cuerpo              TEXT,                -- el de fuera se muestra siempre como texto, nunca como HTML
    fecha               DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    borrador            BOOLEAN      NOT NULL DEFAULT FALSE,
    message_id          VARCHAR(255) NULL UNIQUE,   -- identificador del correo en Gmail, para no duplicarlo
    CONSTRAINT fk_mensaje_remitente FOREIGN KEY (id_remitente)        REFERENCES usuario (id_usuario),
    CONSTRAINT fk_mensaje_contacto  FOREIGN KEY (id_contacto_externo) REFERENCES contacto_externo (id_contacto_externo),
    CONSTRAINT chk_mensaje_remitente CHECK (
        (sentido = 'saliente' AND id_remitente IS NOT NULL AND id_contacto_externo IS NULL) OR
        (sentido = 'entrante' AND id_contacto_externo IS NOT NULL)
    )
) ENGINE=InnoDB;

-- Cada destinatario es un empleado O un contacto externo aprobado, nunca los dos.
CREATE TABLE mensaje_destinatario (
    id_mensaje_destinatario INT AUTO_INCREMENT PRIMARY KEY,
    id_mensaje              INT          NOT NULL,
    id_usuario              INT          NULL,
    id_contacto_externo     INT          NULL,
    direccion_envio         VARCHAR(150) NULL,   -- dirección real usada (con "+departamento" si se quiere)
    leido                   BOOLEAN      NOT NULL DEFAULT FALSE,
    carpeta                 ENUM('entrada', 'archivados', 'papelera') NOT NULL DEFAULT 'entrada',
    CONSTRAINT fk_destinatario_mensaje  FOREIGN KEY (id_mensaje)          REFERENCES mensaje (id_mensaje),
    CONSTRAINT fk_destinatario_usuario  FOREIGN KEY (id_usuario)          REFERENCES usuario (id_usuario),
    CONSTRAINT fk_destinatario_contacto FOREIGN KEY (id_contacto_externo) REFERENCES contacto_externo (id_contacto_externo),
    CONSTRAINT chk_destinatario_uno CHECK ((id_usuario IS NULL) <> (id_contacto_externo IS NULL))
) ENGINE=InnoDB;

-- Correos recibidos de remitentes que no están aprobados: esperan aquí hasta que se aprueba o rechaza el contacto
CREATE TABLE mensaje_retenido (
    id_mensaje_retenido INT AUTO_INCREMENT PRIMARY KEY,
    id_cuenta_correo    INT          NOT NULL,   -- cuenta que lo recibió
    id_contacto_externo INT          NOT NULL,   -- remitente (pendiente, rechazado o revocado)
    asunto              VARCHAR(200) NOT NULL,
    cuerpo              TEXT,
    fecha_recepcion     DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    message_id          VARCHAR(255) NULL UNIQUE,
    estado              ENUM('retenido', 'entregado', 'descartado') NOT NULL DEFAULT 'retenido',
    id_mensaje          INT          NULL,   -- mensaje creado al entregarlo
    CONSTRAINT fk_retenido_cuenta   FOREIGN KEY (id_cuenta_correo)    REFERENCES cuenta_correo (id_cuenta_correo),
    CONSTRAINT fk_retenido_contacto FOREIGN KEY (id_contacto_externo) REFERENCES contacto_externo (id_contacto_externo),
    CONSTRAINT fk_retenido_mensaje  FOREIGN KEY (id_mensaje)          REFERENCES mensaje (id_mensaje)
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
    mensaje    VARCHAR(255) NOT NULL,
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
    asunto         VARCHAR(200) NOT NULL,
    cuerpo         TEXT         NOT NULL,
    id_paquete     INT          NULL,
    estado         ENUM('pendiente', 'enviada', 'error') NOT NULL DEFAULT 'pendiente',
    intentos       TINYINT      NOT NULL DEFAULT 0,
    error          VARCHAR(255) NULL,
    fecha_creacion DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    fecha_envio    DATETIME     NULL,
    CONSTRAINT fk_notificacion_paquete FOREIGN KEY (id_paquete) REFERENCES paquete (id_paquete),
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
    ('lista_confianza',  'correo', 'Aprobar, rechazar y revocar contactos externos de la lista de confianza');

-- ---------------------------------------------------------------------
-- 9 · Reglas que no se pueden expresar con CHECK
-- ---------------------------------------------------------------------

DELIMITER //

-- Dirección limpia: sin "+lo que sea" y en minúsculas (juan.amason+ventas@gmail.com -> juan.amason@gmail.com)
CREATE FUNCTION fn_correo_base(p_email VARCHAR(150))
RETURNS VARCHAR(150) DETERMINISTIC
BEGIN
    RETURN LOWER(CONCAT(SUBSTRING_INDEX(SUBSTRING_INDEX(p_email, '@', 1), '+', 1), '@', SUBSTRING_INDEX(p_email, '@', -1)));
END//

-- Dirección a la que se envía a un empleado. El "+departamento" es opcional y solo estético
CREATE FUNCTION fn_direccion_envio(p_id_usuario INT)
RETURNS VARCHAR(150) READS SQL DATA
BEGIN
    DECLARE v_email VARCHAR(150);
    DECLARE v_alias VARCHAR(30);
    SELECT u.email, d.alias_correo INTO v_email, v_alias
    FROM usuario u
    LEFT JOIN empleado e     ON e.id_usuario = u.id_usuario
    LEFT JOIN departamento d ON d.id_departamento = e.id_departamento
    WHERE u.id_usuario = p_id_usuario;
    IF v_alias IS NULL OR v_email IS NULL THEN
        RETURN v_email;
    END IF;
    RETURN CONCAT(SUBSTRING_INDEX(v_email, '@', 1), '+', v_alias, '@', SUBSTRING_INDEX(v_email, '@', -1));
END//

-- Una cuenta de Gmail solo puede ser de un empleado con correo corporativo, y debe ser su propio correo
CREATE TRIGGER trg_cuenta_correo_ins BEFORE INSERT ON cuenta_correo
FOR EACH ROW
BEGIN
    IF NOT EXISTS (SELECT 1 FROM usuario u JOIN empleado e ON e.id_usuario = u.id_usuario
                   WHERE u.id_usuario = NEW.id_usuario AND u.tipo_email = 'corporativo'
                     AND u.email_base = fn_correo_base(NEW.email)) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'La cuenta de correo debe ser el correo corporativo de un empleado';
    END IF;
    SET NEW.email = fn_correo_base(NEW.email);
END//

-- Un correo corporativo solo lo puede tener un empleado
CREATE TRIGGER trg_usuario_tipo_email_upd BEFORE UPDATE ON usuario
FOR EACH ROW
BEGIN
    IF NEW.tipo_email = 'corporativo'
       AND NOT EXISTS (SELECT 1 FROM empleado WHERE id_usuario = NEW.id_usuario) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Solo los empleados pueden tener un correo corporativo';
    END IF;
    -- Si cambia el buzón, la cuenta deja de estar validada
    IF NOT (NEW.email <=> OLD.email) AND NOT (fn_correo_base(NEW.email) <=> OLD.email_base) THEN
        SET NEW.validado = FALSE;
    END IF;
END//

-- Clientes y puntos de recogida usan siempre su correo personal
CREATE TRIGGER trg_cliente_tipo_email BEFORE INSERT ON cliente
FOR EACH ROW
BEGIN
    IF NEW.id_usuario IS NOT NULL
       AND (SELECT tipo_email FROM usuario WHERE id_usuario = NEW.id_usuario) = 'corporativo' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Un cliente no puede tener un correo corporativo';
    END IF;
END//

CREATE TRIGGER trg_punto_tipo_email BEFORE INSERT ON punto_colaborador
FOR EACH ROW
BEGIN
    IF (SELECT tipo_email FROM usuario WHERE id_usuario = NEW.id_usuario) = 'corporativo' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Un punto de recogida se registra con su correo personal';
    END IF;
END//

-- Al validar un punto de recogida, se propone automáticamente para la lista de confianza
CREATE TRIGGER trg_punto_propuesta_lista AFTER UPDATE ON punto_colaborador
FOR EACH ROW
BEGIN
    DECLARE v_email VARCHAR(150);
    IF NEW.estado = 'aprobada' AND OLD.estado <> 'aprobada' THEN
        SELECT fn_correo_base(email) INTO v_email FROM usuario WHERE id_usuario = NEW.id_usuario;
        IF v_email IS NOT NULL AND NOT EXISTS (SELECT 1 FROM contacto_externo WHERE email = v_email) THEN
            INSERT INTO contacto_externo (email, nombre, origen, id_usuario)
            VALUES (v_email, NEW.nombre_comercial, 'punto_recogida', NEW.id_usuario);
        END IF;
    END IF;
END//

-- Contactos externos: el email se guarda limpio, y aprobar/rechazar/revocar exige saber quién lo hace
CREATE TRIGGER trg_contacto_ins BEFORE INSERT ON contacto_externo
FOR EACH ROW
BEGIN
    SET NEW.email = fn_correo_base(NEW.email);
    IF EXISTS (SELECT 1 FROM usuario u JOIN empleado e ON e.id_usuario = u.id_usuario
               WHERE u.email_base = NEW.email) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Ese correo es de un empleado, no de un contacto externo';
    END IF;
END//

CREATE TRIGGER trg_contacto_upd BEFORE UPDATE ON contacto_externo
FOR EACH ROW
BEGIN
    IF NEW.estado <> OLD.estado THEN
        IF NEW.revisado_por IS NULL THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Hay que indicar quién aprueba, rechaza o revoca el contacto';
        END IF;
        IF NEW.estado = 'revocado' AND OLD.estado <> 'aprobado' THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Solo se puede revocar un contacto aprobado';
        END IF;
        SET NEW.fecha_revision = NOW();
    END IF;
END//

-- Al aprobar un contacto se entregan sus mensajes retenidos; al rechazarlo se descartan
CREATE TRIGGER trg_contacto_entregar_retenidos AFTER UPDATE ON contacto_externo
FOR EACH ROW
BEGIN
    DECLARE v_fin BOOLEAN DEFAULT FALSE;
    DECLARE v_id_retenido INT;
    DECLARE v_id_usuario INT;
    DECLARE v_id_mensaje INT;
    DECLARE c_retenidos CURSOR FOR
        SELECT r.id_mensaje_retenido, c.id_usuario
        FROM mensaje_retenido r JOIN cuenta_correo c ON c.id_cuenta_correo = r.id_cuenta_correo
        WHERE r.id_contacto_externo = NEW.id_contacto_externo AND r.estado = 'retenido';
    DECLARE CONTINUE HANDLER FOR NOT FOUND SET v_fin = TRUE;

    IF NEW.estado = 'aprobado' AND OLD.estado <> 'aprobado' THEN
        OPEN c_retenidos;
        bucle: LOOP
            FETCH c_retenidos INTO v_id_retenido, v_id_usuario;
            IF v_fin THEN LEAVE bucle; END IF;
            INSERT INTO mensaje (sentido, id_contacto_externo, asunto, cuerpo, fecha, message_id)
                SELECT 'entrante', id_contacto_externo, asunto, cuerpo, fecha_recepcion, message_id
                FROM mensaje_retenido WHERE id_mensaje_retenido = v_id_retenido;
            SET v_id_mensaje = LAST_INSERT_ID();
            INSERT INTO mensaje_destinatario (id_mensaje, id_usuario) VALUES (v_id_mensaje, v_id_usuario);
            UPDATE adjunto SET id_mensaje = v_id_mensaje, id_mensaje_retenido = NULL
                WHERE id_mensaje_retenido = v_id_retenido;
            UPDATE mensaje_retenido SET estado = 'entregado', id_mensaje = v_id_mensaje
                WHERE id_mensaje_retenido = v_id_retenido;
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
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'El estado de un paquete solo cambia escaneando su QR (registrando un evento)';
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
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'El paquete ya está en ese estado';
        END IF;
    ELSEIF NOT fn_transicion_valida(v_actual, NEW.estado, v_tipo_entrega) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Ese cambio de estado no es posible para este paquete';
    END IF;

    -- Llega al punto de recogida: si lo escanea un punto, tiene que ser el suyo
    IF NEW.estado = 'en_punto_recogida' AND NEW.id_usuario IS NOT NULL
       AND EXISTS (SELECT 1 FROM punto_colaborador WHERE id_usuario = NEW.id_usuario)
       AND NEW.id_usuario <> v_punto THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Este paquete no es para este punto de recogida';
    END IF;

    IF NEW.estado = 'entregado' THEN
        -- Recogido por la persona: hacen falta su DNI y su firma
        IF v_dni IS NULL OR v_firma IS NULL THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Para entregar el paquete hacen falta el DNI y la firma de quien lo recoge';
        END IF;
        -- En un punto, solo lo entrega ese punto
        IF v_actual = 'en_punto_recogida' AND (NEW.id_usuario IS NULL OR NEW.id_usuario <> v_punto) THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Un paquete que está en un punto de recogida solo lo puede entregar ese punto';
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
    DECLARE v_texto VARCHAR(100);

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

        SET v_texto = CASE NEW.estado
                        WHEN 'enviado'           THEN 'Tu paquete ha salido del almacén'
                        WHEN 'en_reparto'        THEN 'Tu paquete está en reparto'
                        WHEN 'en_punto_recogida' THEN 'Tu paquete ya está en el punto de recogida'
                        WHEN 'entregado'         THEN 'Tu paquete se ha entregado'
                        WHEN 'cancelado'         THEN 'Tu pedido se ha cancelado'
                        ELSE 'Tu paquete se ha devuelto'
                      END;

        -- Aviso al cliente: en la aplicación si tiene cuenta; por email si no la tiene
        IF v_usuario_cliente IS NOT NULL THEN
            INSERT INTO alerta (id_usuario, tipo, mensaje, id_paquete)
            VALUES (v_usuario_cliente, 'cambio_estado_paquete', v_texto, NEW.id_paquete);
        ELSEIF v_email_cliente IS NOT NULL THEN
            INSERT INTO notificacion_email (email_destino, asunto, cuerpo, id_paquete)
            VALUES (v_email_cliente, CONCAT('amaSón · ', v_texto),
                    CONCAT(v_texto, '. Número de seguimiento: ', v_seguimiento), NEW.id_paquete);
        END IF;

        -- Aviso por email al destinatario, si se conoce su email y no es el mismo cliente
        IF v_email_destinatario IS NOT NULL AND NOT (v_email_destinatario <=> v_email_cliente) THEN
            INSERT INTO notificacion_email (email_destino, asunto, cuerpo, id_paquete)
            VALUES (v_email_destinatario, CONCAT('amaSón · ', v_texto),
                    CONCAT(v_texto, '. Número de seguimiento: ', v_seguimiento), NEW.id_paquete);
        END IF;

        -- Aviso al repartidor si se cancela un paquete de su ruta
        IF NEW.estado = 'cancelado' AND v_actual = 'en_reparto' AND v_repartidor IS NOT NULL THEN
            INSERT INTO alerta (id_usuario, tipo, mensaje, id_paquete)
            VALUES (v_repartidor, 'pedido_cancelado', 'Paquete cancelado: no lo entregues y devuélvelo al almacén', NEW.id_paquete);
        END IF;
    END IF;
END//

-- Un mensaje solo se retiene si el remitente no está aprobado
CREATE TRIGGER trg_retenido_ins BEFORE INSERT ON mensaje_retenido
FOR EACH ROW
BEGIN
    IF (SELECT estado FROM contacto_externo WHERE id_contacto_externo = NEW.id_contacto_externo) = 'aprobado' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'El remitente está aprobado: el mensaje va a la bandeja, no a pendientes';
    END IF;
END//

-- Un mensaje entrante solo puede venir de un contacto aprobado
CREATE TRIGGER trg_mensaje_entrante_ins BEFORE INSERT ON mensaje
FOR EACH ROW
BEGIN
    IF NEW.sentido = 'entrante'
       AND (SELECT estado FROM contacto_externo WHERE id_contacto_externo = NEW.id_contacto_externo) <> 'aprobado' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'El remitente no está aprobado: el mensaje debe quedar retenido';
    END IF;
    IF NEW.sentido = 'saliente' AND NOT EXISTS (
        SELECT 1 FROM usuario u JOIN empleado e ON e.id_usuario = u.id_usuario
        JOIN cuenta_correo c ON c.id_usuario = u.id_usuario
        WHERE u.id_usuario = NEW.id_remitente AND u.activo = TRUE AND c.activa = TRUE) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Solo un empleado activo con cuenta de correo puede enviar mensajes';
    END IF;
END//

-- La caja negra no se puede modificar ni borrar
CREATE TRIGGER trg_registro_no_update BEFORE UPDATE ON registro_actividad
FOR EACH ROW
BEGIN
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'El registro de actividad no se puede modificar';
END//

CREATE TRIGGER trg_registro_no_delete BEFORE DELETE ON registro_actividad
FOR EACH ROW
BEGIN
    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'El registro de actividad no se puede borrar';
END//

-- A quién se puede enviar (solo se comprueba en los mensajes salientes):
--   empleado activo con correo corporativo -> se envía
--   contacto externo aprobado               -> se envía (hace falta el permiso correo_externo)
--   cualquier otro caso                     -> se rechaza
CREATE TRIGGER trg_destinatario_permitido BEFORE INSERT ON mensaje_destinatario
FOR EACH ROW
BEGIN
    DECLARE v_sentido VARCHAR(10);
    DECLARE v_remitente INT;
    SELECT sentido, id_remitente INTO v_sentido, v_remitente FROM mensaje WHERE id_mensaje = NEW.id_mensaje;

    IF NEW.id_usuario IS NOT NULL THEN
        IF NOT EXISTS (SELECT 1 FROM usuario u JOIN empleado e ON e.id_usuario = u.id_usuario
                       WHERE u.id_usuario = NEW.id_usuario AND u.activo = TRUE AND u.tipo_email = 'corporativo') THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'El destinatario no es un empleado activo con correo';
        END IF;
        SET NEW.direccion_envio = fn_direccion_envio(NEW.id_usuario);
    ELSE
        IF v_sentido = 'entrante' THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Un mensaje entrante solo puede ir a un empleado';
        END IF;
        IF (SELECT estado FROM contacto_externo WHERE id_contacto_externo = NEW.id_contacto_externo) <> 'aprobado' THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'El contacto no está aprobado en la lista de confianza';
        END IF;
        IF NOT EXISTS (SELECT 1 FROM usuario_permiso up JOIN permiso p ON p.id_permiso = up.id_permiso
                       WHERE up.id_usuario = v_remitente AND p.codigo = 'correo_externo') THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'No tienes permiso para escribir fuera de la empresa';
        END IF;
        SET NEW.direccion_envio = (SELECT email FROM contacto_externo WHERE id_contacto_externo = NEW.id_contacto_externo);
    END IF;
END//

-- Precio, stock, stock mínimo y proveedor: obligatorios en productos propios y prohibidos en los de otras empresas
CREATE TRIGGER trg_producto_propio_ins BEFORE INSERT ON producto
FOR EACH ROW
BEGIN
    IF (SELECT tipo FROM empresa WHERE id_empresa = NEW.id_empresa) = 'propia' THEN
        IF NEW.precio IS NULL OR NEW.stock IS NULL OR NEW.id_proveedor IS NULL THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Los productos propios necesitan precio, stock y proveedor';
        END IF;
    ELSEIF NEW.precio IS NOT NULL OR NEW.stock IS NOT NULL OR NEW.stock_minimo IS NOT NULL OR NEW.id_proveedor IS NOT NULL THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Los productos de otras empresas no llevan precio, stock ni proveedor';
    END IF;
END//

CREATE TRIGGER trg_producto_propio_upd BEFORE UPDATE ON producto
FOR EACH ROW
BEGIN
    IF (SELECT tipo FROM empresa WHERE id_empresa = NEW.id_empresa) = 'propia' THEN
        IF NEW.precio IS NULL OR NEW.stock IS NULL OR NEW.id_proveedor IS NULL THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Los productos propios necesitan precio, stock y proveedor';
        END IF;
    ELSEIF NEW.precio IS NOT NULL OR NEW.stock IS NOT NULL OR NEW.stock_minimo IS NOT NULL OR NEW.id_proveedor IS NOT NULL THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Los productos de otras empresas no llevan precio, stock ni proveedor';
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

-- Stock: solo productos propios y nunca por debajo de 0
CREATE TRIGGER trg_movimiento_validar BEFORE INSERT ON movimiento_stock
FOR EACH ROW
BEGIN
    IF NOT fn_es_producto_propio(NEW.id_producto) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Solo los productos propios tienen stock';
    END IF;
    IF (SELECT stock FROM producto WHERE id_producto = NEW.id_producto) + NEW.cantidad < 0 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'No hay stock suficiente de este producto';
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
            INSERT INTO alerta (id_departamento, tipo, mensaje)
            VALUES (v_dep, 'stock_bajo', CONCAT('Stock bajo: ', NEW.nombre, ' (quedan ', NEW.stock, ')'));
        END IF;
    END IF;
    IF NOT (NEW.nombre <=> OLD.nombre AND NEW.precio <=> OLD.precio AND NEW.iva_porcentaje <=> OLD.iva_porcentaje
            AND NEW.id_proveedor <=> OLD.id_proveedor AND NEW.activo <=> OLD.activo AND NEW.sku <=> OLD.sku) THEN
        SET v_dep = fn_departamento_alertas('departamento_alertas_datos');
        IF v_dep IS NOT NULL THEN
            INSERT INTO alerta (id_departamento, tipo, mensaje)
            VALUES (v_dep, 'cambio_datos', CONCAT('Se han modificado los datos del producto ', NEW.nombre));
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
            INSERT INTO alerta (id_departamento, tipo, mensaje)
            VALUES (v_dep, 'cambio_datos', CONCAT('Se han modificado los datos del cliente ', NEW.nombre));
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
            INSERT INTO alerta (id_departamento, tipo, mensaje)
            VALUES (v_dep, 'cambio_datos', CONCAT('Se han modificado los datos del proveedor ', NEW.nombre));
        END IF;
    END IF;
END//

-- Compras: solo de productos propios; al recibirla, entra el stock
CREATE TRIGGER trg_linea_compra_validar BEFORE INSERT ON linea_compra
FOR EACH ROW
BEGIN
    IF NOT fn_es_producto_propio(NEW.id_producto) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Solo se compran productos propios';
    END IF;
    IF (SELECT estado FROM compra WHERE id_compra = NEW.id_compra) IN ('recibida', 'cancelada') THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'No se pueden añadir productos a una compra recibida o cancelada';
    END IF;
END//

CREATE TRIGGER trg_compra_upd BEFORE UPDATE ON compra
FOR EACH ROW
BEGIN
    IF OLD.estado IN ('recibida', 'cancelada') AND NEW.estado <> OLD.estado THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Una compra recibida o cancelada ya no cambia de estado';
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
            SELECT id_producto, 'entrada', cantidad, CONCAT('Compra ', NEW.numero), NEW.id_compra, NEW.registrado_por
            FROM linea_compra WHERE id_compra = NEW.id_compra;
    END IF;
END//

-- Pedidos: solo se venden productos propios y activos, y solo en pedidos de compra
CREATE TRIGGER trg_linea_pedido_validar BEFORE INSERT ON linea_pedido
FOR EACH ROW
BEGIN
    IF NOT fn_es_producto_propio(NEW.id_producto)
       OR NOT (SELECT activo FROM producto WHERE id_producto = NEW.id_producto) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Solo se venden productos propios y activos';
    END IF;
    IF (SELECT tipo FROM pedido WHERE id_pedido = NEW.id_pedido) <> 'compra' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Un pedido de envío no lleva productos';
    END IF;
END//

-- Pedidos: al confirmarlo sale el stock; si se cancela después, vuelve
CREATE TRIGGER trg_pedido_stock AFTER UPDATE ON pedido
FOR EACH ROW
BEGIN
    IF NEW.tipo = 'compra' AND NEW.estado = 'en_curso' AND OLD.estado = 'pendiente' THEN
        INSERT INTO movimiento_stock (id_producto, tipo, cantidad, motivo, id_pedido, id_usuario)
            SELECT id_producto, 'salida', -cantidad, CONCAT('Pedido ', NEW.id_pedido), NEW.id_pedido, NEW.revisado_por
            FROM linea_pedido WHERE id_pedido = NEW.id_pedido;
    ELSEIF NEW.tipo = 'compra' AND NEW.estado = 'cancelado' AND OLD.estado = 'en_curso' THEN
        INSERT INTO movimiento_stock (id_producto, tipo, cantidad, motivo, id_pedido, id_usuario)
            SELECT id_producto, 'entrada', cantidad, CONCAT('Cancelación del pedido ', NEW.id_pedido), NEW.id_pedido, NEW.revisado_por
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
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Ese producto no está en el pedido del albarán';
    END IF;
    SELECT COALESCE(SUM(la.cantidad), 0) INTO v_servida
      FROM linea_albaran la JOIN albaran a ON a.id_albaran = la.id_albaran
     WHERE a.id_pedido = v_pedido AND la.id_producto = NEW.id_producto;
    IF v_servida + NEW.cantidad > v_pedida THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Los albaranes superan la cantidad pedida';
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
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Solo se puede facturar un pedido entregado';
    END IF;
    IF NEW.id_cliente <> v_cliente THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'La factura debe ser para el cliente del pedido';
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
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'El repartidor no está disponible ese día';
    END IF;
    IF (SELECT estado FROM vehiculo WHERE id_vehiculo = NEW.id_vehiculo) IN ('taller', 'baja') THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'El vehículo está en el taller o de baja';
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
        INSERT INTO alerta (id_departamento, tipo, mensaje, id_paquete)
        VALUES (v_dep, 'incidencia_paquete', CONCAT('Incidencia en la entrega: ', NEW.tipo), NEW.id_paquete);
    END IF;
END//

-- Contactos externos nuevos pendientes: avisan a administración
CREATE TRIGGER trg_contacto_alerta AFTER INSERT ON contacto_externo
FOR EACH ROW
BEGIN
    DECLARE v_dep INT DEFAULT fn_departamento_alertas('departamento_alertas_correo');
    IF NEW.estado = 'pendiente' AND v_dep IS NOT NULL THEN
        INSERT INTO alerta (id_departamento, tipo, mensaje)
        VALUES (v_dep, 'contacto_pendiente', CONCAT('Contacto pendiente de aprobar: ', NEW.email));
    END IF;
END//

-- Al responder una solicitud, se avisa a quien la envió
CREATE TRIGGER trg_solicitud_respondida AFTER UPDATE ON solicitud
FOR EACH ROW
BEGIN
    IF NEW.estado = 'respondida' AND OLD.estado <> 'respondida' THEN
        INSERT INTO alerta (id_usuario, tipo, mensaje)
        VALUES (NEW.id_usuario, 'respuesta_solicitud', CONCAT('Han respondido a tu solicitud: ', NEW.asunto));
    END IF;
END//

CREATE TRIGGER trg_solicitud_respuesta_upd BEFORE UPDATE ON solicitud
FOR EACH ROW
BEGIN
    IF NEW.estado = 'respondida' AND OLD.estado <> 'respondida' THEN
        IF NEW.respuesta IS NULL OR NEW.respondido_por IS NULL THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Para responder una solicitud hacen falta la respuesta y quién responde';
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
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'La versión de un documento no puede bajar';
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
        INSERT INTO alerta (id_departamento, tipo, mensaje)
            SELECT v_dep_facturas, 'factura_pendiente', CONCAT('Factura vencida sin pagar: ', numero)
            FROM factura WHERE estado = 'pendiente' AND fecha_vencimiento < CURDATE();
    END IF;
    UPDATE factura SET estado = 'vencida' WHERE estado = 'pendiente' AND fecha_vencimiento < CURDATE();

    -- Paquetes que llevan demasiado tiempo esperando en un punto de recogida
    IF v_dep_reparto IS NOT NULL THEN
        INSERT INTO alerta (id_departamento, tipo, mensaje, id_paquete)
            SELECT v_dep_reparto, 'paquete_sin_recoger',
                   CONCAT('Paquete ', p.numero_seguimiento, ' sin recoger desde hace más de ', v_plazo, ' días'), p.id_paquete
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
    INSERT INTO alerta (id_departamento, tipo, mensaje, id_reclamacion)
        SELECT id_departamento, 'reclamacion_vencida',
               CONCAT('Reclamación ', numero, ' sin resolver: venció el ', DATE_FORMAT(fecha_limite, '%d/%m/%Y')), id_reclamacion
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
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'El pedido no es de ese cliente';
    END IF;
    IF NEW.id_paquete IS NOT NULL AND NEW.id_pedido IS NOT NULL
       AND NOT ((SELECT id_pedido FROM paquete WHERE id_paquete = NEW.id_paquete) <=> NEW.id_pedido) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'El paquete no pertenece a ese pedido';
    END IF;
    IF NEW.id_producto IS NOT NULL AND NEW.id_pedido IS NOT NULL
       AND NOT EXISTS (SELECT 1 FROM linea_pedido WHERE id_pedido = NEW.id_pedido AND id_producto = NEW.id_producto) THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'El producto no está en ese pedido';
    END IF;
    IF NEW.estado <> 'abierta' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Una reclamación nueva empieza siempre abierta';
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
    INSERT INTO alerta (id_departamento, tipo, mensaje, id_reclamacion)
    VALUES (NEW.id_departamento, 'reclamacion_nueva',
            CONCAT('Nueva reclamación ', NEW.numero, ' (', NEW.prioridad, '): ', NEW.asunto), NEW.id_reclamacion);
    INSERT INTO reclamacion_seguimiento (id_reclamacion, id_usuario, tipo, estado_nuevo, id_departamento, asignado_a, comentario, visible_cliente)
    VALUES (NEW.id_reclamacion, NEW.registrado_por, 'cambio_estado', 'abierta', NEW.id_departamento, NEW.asignado_a,
            'Reclamación registrada', TRUE);
END//

-- Cambios de estado: una reclamación cerrada (resuelta o rechazada) solo puede reabrirse; la fecha de resolución se pone sola
CREATE TRIGGER trg_reclamacion_upd BEFORE UPDATE ON reclamacion
FOR EACH ROW
BEGIN
    IF NEW.estado <> OLD.estado THEN
        IF OLD.estado IN ('resuelta', 'rechazada') AND NEW.estado <> 'en_curso' THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Una reclamación cerrada solo se puede reabrir (en_curso)';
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
            INSERT INTO alerta (id_departamento, tipo, mensaje, id_reclamacion)
            VALUES (NEW.id_departamento, 'reclamacion_nueva',
                    CONCAT('Te han pasado la reclamación ', NEW.numero, ': ', NEW.asunto), NEW.id_reclamacion);
        END IF;
        IF NEW.asignado_a IS NOT NULL AND NOT (NEW.asignado_a <=> OLD.asignado_a) THEN
            INSERT INTO alerta (id_usuario, tipo, mensaje, id_reclamacion)
            VALUES (NEW.asignado_a, 'reclamacion_nueva',
                    CONCAT('Tienes asignada la reclamación ', NEW.numero, ': ', NEW.asunto), NEW.id_reclamacion);
        END IF;
    END IF;
END//

DELIMITER ;
