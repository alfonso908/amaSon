-- Base de cada vehículo, furgonetas y monovolúmenes, servicios de cada punto y punto de origen de los envíos,
-- para bases de datos con el esquema v11, marketplace.sql, envios.sql y domiciliacion.sql.
-- Las instalaciones nuevas ya lo traen en amason_esquema_v11.sql. Se puede ejecutar varias veces y no cambia ningún dato:
-- solo añade una columna a vehiculo y otra a paquete, un tipo de vehículo y la tabla servicio.
-- Hay que ejecutarlo ANTES de usar la API que lo necesita (lee las columnas nuevas) y con el cliente mysql o phpMyAdmin.
SET NAMES utf8mb4;

DELIMITER //
DROP PROCEDURE IF EXISTS amason_flota//
CREATE PROCEDURE amason_flota()
BEGIN
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                   WHERE table_schema = DATABASE() AND table_name = 'vehiculo' AND column_name = 'id_almacen') THEN
        ALTER TABLE vehiculo ADD COLUMN id_almacen INT NULL,
            ADD CONSTRAINT fk_vehiculo_almacen FOREIGN KEY (id_almacen) REFERENCES almacen (id_almacen);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                   WHERE table_schema = DATABASE() AND table_name = 'vehiculo' AND column_name = 'tipo'
                     AND column_type LIKE '%monovolumen%') THEN
        ALTER TABLE vehiculo MODIFY tipo ENUM('furgoneta', 'moto', 'camion', 'monovolumen') NOT NULL;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                   WHERE table_schema = DATABASE() AND table_name = 'paquete' AND column_name = 'id_punto_origen') THEN
        ALTER TABLE paquete ADD COLUMN id_punto_origen INT NULL,
            ADD CONSTRAINT fk_paquete_punto_origen FOREIGN KEY (id_punto_origen) REFERENCES punto_colaborador (id_usuario);
    END IF;
END//
DELIMITER ;

CALL amason_flota();
DROP PROCEDURE amason_flota;

-- El código vuelve a empezar en 1 en cada punto: por eso la clave es el punto y el código juntos
CREATE TABLE IF NOT EXISTS servicio (
    id_punto    INT          NOT NULL,
    codigo      INT          NOT NULL,
    nombre      VARCHAR(100) NOT NULL,
    descripcion VARCHAR(255) NULL,
    PRIMARY KEY (id_punto, codigo),
    CONSTRAINT fk_servicio_punto FOREIGN KEY (id_punto) REFERENCES punto_colaborador (id_usuario),
    CONSTRAINT chk_servicio_codigo CHECK (codigo > 0)
) ENGINE=InnoDB;
