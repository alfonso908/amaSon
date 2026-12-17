-- =====================================================================
-- amaSón · Más pedidos para los repartidores (datos ficticios, en Málaga)
--
-- Añade 12 pedidos con sus productos y su paquete: 3 para cada repartidor.
--   · Van a la ruta actual de cada uno (la misma que enseña la app). Si no tiene, se le crea una
--     planificada para hoy con una furgoneta libre.
--   · Solo añade: no borra ni cambia pedidos, paquetes ni rutas que ya estén. No descuenta stock.
--   · Se puede ejecutar otra vez: lo que ya está (por número de seguimiento) no se repite.
--   · Todos son del cliente de prueba (NIF 51000009Q, de datos_servidor.sql): tiene cuenta, así que los
--     cambios de estado le avisan dentro de la aplicación y no se manda ningún correo.
--
-- Necesita el esquema v11 y datos_servidor.sql (cliente y productos de prueba).
-- Se ejecuta entero o nada: si algo falla, no se guarda nada.
-- =====================================================================
SET NAMES utf8mb4;
START TRANSACTION;

SET @cliente = (SELECT id_cliente FROM cliente WHERE nif_cif = '51000009Q' AND id_usuario IS NOT NULL);
SET @propia  = (SELECT id_empresa FROM empresa WHERE tipo = 'propia' ORDER BY id_empresa LIMIT 1);
SET @tarifa  = (SELECT id_tarifa FROM tarifa WHERE tipo_envio = 'paquete' AND tamano = 'M' AND activa ORDER BY id_tarifa LIMIT 1);
SET @envio   = 4.50;

-- ---------------------------------------------------------------------
-- Javier López
-- ---------------------------------------------------------------------
SET @repartidor = (SELECT u.id_usuario FROM usuario u JOIN empleado e ON e.id_usuario = u.id_usuario
                   WHERE u.email = 'javier.lopez@amason.com' AND u.activo);

-- Si no tiene ruta actual, una para hoy (salvo que esté de baja o de vacaciones)
INSERT INTO ruta (id_repartidor, id_vehiculo, fecha, estado)
SELECT @repartidor, v.id_vehiculo, CURRENT_DATE, 'planificada'
FROM vehiculo v
WHERE @repartidor IS NOT NULL
  AND v.tipo = 'furgoneta' AND v.estado = 'disponible'
  AND NOT EXISTS (SELECT 1 FROM (SELECT id_vehiculo, id_repartidor FROM ruta
                                 WHERE estado = 'en_curso' OR (estado = 'planificada' AND fecha >= CURRENT_DATE)) a
                  WHERE a.id_vehiculo = v.id_vehiculo OR a.id_repartidor = @repartidor)
  AND NOT EXISTS (SELECT 1 FROM empleado e WHERE e.id_usuario = @repartidor AND e.disponibilidad IN ('baja', 'vacaciones'))
  AND NOT EXISTS (SELECT 1 FROM ausencia_empleado x WHERE x.id_usuario = @repartidor
                  AND CURRENT_DATE BETWEEN x.fecha_inicio AND COALESCE(x.fecha_fin, CURRENT_DATE))
ORDER BY v.id_vehiculo
LIMIT 1;

-- Su ruta actual, con la misma regla que la API
SET @ruta = (SELECT id_ruta FROM ruta
             WHERE id_repartidor = @repartidor
               AND (estado = 'en_curso' OR (estado = 'planificada' AND fecha >= CURRENT_DATE))
             ORDER BY CASE WHEN estado = 'en_curso' THEN 0 ELSE 1 END,
                      CASE WHEN estado = 'en_curso' THEN fecha END DESC, fecha, hora_inicio, id_ruta
             LIMIT 1);
SET @en_curso = (SELECT estado = 'en_curso' FROM ruta WHERE id_ruta = @ruta);

-- AMS2026910001 · Calle Carretería 50, 2º A
SET @nuevo = @cliente IS NOT NULL AND @ruta IS NOT NULL
             AND NOT EXISTS (SELECT 1 FROM paquete WHERE numero_seguimiento = 'AMS2026910001')
             AND EXISTS (SELECT 1 FROM producto WHERE id_empresa = @propia AND activo AND sku IN ('AMS-ALT-009', 'AMS-BOL-017'));
INSERT INTO pedido (id_cliente, tipo, canal, estado, forma_pago, coste_envio)
SELECT @cliente, 'compra', 'web', 'en_curso', 'tarjeta', @envio FROM DUAL WHERE @nuevo;
SET @pedido = IF(@nuevo, LAST_INSERT_ID(), NULL);
INSERT INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario)
SELECT @pedido, id_producto, CASE sku WHEN 'AMS-ALT-009' THEN 1 WHEN 'AMS-BOL-017' THEN 2 END, precio
FROM producto WHERE @nuevo AND id_empresa = @propia AND activo AND precio IS NOT NULL AND sku IN ('AMS-ALT-009', 'AMS-BOL-017');
SET @subtotal = (SELECT SUM(cantidad * precio_unitario) FROM linea_pedido WHERE id_pedido = @pedido);
UPDATE pedido SET subtotal = @subtotal, impuestos = ROUND((@subtotal + @envio) * 0.21, 2),
                  total = @subtotal + @envio + ROUND((@subtotal + @envio) * 0.21, 2)
