-- Cobro a las empresas en su cuenta bancaria, para bases de datos con el esquema v11, marketplace.sql y envios.sql.
-- Las instalaciones nuevas ya lo traen en amason_esquema_v11.sql. Se puede ejecutar varias veces y no cambia ningún dato:
-- solo añade dos columnas a cliente y los ajustes sepa_iban y sepa_identificador.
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

CALL amason_columna('cliente', 'iban', "VARCHAR(34) NULL");
CALL amason_columna('cliente', 'fecha_mandato', "DATE NULL");

DROP PROCEDURE amason_columna;

-- Los datos de amaSón que pide el banco en el fichero de recibos. Se rellenan en Ajustes
INSERT INTO configuracion (clave, valor, descripcion)
SELECT 'sepa_iban', '', 'IBAN de amaSón donde se cobran los recibos de las empresas' FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM configuracion WHERE clave = 'sepa_iban');
INSERT INTO configuracion (clave, valor, descripcion)
SELECT 'sepa_identificador', '', 'Identificador de acreedor SEPA de amaSón; lo da el banco' FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM configuracion WHERE clave = 'sepa_identificador');
