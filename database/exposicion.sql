-- Aplicar una vez tras el esquema v11 (MySQL 8.4).
ALTER TABLE vehiculo ADD id_almacen INT NULL,
  ADD CONSTRAINT fk_vehiculo_base FOREIGN KEY (id_almacen) REFERENCES almacen(id_almacen);
UPDATE vehiculo SET id_almacen = (SELECT MIN(id_almacen) FROM almacen WHERE activo);
CREATE TABLE servicio (
  id_punto INT NOT NULL,
  codigo INT NOT NULL DEFAULT 0,
  nombre VARCHAR(100) NOT NULL,
  PRIMARY KEY (id_punto, codigo),
  FOREIGN KEY (id_punto) REFERENCES punto_colaborador(id_usuario)
);
ALTER TABLE punto_colaborador ADD ultimo_servicio INT NOT NULL DEFAULT 0;
DELIMITER //
CREATE TRIGGER codigo_servicio BEFORE INSERT ON servicio FOR EACH ROW
BEGIN
  UPDATE punto_colaborador SET ultimo_servicio = ultimo_servicio + 1 WHERE id_usuario = NEW.id_punto;
  SET NEW.codigo = (SELECT ultimo_servicio FROM punto_colaborador WHERE id_usuario = NEW.id_punto);
END//
DELIMITER ;
ALTER TABLE mensaje DROP CHECK chk_mensaje_interno_sin_gmail;
ALTER TABLE mensaje_destinatario MODIFY carpeta ENUM('entrada','archivados','papelera','pendiente') NOT NULL DEFAULT 'entrada';
CREATE TABLE credencial_api (
  id_usuario INT PRIMARY KEY,
  huella CHAR(64) CHARACTER SET ascii COLLATE ascii_bin NOT NULL UNIQUE,
  creada DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  FOREIGN KEY (id_usuario) REFERENCES usuario(id_usuario)
);
CREATE TABLE correo_pop (
  cuenta INT NOT NULL,
  uidl VARCHAR(255) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
  PRIMARY KEY(cuenta,uidl)
);