WHERE id_pedido = @pedido;
INSERT INTO paquete (numero_seguimiento, codigo_recogida, id_empresa, id_pedido, id_tarifa, id_ruta, tipo_entrega,
                     nombre_destinatario, direccion_destino, cp_destino, peso_kg, fecha_estimada)
SELECT 'AMS2026910001', '4137', @propia, @pedido, @tarifa, @ruta, 'domicilio',
       'Nuria Campos Vera', 'Calle Carretería 50, 2º A', '29008', 0.90, NOW() + INTERVAL 1 DAY FROM DUAL WHERE @nuevo;
SET @paquete = IF(@nuevo, LAST_INSERT_ID(), NULL);
-- El estado de un paquete solo cambia registrando eventos
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'enviado', 'Málaga', 'manual' FROM DUAL WHERE @nuevo;
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'en_reparto', 'Málaga', 'manual' FROM DUAL WHERE @nuevo AND @en_curso;

-- AMS2026910002 · Calle Beatas 20, 1º B
SET @nuevo = @cliente IS NOT NULL AND @ruta IS NOT NULL
             AND NOT EXISTS (SELECT 1 FROM paquete WHERE numero_seguimiento = 'AMS2026910002')
             AND EXISTS (SELECT 1 FROM producto WHERE id_empresa = @propia AND activo AND sku IN ('AMS-AGE-016'));
INSERT INTO pedido (id_cliente, tipo, canal, estado, forma_pago, coste_envio)
SELECT @cliente, 'compra', 'web', 'en_curso', 'tarjeta', @envio FROM DUAL WHERE @nuevo;
SET @pedido = IF(@nuevo, LAST_INSERT_ID(), NULL);
INSERT INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario)
SELECT @pedido, id_producto, CASE sku WHEN 'AMS-AGE-016' THEN 1 END, precio
FROM producto WHERE @nuevo AND id_empresa = @propia AND activo AND precio IS NOT NULL AND sku IN ('AMS-AGE-016');
SET @subtotal = (SELECT SUM(cantidad * precio_unitario) FROM linea_pedido WHERE id_pedido = @pedido);
UPDATE pedido SET subtotal = @subtotal, impuestos = ROUND((@subtotal + @envio) * 0.21, 2),
                  total = @subtotal + @envio + ROUND((@subtotal + @envio) * 0.21, 2)
WHERE id_pedido = @pedido;
INSERT INTO paquete (numero_seguimiento, codigo_recogida, id_empresa, id_pedido, id_tarifa, id_ruta, tipo_entrega,
                     nombre_destinatario, direccion_destino, cp_destino, peso_kg, fecha_estimada)
SELECT 'AMS2026910002', '4174', @propia, @pedido, @tarifa, @ruta, 'domicilio',
       'Hugo Serrano Mora', 'Calle Beatas 20, 1º B', '29008', 1.00, NOW() + INTERVAL 1 DAY FROM DUAL WHERE @nuevo;
SET @paquete = IF(@nuevo, LAST_INSERT_ID(), NULL);
-- El estado de un paquete solo cambia registrando eventos
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'enviado', 'Málaga', 'manual' FROM DUAL WHERE @nuevo;
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'en_reparto', 'Málaga', 'manual' FROM DUAL WHERE @nuevo AND @en_curso;

-- AMS2026910003 · Calle Granada 12
SET @nuevo = @cliente IS NOT NULL AND @ruta IS NOT NULL
             AND NOT EXISTS (SELECT 1 FROM paquete WHERE numero_seguimiento = 'AMS2026910003')
             AND EXISTS (SELECT 1 FROM producto WHERE id_empresa = @propia AND activo AND sku IN ('AMS-TOA-014', 'AMS-VEL-015'));
INSERT INTO pedido (id_cliente, tipo, canal, estado, forma_pago, coste_envio)
SELECT @cliente, 'compra', 'web', 'en_curso', 'tarjeta', @envio FROM DUAL WHERE @nuevo;
SET @pedido = IF(@nuevo, LAST_INSERT_ID(), NULL);
INSERT INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario)
SELECT @pedido, id_producto, CASE sku WHEN 'AMS-TOA-014' THEN 1 WHEN 'AMS-VEL-015' THEN 2 END, precio
FROM producto WHERE @nuevo AND id_empresa = @propia AND activo AND precio IS NOT NULL AND sku IN ('AMS-TOA-014', 'AMS-VEL-015');
SET @subtotal = (SELECT SUM(cantidad * precio_unitario) FROM linea_pedido WHERE id_pedido = @pedido);
UPDATE pedido SET subtotal = @subtotal, impuestos = ROUND((@subtotal + @envio) * 0.21, 2),
                  total = @subtotal + @envio + ROUND((@subtotal + @envio) * 0.21, 2)
