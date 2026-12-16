-- =====================================================================
-- amaSón · Todas las direcciones, en Málaga
--
-- Cambia las direcciones que no son de Málaga capital (código postal 290xx) por calles reales de Málaga:
--   · Clientes, sus direcciones, paquetes, puntos de recogida, proveedores, almacén y dirección de la empresa.
--   · Dónde se registró cada paso de los paquetes, las incidencias, las posiciones de las furgonetas y el
--     recorrido previsto de las rutas, si estaban fuera de Málaga.
-- La misma dirección antigua pasa siempre a la misma nueva: un cliente y sus paquetes siguen coincidiendo.
--
--   · CAMBIA datos y no se puede deshacer: exporta antes la base de datos (en phpMyAdmin, pestaña Exportar).
--   · No toca lo que ya está en Málaga, ni estados, fechas, nombres o teléfonos. No borra nada.
--   · Se puede ejecutar otra vez: la segunda no cambia nada.
--   · La base avisa a administración cada vez que cambian los datos de un cliente o un proveedor, así que
--     aparecerá una alerta por cada uno. No se manda ningún correo.
--
-- Necesita el esquema v11. Si algo falla, se para y no se guarda ningún cambio.
-- Direcciones y coordenadas: © colaboradores de OpenStreetMap.
-- =====================================================================
SET NAMES utf8mb4;

-- ---------------------------------------------------------------------
-- 1 · Direcciones nuevas (en tablas temporales: desaparecen al cerrar la conexión)
-- ---------------------------------------------------------------------
DROP TEMPORARY TABLE IF EXISTS malaga, antiguas, cambios;

-- Los COLLATE de más abajo permiten comparar los textos aunque la base y sus tablas los ordenen distinto
CREATE TEMPORARY TABLE malaga (n INT PRIMARY KEY, latitud DECIMAL(9,6), longitud DECIMAL(9,6), KEY (direccion))
SELECT 0 AS n, direccion_destino AS direccion, cp_destino AS cp FROM paquete WHERE FALSE;

