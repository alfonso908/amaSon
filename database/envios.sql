-- Envíos de particulares y recogida a domicilio (PB-74 y PB-75), para bases de datos con el esquema v11 y marketplace.sql.
-- Las instalaciones nuevas ya lo traen en amason_esquema_v11.sql. Se puede ejecutar varias veces y no cambia ningún dato:
-- solo añade columnas a paquete y el ajuste coste_recogida.
-- Hay que ejecutarlo ANTES de usar la API que lo necesita (lee las columnas nuevas) y con el cliente mysql o phpMyAdmin.
SET NAMES utf8mb4;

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

CALL amason_columna('paquete', 'contenido', "ENUM('carta', 'regalo', 'otro') NULL");
CALL amason_columna('paquete', 'nombre_origen', "VARCHAR(150) NULL");
CALL amason_columna('paquete', 'telefono_origen', "VARCHAR(20) NULL");
CALL amason_columna('paquete', 'fecha_recogida', "DATE NULL");
CALL amason_columna('paquete', 'franja_recogida', "ENUM('manana', 'tarde') NULL");

DROP PROCEDURE amason_columna;

-- Lo que se suma a la tarifa si se contrata la recogida, sin IVA. Se cambia en Ajustes
INSERT INTO configuracion (clave, valor, descripcion)
SELECT 'coste_recogida', '0.00', 'Lo que cuesta que un repartidor pase a recoger un envío, en euros y sin IVA' FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM configuracion WHERE clave = 'coste_recogida');