WHERE id_pedido = @pedido;
INSERT INTO paquete (numero_seguimiento, codigo_recogida, id_empresa, id_pedido, id_tarifa, id_ruta, tipo_entrega,
                     nombre_destinatario, direccion_destino, cp_destino, peso_kg, fecha_estimada)
SELECT 'AMS2026910003', '4211', @propia, @pedido, @tarifa, @ruta, 'domicilio',
       'Clara Vidal Ramos', 'Calle Granada 12', '29015', 1.10, NOW() + INTERVAL 1 DAY FROM DUAL WHERE @nuevo;
SET @paquete = IF(@nuevo, LAST_INSERT_ID(), NULL);
-- El estado de un paquete solo cambia registrando eventos
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'enviado', 'Málaga', 'manual' FROM DUAL WHERE @nuevo;
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'en_reparto', 'Málaga', 'manual' FROM DUAL WHERE @nuevo AND @en_curso;

-- ---------------------------------------------------------------------
-- Marta Díaz
-- ---------------------------------------------------------------------
SET @repartidor = (SELECT u.id_usuario FROM usuario u JOIN empleado e ON e.id_usuario = u.id_usuario
                   WHERE u.email = 'marta.diaz@amason.com' AND u.activo);

-- Si no tiene ruta actual, una para hoy (salvo que esté de baja o de vacaciones)
INSERT INTO ruta (id_repartidor, id_vehiculo, fecha, estado)
SELECT @repartidor, v.id_vehiculo, CURRENT_DATE, 'planificada'
FROM vehiculo v
WHERE @repartidor IS NOT NULL
  AND v.tipo = 'furgoneta' AND v.estado = 'disponible'
  AND NOT EXISTS (SELECT 1 FROM (SELECT id_vehiculo, id_repartidor FROM ruta
                                 WHERE estado = 'en_curso' OR (estado = 'planificada' AND fecha >= CURRENT_DATE)) a
                  WHERE a.id_vehiculo = v.id_vehiculo OR a.id_repartidor = @repartidor)
  AND NOT EXISTS (SELECT 1 FROM empleado e WHERE e.id_usuario = @repartidor AND e.disponibilidad IN ('baja', 'vacaciones'))
  AND NOT EXISTS (SELECT 1 FROM ausencia_empleado x WHERE x.id_usuario = @repartidor
                  AND CURRENT_DATE BETWEEN x.fecha_inicio AND COALESCE(x.fecha_fin, CURRENT_DATE))
ORDER BY v.id_vehiculo
LIMIT 1;

-- Su ruta actual, con la misma regla que la API
SET @ruta = (SELECT id_ruta FROM ruta
             WHERE id_repartidor = @repartidor
               AND (estado = 'en_curso' OR (estado = 'planificada' AND fecha >= CURRENT_DATE))
             ORDER BY CASE WHEN estado = 'en_curso' THEN 0 ELSE 1 END,
                      CASE WHEN estado = 'en_curso' THEN fecha END DESC, fecha, hora_inicio, id_ruta
             LIMIT 1);
SET @en_curso = (SELECT estado = 'en_curso' FROM ruta WHERE id_ruta = @ruta);

-- AMS2026910004 · Calle Héroe de Sostoa 50, 3º C
SET @nuevo = @cliente IS NOT NULL AND @ruta IS NOT NULL
             AND NOT EXISTS (SELECT 1 FROM paquete WHERE numero_seguimiento = 'AMS2026910004')
             AND EXISTS (SELECT 1 FROM producto WHERE id_empresa = @propia AND activo AND sku IN ('AMS-TEC-011', 'AMS-RAT-010'));
INSERT INTO pedido (id_cliente, tipo, canal, estado, forma_pago, coste_envio)
SELECT @cliente, 'compra', 'web', 'en_curso', 'tarjeta', @envio FROM DUAL WHERE @nuevo;
SET @pedido = IF(@nuevo, LAST_INSERT_ID(), NULL);
INSERT INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario)
SELECT @pedido, id_producto, CASE sku WHEN 'AMS-TEC-011' THEN 1 WHEN 'AMS-RAT-010' THEN 1 END, precio
FROM producto WHERE @nuevo AND id_empresa = @propia AND activo AND precio IS NOT NULL AND sku IN ('AMS-TEC-011', 'AMS-RAT-010');
SET @subtotal = (SELECT SUM(cantidad * precio_unitario) FROM linea_pedido WHERE id_pedido = @pedido);
UPDATE pedido SET subtotal = @subtotal, impuestos = ROUND((@subtotal + @envio) * 0.21, 2),
                  total = @subtotal + @envio + ROUND((@subtotal + @envio) * 0.21, 2)
WHERE id_pedido = @pedido;
INSERT INTO paquete (numero_seguimiento, codigo_recogida, id_empresa, id_pedido, id_tarifa, id_ruta, tipo_entrega,
                     nombre_destinatario, direccion_destino, cp_destino, peso_kg, fecha_estimada)
