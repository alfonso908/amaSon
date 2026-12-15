-- Lo que llega por correo no pasa por la lista de confianza (decidido el 14/12), para bases de datos
-- que ya tienen el esquema v11. Con una etiqueta válida se entrega aunque el remitente no esté aprobado;
-- solo se descarta lo de un remitente rechazado. La lista de confianza sigue limitando a quién se escribe.
-- Cambia el trigger trg_mensaje_entrante_ins y el procedimiento sp_entregar_retenido, y añade el texto
-- del error nuevo. Se puede ejecutar varias veces. No toca ningún dato.
SET NAMES utf8mb4;

INSERT INTO texto (clave, tipo, descripcion, editable)
SELECT 'error.correo.remitente_rechazado', 'error', 'Error que devuelve la base de datos', FALSE FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM texto WHERE clave = 'error.correo.remitente_rechazado');

INSERT INTO texto_traduccion (id_texto, id_idioma, valor, revisado)
SELECT t.id_texto, i.id_idioma, v.valor, TRUE
FROM (
    SELECT 'es' AS idioma, 'El remitente está rechazado: su correo no se entrega' AS valor
    UNION ALL
    SELECT 'en', 'The sender is rejected: their email is not delivered'
) v
JOIN texto t  ON t.clave = 'error.correo.remitente_rechazado'
JOIN idioma i ON i.codigo = v.idioma
WHERE NOT EXISTS (SELECT 1 FROM texto_traduccion x WHERE x.id_texto = t.id_texto AND x.id_idioma = i.id_idioma);

DROP PROCEDURE IF EXISTS sp_entregar_retenido;
DROP TRIGGER IF EXISTS trg_mensaje_entrante_ins;

DELIMITER //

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

DELIMITER ;