INSERT INTO malaga (n, direccion, cp, latitud, longitud) VALUES
    (1, 'Calle Marqués de Larios 4', '29005', 36.720195, -4.421739),
    (2, 'Calle Carretería 50', '29008', 36.723077, -4.423835),
    (3, 'Calle Beatas 20', '29008', 36.72311, -4.419745),
    (4, 'Calle Granada 12', '29015', 36.721607, -4.421198),
    (5, 'Calle Victoria 20', '29012', 36.723723, -4.416194),
    (6, 'Calle Nueva 20', '29005', 36.720168, -4.422791),
    (7, 'Calle Cuarteles 30', '29002', 36.713757, -4.428306),
    (8, 'Calle Ayala 20', '29002', 36.709438, -4.432125),
    (9, 'Calle Héroe de Sostoa 50', '29002', 36.709028, -4.434229),
    (10, 'Calle Salitre 20', '29002', 36.71344, -4.427676),
    (11, 'Avenida de la Aurora 20', '29002', 36.716285, -4.430878),
    (12, 'Calle Mármoles 20', '29007', 36.721732, -4.427476),
    (13, 'Calle Trinidad 20', '29009', 36.72303, -4.426993),
    (14, 'Calle Martínez Maldonado 20', '29007', 36.721562, -4.433747),
    (15, 'Avenida de Velázquez 50', '29003', 36.697332, -4.449286),
    (16, 'Calle Cristo de la Epidemia 30', '29013', 36.72854, -4.414347),
    (17, 'Avenida Juan Sebastián Elcano 50', '29017', 36.72225, -4.376418),
    (18, 'Calle Compás de la Victoria 10', '29012', 36.727612, -4.413445),
    (19, 'Calle Tomás Heredia 8', '29001', 36.71645, -4.423313),
    (20, 'Alameda Principal 20', '29005', 36.717762, -4.423607),
    (21, 'Calle Alemania 10', '29001', 36.713751, -4.425058),
    (22, 'Calle Hilera 8', '29007', 36.718326, -4.43023),
    (23, 'Calle Armengual de la Mota 20', '29007', 36.719847, -4.42911),
    (24, 'Calle Mauricio Moro Pareto 2', '29006', 36.713675, -4.434227),
    (25, 'Calle Don Cristián 10', '29007', 36.718893, -4.429458),
    (26, 'Calle Ollerías 20', '29012', 36.724913, -4.421993),
    (27, 'Calle Dos Aceras 20', '29012', 36.725041, -4.420637),
    (28, 'Calle Postigo de Arance 10', '29008', 36.722685, -4.424929),
    (29, 'Calle Cárcer 5', '29008', 36.723987, -4.419447),
    (30, 'Calle Comedias 10', '29008', 36.722586, -4.421894),
    (31, 'Calle Casapalma 5', '29008', 36.723022, -4.420361),
    (32, 'Calle Madre de Dios 20', '29012', 36.724077, -4.418845),
    (33, 'Calle Capuchinos 10', '29013', 36.727491, -4.422109),
    (34, 'Calle Fernández Fermina 10', '29006', 36.713663, -4.441626),
    (35, 'Calle La Hoz 20', '29002', 36.703453, -4.437864),
    (36, 'Calle Gaona 5', '29012', 36.724893, -4.420872),
    (37, 'Calle Especería 10', '29005', 36.720935, -4.422929),
    (38, 'Calle San Juan 10', '29005', 36.720595, -4.423671),
    (39, 'Calle Echegaray 5', '29015', 36.721561, -4.419309),
    (40, 'Calle Císter 5', '29015', 36.720687, -4.418649),
    (41, 'Calle Alcazabilla 10', '29015', 36.721895, -4.416972),
    (42, 'Calle Bolivia 50', '29017', 36.721379, -4.378861),
    (43, 'Calle Cervantes 10', '29016', 36.719427, -4.410034),
    (44, 'Calle Maestranza 10', '29016', 36.719725, -4.410082),
    (45, 'Calle Vendeja 10', '29001', 36.716928, -4.421492),
    (46, 'Calle Córdoba 6', '29001', 36.716471, -4.422225),
    (47, 'Calle Trinidad Grund 10', '29001', 36.717213, -4.421872),
    (48, 'Calle Goya 10', '29002', 36.705828, -4.437464),
    (49, 'Calle Ferrándiz 20', '29012', 36.72718, -4.412233);

SET @total = (SELECT COUNT(*) FROM malaga);

-- El almacén: la puerta del Colegio San José, de donde salen las rutas en la app
SET @alm_direccion = 'Calle Virgen de las Flores', @alm_cp = '29007', @alm_lat = 36.720416, @alm_lon = -4.443150;

CREATE TEMPORARY TABLE antiguas (id INT AUTO_INCREMENT PRIMARY KEY, UNIQUE KEY (direccion, cp))
SELECT direccion_destino AS direccion, cp_destino AS cp FROM paquete WHERE FALSE;

START TRANSACTION;

-- Primero los puntos de recogida, para que cada uno tenga una dirección distinta
INSERT IGNORE INTO antiguas (direccion, cp) SELECT direccion, codigo_postal FROM punto_colaborador WHERE codigo_postal NOT LIKE '290%' ORDER BY id_usuario;
INSERT IGNORE INTO antiguas (direccion, cp) SELECT direccion_destino, cp_destino FROM paquete WHERE cp_destino NOT LIKE '290%' ORDER BY id_paquete;
INSERT IGNORE INTO antiguas (direccion, cp) SELECT direccion, codigo_postal FROM direccion WHERE codigo_postal NOT LIKE '290%' ORDER BY id_direccion;
INSERT IGNORE INTO antiguas (direccion, cp) SELECT direccion, COALESCE(codigo_postal, '') FROM cliente
WHERE direccion IS NOT NULL AND COALESCE(codigo_postal, '') NOT LIKE '290%' ORDER BY id_cliente;
INSERT IGNORE INTO antiguas (direccion, cp) SELECT LEFT(direccion, 255), 'prov' FROM proveedor
WHERE direccion IS NOT NULL AND direccion NOT LIKE '%, 290__ Málaga' ORDER BY id_proveedor;