SELECT 'AMS2026910004', '4248', @propia, @pedido, @tarifa, @ruta, 'domicilio',
       'Iván Cano Prieto', 'Calle Héroe de Sostoa 50, 3º C', '29002', 1.20, NOW() + INTERVAL 1 DAY FROM DUAL WHERE @nuevo;
SET @paquete = IF(@nuevo, LAST_INSERT_ID(), NULL);
-- El estado de un paquete solo cambia registrando eventos
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'enviado', 'Málaga', 'manual' FROM DUAL WHERE @nuevo;
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'en_reparto', 'Málaga', 'manual' FROM DUAL WHERE @nuevo AND @en_curso;

-- AMS2026910005 · Calle Cuarteles 30
SET @nuevo = @cliente IS NOT NULL AND @ruta IS NOT NULL
             AND NOT EXISTS (SELECT 1 FROM paquete WHERE numero_seguimiento = 'AMS2026910005')
             AND EXISTS (SELECT 1 FROM producto WHERE id_empresa = @propia AND activo AND sku IN ('AMS-SAR-013'));
INSERT INTO pedido (id_cliente, tipo, canal, estado, forma_pago, coste_envio)
SELECT @cliente, 'compra', 'web', 'en_curso', 'tarjeta', @envio FROM DUAL WHERE @nuevo;
SET @pedido = IF(@nuevo, LAST_INSERT_ID(), NULL);
INSERT INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario)
SELECT @pedido, id_producto, CASE sku WHEN 'AMS-SAR-013' THEN 1 END, precio
FROM producto WHERE @nuevo AND id_empresa = @propia AND activo AND precio IS NOT NULL AND sku IN ('AMS-SAR-013');
SET @subtotal = (SELECT SUM(cantidad * precio_unitario) FROM linea_pedido WHERE id_pedido = @pedido);
UPDATE pedido SET subtotal = @subtotal, impuestos = ROUND((@subtotal + @envio) * 0.21, 2),
                  total = @subtotal + @envio + ROUND((@subtotal + @envio) * 0.21, 2)
WHERE id_pedido = @pedido;
INSERT INTO paquete (numero_seguimiento, codigo_recogida, id_empresa, id_pedido, id_tarifa, id_ruta, tipo_entrega,
                     nombre_destinatario, direccion_destino, cp_destino, peso_kg, fecha_estimada)
SELECT 'AMS2026910005', '4285', @propia, @pedido, @tarifa, @ruta, 'domicilio',
       'Alba Reyes Soto', 'Calle Cuarteles 30', '29002', 1.30, NOW() + INTERVAL 1 DAY FROM DUAL WHERE @nuevo;
SET @paquete = IF(@nuevo, LAST_INSERT_ID(), NULL);
-- El estado de un paquete solo cambia registrando eventos
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'enviado', 'Málaga', 'manual' FROM DUAL WHERE @nuevo;
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'en_reparto', 'Málaga', 'manual' FROM DUAL WHERE @nuevo AND @en_curso;

-- AMS2026910006 · Calle Ayala 20, 4º A
SET @nuevo = @cliente IS NOT NULL AND @ruta IS NOT NULL
             AND NOT EXISTS (SELECT 1 FROM paquete WHERE numero_seguimiento = 'AMS2026910006')
             AND EXISTS (SELECT 1 FROM producto WHERE id_empresa = @propia AND activo AND sku IN ('AMS-YOG-019', 'AMS-CAM-021'));
INSERT INTO pedido (id_cliente, tipo, canal, estado, forma_pago, coste_envio)
SELECT @cliente, 'compra', 'web', 'en_curso', 'tarjeta', @envio FROM DUAL WHERE @nuevo;
SET @pedido = IF(@nuevo, LAST_INSERT_ID(), NULL);
INSERT INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario)
SELECT @pedido, id_producto, CASE sku WHEN 'AMS-YOG-019' THEN 1 WHEN 'AMS-CAM-021' THEN 2 END, precio
FROM producto WHERE @nuevo AND id_empresa = @propia AND activo AND precio IS NOT NULL AND sku IN ('AMS-YOG-019', 'AMS-CAM-021');
SET @subtotal = (SELECT SUM(cantidad * precio_unitario) FROM linea_pedido WHERE id_pedido = @pedido);
UPDATE pedido SET subtotal = @subtotal, impuestos = ROUND((@subtotal + @envio) * 0.21, 2),
                  total = @subtotal + @envio + ROUND((@subtotal + @envio) * 0.21, 2)
WHERE id_pedido = @pedido;
INSERT INTO paquete (numero_seguimiento, codigo_recogida, id_empresa, id_pedido, id_tarifa, id_ruta, tipo_entrega,
                     nombre_destinatario, direccion_destino, cp_destino, peso_kg, fecha_estimada)
SELECT 'AMS2026910006', '4322', @propia, @pedido, @tarifa, @ruta, 'domicilio',
       'Óscar Nieto Gil', 'Calle Ayala 20, 4º A', '29002', 1.40, NOW() + INTERVAL 1 DAY FROM DUAL WHERE @nuevo;
