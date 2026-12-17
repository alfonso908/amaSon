-- Marketplace: empresas que venden en la tienda (PB-64, PB-65, PB-66 y PB-71), para bases de datos con el esquema v11.
-- Las instalaciones nuevas ya lo traen en amason_esquema_v11.sql. Se puede ejecutar varias veces y no cambia ningún dato:
-- solo añade una tabla y columnas, y permite precio y stock en los productos de las empresas aprobadas.
-- Hay que ejecutarlo ANTES de usar la API que lo necesita (lee las columnas nuevas) y con el cliente mysql o phpMyAdmin.
SET NAMES utf8mb4;

CREATE TABLE IF NOT EXISTS vendedor (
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

DELIMITER //
DROP PROCEDURE IF EXISTS amason_columna//
CREATE PROCEDURE amason_columna(p_tabla VARCHAR(64), p_columna VARCHAR(64), p_definicion VARCHAR(500))
BEGIN
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                   WHERE table_schema = DATABASE() AND table_name = p_tabla AND column_name = p_columna) THEN
        SET @amason_sql = CONCAT('ALTER TABLE ', p_tabla, ' ADD COLUMN ', p_columna, ' ', p_definicion);
        PREPARE s FROM @amason_sql;
        EXECUTE s;
        DEALLOCATE PREPARE s;
    END IF;
END//
DELIMITER ;

CALL amason_columna('producto', 'origen_envio', "ENUM('amason', 'vendedor') NOT NULL DEFAULT 'amason'");
CALL amason_columna('paquete', 'direccion_origen', "VARCHAR(255) NULL");
CALL amason_columna('paquete', 'cp_origen', "VARCHAR(5) NULL");
CALL amason_columna('paquete', 'orden_recogida', "SMALLINT NULL");
CALL amason_columna('linea_pedido', 'id_paquete', "INT NULL, ADD CONSTRAINT fk_linea_paquete FOREIGN KEY (id_paquete) REFERENCES paquete (id_paquete)");

DROP PROCEDURE amason_columna;

DELIMITER //
DROP FUNCTION IF EXISTS fn_empresa_vende//
CREATE FUNCTION fn_empresa_vende(p_id_empresa INT)
RETURNS BOOLEAN READS SQL DATA
BEGIN
    RETURN EXISTS (SELECT 1 FROM empresa e JOIN vendedor v ON v.id_cliente = e.id_cliente
                   WHERE e.id_empresa = p_id_empresa AND v.estado = 'aprobada');
END//

DROP FUNCTION IF EXISTS fn_es_producto_de_tienda//
CREATE FUNCTION fn_es_producto_de_tienda(p_id_producto INT)
RETURNS BOOLEAN READS SQL DATA
BEGIN
    RETURN EXISTS (SELECT 1 FROM producto pr JOIN empresa e ON e.id_empresa = pr.id_empresa
                   WHERE pr.id_producto = p_id_producto
                     AND (e.tipo = 'propia' OR (pr.precio IS NOT NULL AND pr.stock IS NOT NULL)));
END//

DROP TRIGGER IF EXISTS trg_producto_propio_ins//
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

DROP TRIGGER IF EXISTS trg_producto_propio_upd//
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

DROP TRIGGER IF EXISTS trg_movimiento_validar//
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

DROP TRIGGER IF EXISTS trg_linea_pedido_validar//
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
DELIMITER ;