-- Los números del autoincremento pueden tener huecos: se numeran seguidos para repartir bien las calles
CREATE TEMPORARY TABLE cambios (KEY (antigua, cp_antiguo))
SELECT a.direccion AS antigua, a.cp AS cp_antiguo, m.direccion, m.cp, m.latitud, m.longitud
FROM (SELECT direccion, cp, ROW_NUMBER() OVER (ORDER BY id) AS fila FROM antiguas) a
JOIN malaga m ON m.n = 1 + (a.fila - 1) % @total;

-- ---------------------------------------------------------------------
-- 2 · Direcciones
-- ---------------------------------------------------------------------
UPDATE punto_colaborador x JOIN cambios c ON c.antigua = x.direccion COLLATE utf8mb4_unicode_ci AND c.cp_antiguo = x.codigo_postal COLLATE utf8mb4_unicode_ci
SET x.direccion = c.direccion, x.codigo_postal = c.cp, x.ciudad = 'Málaga', x.latitud = c.latitud, x.longitud = c.longitud;

-- Los que ya eran de Málaga pero no tenían posición guardada
UPDATE punto_colaborador x JOIN malaga m ON m.direccion = x.direccion COLLATE utf8mb4_unicode_ci AND m.cp = x.codigo_postal COLLATE utf8mb4_unicode_ci
SET x.latitud = m.latitud, x.longitud = m.longitud
WHERE x.latitud IS NULL OR x.longitud IS NULL;

UPDATE paquete x JOIN cambios c ON c.antigua = x.direccion_destino COLLATE utf8mb4_unicode_ci AND c.cp_antiguo = x.cp_destino COLLATE utf8mb4_unicode_ci
SET x.direccion_destino = c.direccion, x.cp_destino = c.cp;

UPDATE direccion x JOIN cambios c ON c.antigua = x.direccion COLLATE utf8mb4_unicode_ci AND c.cp_antiguo = x.codigo_postal COLLATE utf8mb4_unicode_ci
SET x.direccion = c.direccion, x.codigo_postal = c.cp, x.ciudad = 'Málaga', x.provincia = 'Málaga';

UPDATE cliente x JOIN cambios c ON c.antigua = x.direccion COLLATE utf8mb4_unicode_ci AND c.cp_antiguo = COALESCE(x.codigo_postal, '') COLLATE utf8mb4_unicode_ci
SET x.direccion = c.direccion, x.codigo_postal = c.cp, x.ciudad = 'Málaga';

UPDATE proveedor x JOIN cambios c ON c.antigua = x.direccion COLLATE utf8mb4_unicode_ci AND c.cp_antiguo = 'prov'
SET x.direccion = CONCAT(c.direccion, ', ', c.cp, ' Málaga');

UPDATE almacen SET direccion = @alm_direccion, ciudad = 'Málaga', codigo_postal = @alm_cp, latitud = @alm_lat, longitud = @alm_lon
WHERE codigo_postal NOT LIKE '290%';

UPDATE configuracion SET valor = CONCAT(@alm_direccion, ', ', @alm_cp, ' Málaga')
WHERE clave = 'direccion_empresa' AND valor NOT LIKE '%Málaga%';