SET @paquete = IF(@nuevo, LAST_INSERT_ID(), NULL);
-- El estado de un paquete solo cambia registrando eventos
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'enviado', 'Málaga', 'manual' FROM DUAL WHERE @nuevo;
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'en_reparto', 'Málaga', 'manual' FROM DUAL WHERE @nuevo AND @en_curso;

-- ---------------------------------------------------------------------
-- Sergio Navarro
-- ---------------------------------------------------------------------
SET @repartidor = (SELECT u.id_usuario FROM usuario u JOIN empleado e ON e.id_usuario = u.id_usuario
                   WHERE u.email = 'sergio.navarro@amason.com' AND u.activo);

-- Si no tiene ruta actual, una para hoy (salvo que esté de baja o de vacaciones)
INSERT INTO ruta (id_repartidor, id_vehiculo, fecha, estado)
SELECT @repartidor, v.id_vehiculo, CURRENT_DATE, 'planificada'
FROM vehiculo v
WHERE @repartidor IS NOT NULL
  AND v.tipo = 'furgoneta' AND v.estado = 'disponible'
  AND NOT EXISTS (SELECT 1 FROM (SELECT id_vehiculo, id_repartidor FROM ruta
                                 WHERE estado = 'en_curso' OR (estado = 'planificada' AND fecha >= CURRENT_DATE)) a
                  WHERE a.id_vehiculo = v.id_vehiculo OR a.id_repartidor = @repartidor)
  AND NOT EXISTS (SELECT 1 FROM empleado e WHERE e.id_usuario = @repartidor AND e.disponibilidad IN ('baja', 'vacaciones'))
  AND NOT EXISTS (SELECT 1 FROM ausencia_empleado x WHERE x.id_usuario = @repartidor
                  AND CURRENT_DATE BETWEEN x.fecha_inicio AND COALESCE(x.fecha_fin, CURRENT_DATE))
ORDER BY v.id_vehiculo
LIMIT 1;

-- Su ruta actual, con la misma regla que la API
SET @ruta = (SELECT id_ruta FROM ruta
             WHERE id_repartidor = @repartidor
               AND (estado = 'en_curso' OR (estado = 'planificada' AND fecha >= CURRENT_DATE))
             ORDER BY CASE WHEN estado = 'en_curso' THEN 0 ELSE 1 END,
                      CASE WHEN estado = 'en_curso' THEN fecha END DESC, fecha, hora_inicio, id_ruta
             LIMIT 1);
SET @en_curso = (SELECT estado = 'en_curso' FROM ruta WHERE id_ruta = @ruta);

-- AMS2026910007 · Calle Victoria 20, 1º D
SET @nuevo = @cliente IS NOT NULL AND @ruta IS NOT NULL
             AND NOT EXISTS (SELECT 1 FROM paquete WHERE numero_seguimiento = 'AMS2026910007')
             AND EXISTS (SELECT 1 FROM producto WHERE id_empresa = @propia AND activo AND sku IN ('AMS-REC-018', 'AMS-BOL-017'));
INSERT INTO pedido (id_cliente, tipo, canal, estado, forma_pago, coste_envio)
SELECT @cliente, 'compra', 'web', 'en_curso', 'tarjeta', @envio FROM DUAL WHERE @nuevo;
SET @pedido = IF(@nuevo, LAST_INSERT_ID(), NULL);
INSERT INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario)
SELECT @pedido, id_producto, CASE sku WHEN 'AMS-REC-018' THEN 1 WHEN 'AMS-BOL-017' THEN 1 END, precio
FROM producto WHERE @nuevo AND id_empresa = @propia AND activo AND precio IS NOT NULL AND sku IN ('AMS-REC-018', 'AMS-BOL-017');
SET @subtotal = (SELECT SUM(cantidad * precio_unitario) FROM linea_pedido WHERE id_pedido = @pedido);
UPDATE pedido SET subtotal = @subtotal, impuestos = ROUND((@subtotal + @envio) * 0.21, 2),
                  total = @subtotal + @envio + ROUND((@subtotal + @envio) * 0.21, 2)
WHERE id_pedido = @pedido;
INSERT INTO paquete (numero_seguimiento, codigo_recogida, id_empresa, id_pedido, id_tarifa, id_ruta, tipo_entrega,
                     nombre_destinatario, direccion_destino, cp_destino, peso_kg, fecha_estimada)
SELECT 'AMS2026910007', '4359', @propia, @pedido, @tarifa, @ruta, 'domicilio',
       'Julia Peña Lara', 'Calle Victoria 20, 1º D', '29012', 1.50, NOW() + INTERVAL 1 DAY FROM DUAL WHERE @nuevo;
SET @paquete = IF(@nuevo, LAST_INSERT_ID(), NULL);
-- El estado de un paquete solo cambia registrando eventos
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'enviado', 'Málaga', 'manual' FROM DUAL WHERE @nuevo;
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'en_reparto', 'Málaga', 'manual' FROM DUAL WHERE @nuevo AND @en_curso;

-- AMS2026910008 · Calle Cristo de la Epidemia 30
SET @nuevo = @cliente IS NOT NULL AND @ruta IS NOT NULL
             AND NOT EXISTS (SELECT 1 FROM paquete WHERE numero_seguimiento = 'AMS2026910008')
             AND EXISTS (SELECT 1 FROM producto WHERE id_empresa = @propia AND activo AND sku IN ('AMS-MAN-020'));
INSERT INTO pedido (id_cliente, tipo, canal, estado, forma_pago, coste_envio)
SELECT @cliente, 'compra', 'web', 'en_curso', 'tarjeta', @envio FROM DUAL WHERE @nuevo;
SET @pedido = IF(@nuevo, LAST_INSERT_ID(), NULL);
INSERT INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario)
SELECT @pedido, id_producto, CASE sku WHEN 'AMS-MAN-020' THEN 1 END, precio
FROM producto WHERE @nuevo AND id_empresa = @propia AND activo AND precio IS NOT NULL AND sku IN ('AMS-MAN-020');
SET @subtotal = (SELECT SUM(cantidad * precio_unitario) FROM linea_pedido WHERE id_pedido = @pedido);
UPDATE pedido SET subtotal = @subtotal, impuestos = ROUND((@subtotal + @envio) * 0.21, 2),
                  total = @subtotal + @envio + ROUND((@subtotal + @envio) * 0.21, 2)
WHERE id_pedido = @pedido;
INSERT INTO paquete (numero_seguimiento, codigo_recogida, id_empresa, id_pedido, id_tarifa, id_ruta, tipo_entrega,
                     nombre_destinatario, direccion_destino, cp_destino, peso_kg, fecha_estimada)
SELECT 'AMS2026910008', '4396', @propia, @pedido, @tarifa, @ruta, 'domicilio',
       'Mario Cortés Blanco', 'Calle Cristo de la Epidemia 30', '29013', 1.60, NOW() + INTERVAL 1 DAY FROM DUAL WHERE @nuevo;
SET @paquete = IF(@nuevo, LAST_INSERT_ID(), NULL);
-- El estado de un paquete solo cambia registrando eventos
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'enviado', 'Málaga', 'manual' FROM DUAL WHERE @nuevo;
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'en_reparto', 'Málaga', 'manual' FROM DUAL WHERE @nuevo AND @en_curso;

-- AMS2026910009 · Avenida Juan Sebastián Elcano 50
SET @nuevo = @cliente IS NOT NULL AND @ruta IS NOT NULL
             AND NOT EXISTS (SELECT 1 FROM paquete WHERE numero_seguimiento = 'AMS2026910009')
             AND EXISTS (SELECT 1 FROM producto WHERE id_empresa = @propia AND activo AND sku IN ('AMS-GOR-022', 'AMS-CAM-021'));
INSERT INTO pedido (id_cliente, tipo, canal, estado, forma_pago, coste_envio)
SELECT @cliente, 'compra', 'web', 'en_curso', 'tarjeta', @envio FROM DUAL WHERE @nuevo;
SET @pedido = IF(@nuevo, LAST_INSERT_ID(), NULL);
INSERT INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario)
SELECT @pedido, id_producto, CASE sku WHEN 'AMS-GOR-022' THEN 2 WHEN 'AMS-CAM-021' THEN 1 END, precio
FROM producto WHERE @nuevo AND id_empresa = @propia AND activo AND precio IS NOT NULL AND sku IN ('AMS-GOR-022', 'AMS-CAM-021');
SET @subtotal = (SELECT SUM(cantidad * precio_unitario) FROM linea_pedido WHERE id_pedido = @pedido);
UPDATE pedido SET subtotal = @subtotal, impuestos = ROUND((@subtotal + @envio) * 0.21, 2),
                  total = @subtotal + @envio + ROUND((@subtotal + @envio) * 0.21, 2)
WHERE id_pedido = @pedido;
INSERT INTO paquete (numero_seguimiento, codigo_recogida, id_empresa, id_pedido, id_tarifa, id_ruta, tipo_entrega,
                     nombre_destinatario, direccion_destino, cp_destino, peso_kg, fecha_estimada)
SELECT 'AMS2026910009', '4433', @propia, @pedido, @tarifa, @ruta, 'domicilio',
       'Eva Santos Rey', 'Avenida Juan Sebastián Elcano 50', '29017', 1.70, NOW() + INTERVAL 1 DAY FROM DUAL WHERE @nuevo;
SET @paquete = IF(@nuevo, LAST_INSERT_ID(), NULL);
-- El estado de un paquete solo cambia registrando eventos
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'enviado', 'Málaga', 'manual' FROM DUAL WHERE @nuevo;
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'en_reparto', 'Málaga', 'manual' FROM DUAL WHERE @nuevo AND @en_curso;

-- ---------------------------------------------------------------------
-- Reparto Prueba
-- ---------------------------------------------------------------------
SET @repartidor = (SELECT u.id_usuario FROM usuario u JOIN empleado e ON e.id_usuario = u.id_usuario
                   WHERE u.email = 'reparto.prueba@amason.com' AND u.activo);