-- ---------------------------------------------------------------------
-- 3 · Posiciones que estaban fuera de Málaga
-- ---------------------------------------------------------------------
-- Cada paso, donde ocurrió: en el punto, en casa del destinatario o en el almacén.
-- Si no se conoce la posición de la dirección se queda vacía, y la app busca la dirección en el mapa.
UPDATE evento_seguimiento e
JOIN paquete p ON p.id_paquete = e.id_paquete
LEFT JOIN punto_colaborador pc ON pc.id_usuario = p.id_punto
LEFT JOIN malaga m ON m.direccion = p.direccion_destino COLLATE utf8mb4_unicode_ci
SET e.ciudad = 'Málaga',
    e.latitud = CASE
        WHEN e.estado = 'en_punto_recogida' OR (e.estado = 'entregado' AND p.entregado_en = 'punto_recogida') THEN pc.latitud
        WHEN e.estado = 'entregado' THEN m.latitud ELSE @alm_lat END,
    e.longitud = CASE
        WHEN e.estado = 'en_punto_recogida' OR (e.estado = 'entregado' AND p.entregado_en = 'punto_recogida') THEN pc.longitud
        WHEN e.estado = 'entregado' THEN m.longitud ELSE @alm_lon END
WHERE e.latitud NOT BETWEEN 36.6 AND 36.85 OR e.longitud NOT BETWEEN -4.7 AND -4.2;

UPDATE evento_seguimiento SET ciudad = 'Málaga' WHERE ciudad <> 'Málaga';

UPDATE incidencia_paquete i
JOIN paquete p ON p.id_paquete = i.id_paquete
LEFT JOIN malaga m ON m.direccion = p.direccion_destino COLLATE utf8mb4_unicode_ci
SET i.latitud = m.latitud, i.longitud = m.longitud
WHERE i.latitud NOT BETWEEN 36.6 AND 36.85 OR i.longitud NOT BETWEEN -4.7 AND -4.2;

UPDATE posicion_vehiculo SET latitud = @alm_lat, longitud = @alm_lon
WHERE latitud NOT BETWEEN 36.6 AND 36.85 OR longitud NOT BETWEEN -4.7 AND -4.2;

-- Recorrido previsto: almacén, las paradas en su orden y vuelta al almacén
UPDATE ruta r
LEFT JOIN (
    SELECT p.id_ruta, GROUP_CONCAT(CONCAT('[', COALESCE(pc.latitud, m.latitud), ',', COALESCE(pc.longitud, m.longitud), ']')
                                   ORDER BY p.orden_ruta, p.id_paquete SEPARATOR ',') AS paradas
    FROM paquete p
    LEFT JOIN punto_colaborador pc ON pc.id_usuario = p.id_punto AND p.tipo_entrega = 'punto_recogida'
    LEFT JOIN malaga m ON m.direccion = p.direccion_destino COLLATE utf8mb4_unicode_ci
    WHERE p.id_ruta IS NOT NULL
    GROUP BY p.id_ruta
) x ON x.id_ruta = r.id_ruta
SET r.recorrido_previsto = IF(x.paradas IS NULL, NULL,
    CONCAT('[[', @alm_lat, ',', @alm_lon, '],', x.paradas, ',[', @alm_lat, ',', @alm_lon, ']]'))
WHERE r.recorrido_previsto IS NOT NULL
  AND JSON_UNQUOTE(JSON_EXTRACT(r.recorrido_previsto, '$[0][0]')) + 0 NOT BETWEEN 36.6 AND 36.85;

COMMIT;

-- ---------------------------------------------------------------------
-- 4 · Comprobación: todo tiene que salir a 0
-- ---------------------------------------------------------------------
SELECT (SELECT COUNT(*) FROM paquete WHERE cp_destino NOT LIKE '290%') AS paquetes_fuera,
       (SELECT COUNT(*) FROM punto_colaborador WHERE codigo_postal NOT LIKE '290%') AS puntos_fuera,
       (SELECT COUNT(*) FROM cliente WHERE direccion IS NOT NULL AND COALESCE(codigo_postal, '') NOT LIKE '290%') AS clientes_fuera,
       (SELECT COUNT(*) FROM direccion WHERE codigo_postal NOT LIKE '290%') AS direcciones_fuera,
       (SELECT COUNT(*) FROM evento_seguimiento WHERE latitud NOT BETWEEN 36.6 AND 36.85) AS pasos_fuera;

DROP TEMPORARY TABLE IF EXISTS malaga, antiguas, cambios;