-- Si no tiene ruta actual, una para hoy (salvo que esté de baja o de vacaciones)
INSERT INTO ruta (id_repartidor, id_vehiculo, fecha, estado)
SELECT @repartidor, v.id_vehiculo, CURRENT_DATE, 'planificada'
FROM vehiculo v
WHERE @repartidor IS NOT NULL
  AND v.tipo = 'furgoneta' AND v.estado = 'disponible'
  AND NOT EXISTS (SELECT 1 FROM (SELECT id_vehiculo, id_repartidor FROM ruta
                                 WHERE estado = 'en_curso' OR (estado = 'planificada' AND fecha >= CURRENT_DATE)) a
                  WHERE a.id_vehiculo = v.id_vehiculo OR a.id_repartidor = @repartidor)
  AND NOT EXISTS (SELECT 1 FROM empleado e WHERE e.id_usuario = @repartidor AND e.disponibilidad IN ('baja', 'vacaciones'))
  AND NOT EXISTS (SELECT 1 FROM ausencia_empleado x WHERE x.id_usuario = @repartidor
                  AND CURRENT_DATE BETWEEN x.fecha_inicio AND COALESCE(x.fecha_fin, CURRENT_DATE))
ORDER BY v.id_vehiculo
LIMIT 1;

-- Su ruta actual, con la misma regla que la API
SET @ruta = (SELECT id_ruta FROM ruta
             WHERE id_repartidor = @repartidor
               AND (estado = 'en_curso' OR (estado = 'planificada' AND fecha >= CURRENT_DATE))
             ORDER BY CASE WHEN estado = 'en_curso' THEN 0 ELSE 1 END,
                      CASE WHEN estado = 'en_curso' THEN fecha END DESC, fecha, hora_inicio, id_ruta
             LIMIT 1);
SET @en_curso = (SELECT estado = 'en_curso' FROM ruta WHERE id_ruta = @ruta);

-- AMS2026910010 · Calle Mármoles 20, 2º B
SET @nuevo = @cliente IS NOT NULL AND @ruta IS NOT NULL
             AND NOT EXISTS (SELECT 1 FROM paquete WHERE numero_seguimiento = 'AMS2026910010')
             AND EXISTS (SELECT 1 FROM producto WHERE id_empresa = @propia AND activo AND sku IN ('AMS-RAT-010', 'AMS-AGE-016'));
INSERT INTO pedido (id_cliente, tipo, canal, estado, forma_pago, coste_envio)
SELECT @cliente, 'compra', 'web', 'en_curso', 'tarjeta', @envio FROM DUAL WHERE @nuevo;
SET @pedido = IF(@nuevo, LAST_INSERT_ID(), NULL);
INSERT INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario)
SELECT @pedido, id_producto, CASE sku WHEN 'AMS-RAT-010' THEN 1 WHEN 'AMS-AGE-016' THEN 1 END, precio
FROM producto WHERE @nuevo AND id_empresa = @propia AND activo AND precio IS NOT NULL AND sku IN ('AMS-RAT-010', 'AMS-AGE-016');
SET @subtotal = (SELECT SUM(cantidad * precio_unitario) FROM linea_pedido WHERE id_pedido = @pedido);
UPDATE pedido SET subtotal = @subtotal, impuestos = ROUND((@subtotal + @envio) * 0.21, 2),
                  total = @subtotal + @envio + ROUND((@subtotal + @envio) * 0.21, 2)
WHERE id_pedido = @pedido;
INSERT INTO paquete (numero_seguimiento, codigo_recogida, id_empresa, id_pedido, id_tarifa, id_ruta, tipo_entrega,
                     nombre_destinatario, direccion_destino, cp_destino, peso_kg, fecha_estimada)
SELECT 'AMS2026910010', '4470', @propia, @pedido, @tarifa, @ruta, 'domicilio',
       'Rubén Ibáñez Sanz', 'Calle Mármoles 20, 2º B', '29007', 1.80, NOW() + INTERVAL 1 DAY FROM DUAL WHERE @nuevo;
SET @paquete = IF(@nuevo, LAST_INSERT_ID(), NULL);
-- El estado de un paquete solo cambia registrando eventos
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'enviado', 'Málaga', 'manual' FROM DUAL WHERE @nuevo;
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'en_reparto', 'Málaga', 'manual' FROM DUAL WHERE @nuevo AND @en_curso;

-- AMS2026910011 · Calle Trinidad 20
SET @nuevo = @cliente IS NOT NULL AND @ruta IS NOT NULL
             AND NOT EXISTS (SELECT 1 FROM paquete WHERE numero_seguimiento = 'AMS2026910011')
             AND EXISTS (SELECT 1 FROM producto WHERE id_empresa = @propia AND activo AND sku IN ('AMS-ALT-009'));
INSERT INTO pedido (id_cliente, tipo, canal, estado, forma_pago, coste_envio)
SELECT @cliente, 'compra', 'web', 'en_curso', 'tarjeta', @envio FROM DUAL WHERE @nuevo;
SET @pedido = IF(@nuevo, LAST_INSERT_ID(), NULL);
INSERT INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario)
SELECT @pedido, id_producto, CASE sku WHEN 'AMS-ALT-009' THEN 1 END, precio
FROM producto WHERE @nuevo AND id_empresa = @propia AND activo AND precio IS NOT NULL AND sku IN ('AMS-ALT-009');
SET @subtotal = (SELECT SUM(cantidad * precio_unitario) FROM linea_pedido WHERE id_pedido = @pedido);
UPDATE pedido SET subtotal = @subtotal, impuestos = ROUND((@subtotal + @envio) * 0.21, 2),
                  total = @subtotal + @envio + ROUND((@subtotal + @envio) * 0.21, 2)
WHERE id_pedido = @pedido;
INSERT INTO paquete (numero_seguimiento, codigo_recogida, id_empresa, id_pedido, id_tarifa, id_ruta, tipo_entrega,
                     nombre_destinatario, direccion_destino, cp_destino, peso_kg, fecha_estimada)
SELECT 'AMS2026910011', '4507', @propia, @pedido, @tarifa, @ruta, 'domicilio',
       'Sara Molina Cruz', 'Calle Trinidad 20', '29009', 1.90, NOW() + INTERVAL 1 DAY FROM DUAL WHERE @nuevo;
SET @paquete = IF(@nuevo, LAST_INSERT_ID(), NULL);
-- El estado de un paquete solo cambia registrando eventos
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'enviado', 'Málaga', 'manual' FROM DUAL WHERE @nuevo;
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'en_reparto', 'Málaga', 'manual' FROM DUAL WHERE @nuevo AND @en_curso;

-- AMS2026910012 · Calle Martínez Maldonado 20, 5º A
SET @nuevo = @cliente IS NOT NULL AND @ruta IS NOT NULL
             AND NOT EXISTS (SELECT 1 FROM paquete WHERE numero_seguimiento = 'AMS2026910012')
             AND EXISTS (SELECT 1 FROM producto WHERE id_empresa = @propia AND activo AND sku IN ('AMS-VEL-015', 'AMS-TOA-014'));
INSERT INTO pedido (id_cliente, tipo, canal, estado, forma_pago, coste_envio)
SELECT @cliente, 'compra', 'web', 'en_curso', 'tarjeta', @envio FROM DUAL WHERE @nuevo;
SET @pedido = IF(@nuevo, LAST_INSERT_ID(), NULL);
INSERT INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario)
SELECT @pedido, id_producto, CASE sku WHEN 'AMS-VEL-015' THEN 3 WHEN 'AMS-TOA-014' THEN 1 END, precio
FROM producto WHERE @nuevo AND id_empresa = @propia AND activo AND precio IS NOT NULL AND sku IN ('AMS-VEL-015', 'AMS-TOA-014');
SET @subtotal = (SELECT SUM(cantidad * precio_unitario) FROM linea_pedido WHERE id_pedido = @pedido);
UPDATE pedido SET subtotal = @subtotal, impuestos = ROUND((@subtotal + @envio) * 0.21, 2),
                  total = @subtotal + @envio + ROUND((@subtotal + @envio) * 0.21, 2)
WHERE id_pedido = @pedido;
INSERT INTO paquete (numero_seguimiento, codigo_recogida, id_empresa, id_pedido, id_tarifa, id_ruta, tipo_entrega,
                     nombre_destinatario, direccion_destino, cp_destino, peso_kg, fecha_estimada)
SELECT 'AMS2026910012', '4544', @propia, @pedido, @tarifa, @ruta, 'domicilio',
       'Diego Pardo León', 'Calle Martínez Maldonado 20, 5º A', '29007', 2.00, NOW() + INTERVAL 1 DAY FROM DUAL WHERE @nuevo;
SET @paquete = IF(@nuevo, LAST_INSERT_ID(), NULL);
-- El estado de un paquete solo cambia registrando eventos
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'enviado', 'Málaga', 'manual' FROM DUAL WHERE @nuevo;
INSERT INTO evento_seguimiento (id_paquete, estado, ciudad, origen)
SELECT @paquete, 'en_reparto', 'Málaga', 'manual' FROM DUAL WHERE @nuevo AND @en_curso;

COMMIT;

-- Resultado: tienen que salir 12 paquetes. Si falta algún repartidor, es que no está en la base, no tiene
-- la cuenta activa, está de baja o no quedaba ninguna furgoneta libre para crearle una ruta.
SELECT u.nombre AS repartidor, p.id_ruta AS ruta, p.numero_seguimiento AS paquete, p.estado,
       p.direccion_destino AS direccion, p.cp_destino AS cp, p.id_pedido AS pedido, pe.total
FROM paquete p
JOIN pedido pe ON pe.id_pedido = p.id_pedido
JOIN ruta r ON r.id_ruta = p.id_ruta
JOIN usuario u ON u.id_usuario = r.id_repartidor
WHERE p.numero_seguimiento LIKE 'AMS20269100__'
ORDER BY p.numero_seguimiento;
