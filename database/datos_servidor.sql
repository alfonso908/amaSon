-- =====================================================================
-- amaSón · Datos ficticios para probar la aplicación en una base de datos que ya existe
-- (la del servidor del centro, con el esquema v11 y sus datos oficiales).
--
-- Solo añade, no borra ni cambia nada de lo que ya hay. Busca por nombre, correo o SKU, no por número,
-- así que vale aunque los ids no coincidan. Se puede volver a ejecutar: lo que ya está no se repite.
-- Contraseña de todas las cuentas nuevas: Amason2026! (solo para pruebas).
--
-- Orden: 1) este fichero, 2) textos.sql (textos de las pantallas en español e inglés).
--   mysql --default-character-set=utf8mb4 -h SERVIDOR -u USUARIO -p BASE_DE_DATOS < database/datos_servidor.sql
-- =====================================================================
SET NAMES utf8mb4;

-- Hash de Amason2026! (ASP.NET Identity, el mismo que usa la API)
SET @hash = 'AQAAAAIAAYagAAAAEPN+LVzlU9Qt+pCeDeekQzaftWV0RDegX2PSYnqScNeoPHWK233PyzVobpy6gh7Ptw==';

-- El administrador que ya está en la base de datos firma las altas
SET @admin = (SELECT id_usuario FROM usuario WHERE email = 'carlos.ruiz@amason.com');

-- ---------------------------------------------------------------------
-- 1 · Departamento y rol de Ventas, y permisos de la aplicación
-- ---------------------------------------------------------------------

INSERT INTO departamento (nombre, descripcion)
SELECT 'Ventas', 'Pedidos, clientes y reclamaciones' FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM departamento WHERE nombre = 'Ventas');

SET @d_direccion = (SELECT id_departamento FROM departamento WHERE nombre = 'Dirección');
SET @d_admin     = (SELECT id_departamento FROM departamento WHERE nombre = 'Administración');
SET @d_logistica = (SELECT id_departamento FROM departamento WHERE nombre = 'Logística');
SET @d_reparto   = (SELECT id_departamento FROM departamento WHERE nombre = 'Reparto');
SET @d_compras   = (SELECT id_departamento FROM departamento WHERE nombre = 'Compras');
SET @d_conta     = (SELECT id_departamento FROM departamento WHERE nombre = 'Contabilidad');
SET @d_ventas    = (SELECT id_departamento FROM departamento WHERE nombre = 'Ventas');

INSERT INTO rol (nombre, descripcion, id_departamento, es_de_sistema)
SELECT 'Ventas', 'Personal de ventas', @d_ventas, FALSE FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM rol WHERE nombre = 'Ventas');

SET @r_ceo       = (SELECT id_rol FROM rol WHERE nombre = 'Ceo');
SET @r_admin     = (SELECT id_rol FROM rol WHERE nombre = 'JefeAdministracion');
SET @r_jefelog   = (SELECT id_rol FROM rol WHERE nombre = 'JefeLogistica');
SET @r_logistica = (SELECT id_rol FROM rol WHERE nombre = 'Logistica');
SET @r_reparto   = (SELECT id_rol FROM rol WHERE nombre = 'Repartidor');
SET @r_punto     = (SELECT id_rol FROM rol WHERE nombre = 'PuntoRecogida');
SET @r_cliente   = (SELECT id_rol FROM rol WHERE nombre = 'Cliente');
SET @r_ventas    = (SELECT id_rol FROM rol WHERE nombre = 'Ventas');
SET @r_compras   = (SELECT id_rol FROM rol WHERE nombre = 'Compras');
SET @r_conta     = (SELECT id_rol FROM rol WHERE nombre IN ('Contabilidad', 'Contable') ORDER BY id_rol LIMIT 1);

-- Los que usa la aplicación (el esquema solo trae los del correo y los contenidos)
INSERT IGNORE INTO permiso (codigo, modulo, descripcion) VALUES
    ('panel',          'administracion', 'Panel del día y buscador general'),
    ('correo',         'correo',         'Usar el correo de la empresa'),
    ('solicitudes',    'administracion', 'Bandeja de peticiones'),
    ('alertas',        'administracion', 'Alertas'),
    ('pedidos',        'ventas',         'Pedidos'),
    ('clientes',       'ventas',         'Fichas de clientes y formas de pago especiales'),
    ('empresas',       'ventas',         'Fichas de empresas'),
    ('reclamaciones',  'ventas',         'Reclamaciones'),
    ('productos',      'compras',        'Productos y categorías'),
    ('proveedores',    'compras',        'Proveedores'),
    ('albaranes',      'contabilidad',   'Albaranes'),
    ('facturas',       'contabilidad',   'Facturas'),
    ('pagos',          'contabilidad',   'Pagos, enlaces de pago y reembolsos'),
    ('informes',       'contabilidad',   'Informes de pedidos y ventas'),
    ('paquetes',       'logistica',      'Paquetes y seguimiento'),
    ('rutas',          'logistica',      'Rutas, mapa y simulador'),
    ('vehiculos',      'logistica',      'Vehículos'),
    ('repartidores',   'logistica',      'Disponibilidad de los repartidores'),
    ('puntos',         'logistica',      'Puntos colaboradores y solicitudes de alta'),
    ('reparto',        'reparto',        'Ruta del día del repartidor'),
    ('documentos',     'administracion', 'Archivo de documentos'),
    ('caja_negra',     'administracion', 'Caja negra (solo lectura)'),
    ('empleados',      'administracion', 'Trabajadores y permisos'),
    ('ajustes',        'administracion', 'Ajustes generales y tarifas');

-- Plantillas por rol (el administrador las copia a cada trabajador). Lo que ya había se queda como estaba.
INSERT IGNORE INTO rol_permiso (id_rol, id_permiso, nivel) SELECT @r_admin, id_permiso, 'total' FROM permiso;
INSERT IGNORE INTO rol_permiso (id_rol, id_permiso, nivel) SELECT @r_ceo, id_permiso, 'leer' FROM permiso;
INSERT IGNORE INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT @r_ventas, id_permiso, 'editar' FROM permiso
WHERE codigo IN ('panel', 'correo', 'correo_externo', 'pedidos', 'clientes', 'empresas', 'reclamaciones', 'documentos');
INSERT IGNORE INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT @r_compras, id_permiso, 'editar' FROM permiso
WHERE codigo IN ('panel', 'correo', 'correo_externo', 'productos', 'proveedores', 'documentos');
INSERT IGNORE INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT @r_conta, id_permiso, CASE WHEN codigo IN ('albaranes', 'facturas', 'pagos', 'informes') THEN 'total'
                                  WHEN codigo = 'documentos' THEN 'editar' ELSE 'leer' END
FROM permiso
WHERE codigo IN ('panel', 'correo', 'pedidos', 'clientes', 'productos', 'proveedores',
                 'albaranes', 'facturas', 'pagos', 'informes', 'documentos');
INSERT IGNORE INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT @r_jefelog, id_permiso, 'total' FROM permiso
WHERE codigo IN ('panel', 'correo', 'paquetes', 'rutas', 'vehiculos', 'repartidores', 'puntos', 'solicitudes', 'documentos');
INSERT IGNORE INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT @r_logistica, id_permiso, 'editar' FROM permiso
WHERE codigo IN ('panel', 'correo', 'paquetes', 'rutas', 'vehiculos', 'repartidores', 'puntos', 'documentos');
INSERT IGNORE INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT @r_reparto, id_permiso, 'editar' FROM permiso WHERE codigo IN ('reparto');

-- El administrador ve y hace todo
INSERT INTO usuario_permiso (id_usuario, id_permiso, nivel, asignado_por)
SELECT @admin, id_permiso, 'total', @admin FROM permiso
ON DUPLICATE KEY UPDATE nivel = 'total';

-- ---------------------------------------------------------------------
-- 2 · Ajustes que usa la aplicación y no trae el esquema
-- ---------------------------------------------------------------------

INSERT IGNORE INTO configuracion (clave, valor, descripcion, modificado_por) VALUES
    ('email_contacto',          'amason.empresa@gmail.com', 'Correo de contacto que se muestra en la web', @admin),
    ('telefono_contacto',       '910 000 000', 'Teléfono de contacto que se muestra en la web', @admin),
    ('direccion_empresa',       'Calle de la Logística 12, Polígono Los Olivos, 28906 Getafe', 'Dirección del almacén y la oficina', @admin),
    ('simulador_activo',        'false', 'Si el simulador de furgonetas está en marcha', @admin),
    ('simulador_intervalo_seg', '5',     'Segundos entre dos posiciones simuladas', @admin),
    ('simulador_velocidad_kmh', '30',    'Velocidad de las furgonetas simuladas, en km/h', @admin),
    ('simulador_aceleracion',   '10',    'Cuántas veces más rápido que la realidad va el simulador', @admin),
    ('desvio_max_km',           '2',     'Km que se puede alejar una furgoneta de su ruta antes de avisar a logística', @admin),
    ('velocidad_media_kmh',     '25',    'Velocidad media en ciudad para calcular la hora estimada de entrega', @admin),
    ('minutos_por_parada',      '5',     'Minutos que se calculan por cada entrega para la hora estimada', @admin);

-- ---------------------------------------------------------------------
-- 3 · Cuentas de prueba: una por departamento y una sin permisos
-- ---------------------------------------------------------------------

CREATE TEMPORARY TABLE t_trabajador (
    usuario VARCHAR(50), email VARCHAR(150), nombre VARCHAR(100), apellidos VARCHAR(150), dni VARCHAR(9),
    telefono VARCHAR(20), id_rol INT, id_departamento INT, puesto VARCHAR(100), con_permisos BOOLEAN
);
INSERT INTO t_trabajador VALUES
    ('direccion.prueba',      'direccion.prueba@amason.com',      'Dirección',      'Prueba', '51000001P', '910100001', @r_ceo,     @d_direccion, 'Dirección (cuenta de prueba)',      TRUE),
    ('administracion.prueba', 'administracion.prueba@amason.com', 'Administración', 'Prueba', '51000002D', '910100002', @r_admin,   @d_admin,     'Administración (cuenta de prueba)', TRUE),
    ('logistica.prueba',      'logistica.prueba@amason.com',      'Logística',      'Prueba', '51000003X', '910100003', @r_jefelog, @d_logistica, 'Jefatura de logística (prueba)',    TRUE),
    ('reparto.prueba',        'reparto.prueba@amason.com',        'Reparto',        'Prueba', '51000004B', '610100004', @r_reparto, @d_reparto,   'Repartidor (cuenta de prueba)',     TRUE),
    ('compras.prueba',        'compras.prueba@amason.com',        'Compras',        'Prueba', '51000005N', '910100005', @r_compras, @d_compras,   'Compras (cuenta de prueba)',        TRUE),
    ('contabilidad.prueba',   'contabilidad.prueba@amason.com',   'Contabilidad',   'Prueba', '51000006J', '910100006', @r_conta,   @d_conta,     'Contabilidad (cuenta de prueba)',   TRUE),
    ('ventas.prueba',         'ventas.prueba@amason.com',         'Ventas',         'Prueba', '51000007Z', '910100007', @r_ventas,  @d_ventas,    'Ventas (cuenta de prueba)',         TRUE),
    ('sinpermisos.prueba',    'sinpermisos.prueba@amason.com',    'Sin permisos',   'Prueba', '51000008S', '910100008', @r_ventas,  @d_ventas,    'Recién llegado (sin permisos)',     FALSE);

INSERT INTO usuario (nombre_usuario, email, tipo_email, password_hash, nombre, apellidos, dni, telefono, id_rol, activo, validado, fecha_aceptacion_privacidad)
SELECT t.usuario, t.email, 'corporativo', @hash, t.nombre, t.apellidos, t.dni, t.telefono, t.id_rol, TRUE, TRUE, NOW()
FROM t_trabajador t
WHERE NOT EXISTS (SELECT 1 FROM usuario u WHERE u.email = t.email);

INSERT INTO empleado (id_usuario, id_departamento, puesto, id_responsable, fecha_contratacion, disponibilidad)
SELECT u.id_usuario, t.id_departamento, t.puesto, @admin, CURDATE(), IF(t.id_rol = @r_reparto, 'disponible', NULL)
FROM t_trabajador t JOIN usuario u ON u.email = t.email
WHERE NOT EXISTS (SELECT 1 FROM empleado e WHERE e.id_usuario = u.id_usuario);

-- El trigger les obliga a cambiar la contraseña provisional: en las cuentas de prueba ya está cambiada
UPDATE usuario u JOIN t_trabajador t ON t.email = u.email SET u.debe_cambiar_password = FALSE;

-- Cada uno con la plantilla de su rol (el de sin permisos, ninguno: solo ve el aviso)
INSERT IGNORE INTO usuario_permiso (id_usuario, id_permiso, nivel, asignado_por)
SELECT u.id_usuario, rp.id_permiso, rp.nivel, @admin
FROM t_trabajador t JOIN usuario u ON u.email = t.email JOIN rol_permiso rp ON rp.id_rol = t.id_rol
WHERE t.con_permisos;
-- Dirección y administración, con todo
INSERT INTO usuario_permiso (id_usuario, id_permiso, nivel, asignado_por)
SELECT u.id_usuario, p.id_permiso, 'total', @admin
FROM usuario u CROSS JOIN permiso p
WHERE u.email IN ('direccion.prueba@amason.com', 'administracion.prueba@amason.com')
ON DUPLICATE KEY UPDATE nivel = 'total';

DROP TEMPORARY TABLE t_trabajador;

-- Cliente particular, empresa colaboradora y punto de recogida (correos personales de ejemplo)
INSERT INTO usuario (nombre_usuario, email, tipo_email, password_hash, nombre, apellidos, dni, telefono, id_rol, activo, validado, fecha_aceptacion_privacidad)
SELECT NULL, x.email, 'personal', @hash, x.nombre, x.apellidos, x.dni, x.telefono, x.id_rol, TRUE, TRUE, NOW()
FROM (SELECT 'cliente.prueba@example.com' AS email, 'Cliente' AS nombre, 'Prueba Ruiz' AS apellidos, '51000009Q' AS dni, '600200009' AS telefono, @r_cliente AS id_rol
      UNION ALL SELECT 'empresa.prueba@example.com', 'Envíos Prueba SL', NULL, NULL, '910200010', @r_cliente
      UNION ALL SELECT 'punto.prueba@example.com',   'Librería Prueba',  NULL, NULL, '910200011', @r_punto) x
WHERE NOT EXISTS (SELECT 1 FROM usuario u WHERE u.email = x.email);

SET @u_cliente = (SELECT id_usuario FROM usuario WHERE email = 'cliente.prueba@example.com');
SET @u_empresa = (SELECT id_usuario FROM usuario WHERE email = 'empresa.prueba@example.com');
SET @u_punto   = (SELECT id_usuario FROM usuario WHERE email = 'punto.prueba@example.com');

INSERT INTO cliente (id_usuario, tipo, nombre, nif_cif, email, telefono, direccion, ciudad, codigo_postal, modalidad_pago, dia_cobro, especial, activo)
SELECT * FROM (
    SELECT @u_cliente AS id_usuario, 'particular' AS tipo, 'Cliente Prueba Ruiz' AS nombre, '51000009Q' AS nif, 'cliente.prueba@example.com' AS email,
           '600200009' AS tel, 'Calle de Alcalá 120' AS dir, 'Madrid' AS ciudad, '28009' AS cp, 'inmediato' AS modalidad, NULL AS dia, TRUE AS especial, TRUE AS activo
    UNION ALL
    SELECT @u_empresa, 'empresa', 'Envíos Prueba SL', 'B51000013', 'empresa.prueba@example.com',
           '910200010', 'Calle de Bravo Murillo 150', 'Madrid', '28020', 'acumulado', 5, FALSE, TRUE) x
WHERE NOT EXISTS (SELECT 1 FROM cliente c WHERE c.nif_cif = x.nif);

SET @c_cliente = (SELECT id_cliente FROM cliente WHERE nif_cif = '51000009Q');
SET @c_empresa = (SELECT id_cliente FROM cliente WHERE nif_cif = 'B51000013');

INSERT INTO direccion (id_cliente, direccion, ciudad, codigo_postal, provincia, principal)
SELECT @c_cliente, 'Calle de Alcalá 120', 'Madrid', '28009', 'Madrid', TRUE FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM direccion WHERE id_cliente = @c_cliente);

-- El cliente de prueba puede pagar a plazos y en una fecha indicada
INSERT IGNORE INTO cliente_forma_pago (id_cliente, forma_pago, autorizado_por, fecha_autorizacion) VALUES
    (@c_cliente, 'plazos', @admin, NOW()),
    (@c_cliente, 'fecha_indicada', @admin, NOW());

INSERT INTO empresa (nombre, cif, tipo, email_contacto, telefono, activa, id_cliente)
SELECT 'Envíos Prueba SL', 'B51000013', 'colaboradora', 'empresa.prueba@example.com', '910200010', TRUE, @c_empresa FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM empresa WHERE cif = 'B51000013');
SET @e_empresa = (SELECT id_empresa FROM empresa WHERE cif = 'B51000013');

INSERT INTO punto_colaborador (id_usuario, nombre_comercial, cif, direccion, ciudad, codigo_postal, latitud, longitud, telefono, horario,
                               propio, porcentaje_comision, activo, estado, fecha_aprobacion, aprobado_por)
SELECT @u_punto, 'Librería Prueba', 'B51000021', 'Calle de Fuencarral 45', 'Madrid', '28004', 40.423900, -3.701300, '910200011',
       'L-S 10:00-20:00', FALSE, 10, TRUE, 'aprobada', NOW(), @admin FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM punto_colaborador WHERE id_usuario = @u_punto);

-- ---------------------------------------------------------------------
-- 4 · Productos de la tienda (de amaSón)
-- ---------------------------------------------------------------------

SET @propia = (SELECT id_empresa FROM empresa WHERE tipo = 'propia' ORDER BY id_empresa LIMIT 1);
SET @c_elec    = (SELECT id_categoria FROM categoria WHERE nombre = 'Electrónica');
SET @c_hogar   = (SELECT id_categoria FROM categoria WHERE nombre = 'Hogar');
SET @c_papel   = (SELECT id_categoria FROM categoria WHERE nombre = 'Papelería');
SET @c_deporte = (SELECT id_categoria FROM categoria WHERE nombre = 'Deporte');
SET @c_moda    = (SELECT id_categoria FROM categoria WHERE nombre = 'Moda');
SET @p_electro = (SELECT id_proveedor FROM proveedor WHERE nombre LIKE 'ElectroSuministros%' ORDER BY id_proveedor LIMIT 1);
SET @p_papel   = (SELECT id_proveedor FROM proveedor WHERE nombre LIKE 'Papelería Mayorista%' ORDER BY id_proveedor LIMIT 1);
SET @p_iberia  = (SELECT id_proveedor FROM proveedor WHERE nombre LIKE 'Distribuciones Iberia%' ORDER BY id_proveedor LIMIT 1);
-- Si algún proveedor no existe, el primero que haya
SET @p_otro    = (SELECT MIN(id_proveedor) FROM proveedor);

INSERT IGNORE INTO producto (id_empresa, sku, nombre, descripcion, id_categoria, precio, iva_porcentaje, stock, stock_minimo,
                             peso_kg, alto_cm, ancho_cm, largo_cm, fragil, activo, id_proveedor) VALUES
    (@propia, 'AMS-ALT-009', 'Altavoz portátil resistente al agua', 'Bluetooth 5.3, 12 horas de batería y resistente a salpicaduras.', @c_elec, 39.90, 21, 40, 5, 0.60, 8, 8, 18, FALSE, TRUE, COALESCE(@p_electro, @p_otro)),
    (@propia, 'AMS-RAT-010', 'Ratón inalámbrico ergonómico', 'Silencioso, con receptor USB y pila incluida.', @c_elec, 18.50, 21, 60, 10, 0.15, 4, 7, 11, FALSE, TRUE, COALESCE(@p_electro, @p_otro)),
    (@propia, 'AMS-TEC-011', 'Teclado mecánico compacto', 'Distribución española, interruptores marrones y retroiluminación blanca.', @c_elec, 54.00, 21, 25, 5, 0.90, 4, 13, 36, FALSE, TRUE, COALESCE(@p_electro, @p_otro)),
    (@propia, 'AMS-POW-012', 'Batería externa 10.000 mAh', 'Dos salidas USB y carga rápida de 20 W. Quedan pocas: salta el aviso de stock.', @c_elec, 22.90, 21, 3, 10, 0.25, 2, 7, 14, FALSE, TRUE, COALESCE(@p_electro, @p_otro)),
    (@propia, 'AMS-SAR-013', 'Sartén antiadherente 28 cm', 'Apta para inducción y sin PFOA.', @c_hogar, 27.50, 21, 30, 5, 1.20, 6, 29, 50, FALSE, TRUE, COALESCE(@p_iberia, @p_otro)),
    (@propia, 'AMS-TOA-014', 'Juego de toallas de algodón', 'Tres toallas de 500 g/m² en verde bosque.', @c_hogar, 24.00, 21, 35, 5, 1.50, 10, 30, 40, FALSE, TRUE, COALESCE(@p_iberia, @p_otro)),
    (@propia, 'AMS-VEL-015', 'Vela aromática de soja', 'Tarro de cristal, 40 horas. Frágil.', @c_hogar, 9.95, 21, 80, 10, 0.40, 10, 8, 8, TRUE, TRUE, COALESCE(@p_iberia, @p_otro)),
    (@propia, 'AMS-AGE-016', 'Agenda 2027 semana vista', 'Tapa dura, 15 x 21 cm.', @c_papel, 12.90, 21, 120, 20, 0.50, 2, 15, 21, FALSE, TRUE, COALESCE(@p_papel, @p_otro)),
    (@propia, 'AMS-BOL-017', 'Pack 10 bolígrafos de gel', 'Tinta negra, azul y de colores.', @c_papel, 6.95, 21, 200, 30, 0.12, 2, 8, 16, FALSE, TRUE, COALESCE(@p_papel, @p_otro)),
    (@propia, 'AMS-REC-018', 'Libro de recetas de temporada', 'Cien recetas con productos de mercado. IVA reducido del 4 %.', @c_papel, 18.00, 4, 25, 5, 0.70, 3, 19, 25, FALSE, TRUE, COALESCE(@p_papel, @p_otro)),
    (@propia, 'AMS-YOG-019', 'Esterilla de yoga 6 mm', 'Antideslizante, con correa de transporte.', @c_deporte, 21.00, 21, 45, 5, 1.10, 12, 12, 62, FALSE, TRUE, COALESCE(@p_iberia, @p_otro)),
    (@propia, 'AMS-MAN-020', 'Mancuernas de 2 kg (par)', 'Recubiertas de neopreno.', @c_deporte, 19.90, 21, 30, 5, 4.00, 10, 10, 20, FALSE, TRUE, COALESCE(@p_iberia, @p_otro)),
    (@propia, 'AMS-CAM-021', 'Camiseta técnica de running', 'Tejido transpirable, tallas de la S a la XL.', @c_moda, 15.00, 21, 70, 10, 0.20, 2, 25, 30, FALSE, TRUE, COALESCE(@p_iberia, @p_otro)),
    (@propia, 'AMS-GOR-022', 'Gorra de algodón amaSón', 'Ajustable, verde bosque con el logo en lima.', @c_moda, 11.50, 21, 50, 10, 0.10, 12, 18, 25, FALSE, TRUE, COALESCE(@p_iberia, @p_otro));

SET @pr_altavoz   = (SELECT id_producto FROM producto WHERE id_empresa = @propia AND sku = 'AMS-ALT-009');
SET @pr_boligrafo = (SELECT id_producto FROM producto WHERE id_empresa = @propia AND sku = 'AMS-BOL-017');
SET @pr_sarten    = (SELECT id_producto FROM producto WHERE id_empresa = @propia AND sku = 'AMS-SAR-013');
SET @pr_vela      = (SELECT id_producto FROM producto WHERE id_empresa = @propia AND sku = 'AMS-VEL-015');

-- ---------------------------------------------------------------------
-- 5 · Pedidos del cliente de prueba
--   A: pendiente de revisar (para confirmarlo, hacer el albarán y repartirlo)
--   B: ya entregado y con albarán, sin factura (para facturarlo y descargar el PDF)
-- Importes: base = subtotal + envío; impuestos = 21 % de la base
-- ---------------------------------------------------------------------

SET @envio    = (SELECT CAST(valor AS DECIMAL(10,2)) FROM configuracion WHERE clave = 'coste_envio_domicilio');
SET @u_ventas = (SELECT id_usuario FROM usuario WHERE email = 'ventas.prueba@amason.com');

SET @sub_a = 39.90 * 1 + 6.95 * 2;
INSERT INTO pedido (id_cliente, tipo, fecha, canal, estado, forma_pago, subtotal, coste_envio, impuestos, total)
SELECT @c_cliente, 'compra', NOW() - INTERVAL 2 HOUR, 'web', 'pendiente', 'efectivo',
       @sub_a, @envio, ROUND((@sub_a + @envio) * 0.21, 2), @sub_a + @envio + ROUND((@sub_a + @envio) * 0.21, 2) FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM pedido WHERE id_cliente = @c_cliente AND estado = 'pendiente');
SET @pedido_a = (SELECT MAX(id_pedido) FROM pedido WHERE id_cliente = @c_cliente AND estado = 'pendiente');
INSERT IGNORE INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario) VALUES
    (@pedido_a, @pr_altavoz, 1, 39.90),
    (@pedido_a, @pr_boligrafo, 2, 6.95);

SET @sub_b = 27.50 * 1 + 9.95 * 3;
INSERT INTO pedido (id_cliente, tipo, fecha, canal, estado, forma_pago, subtotal, coste_envio, impuestos, total, registrado_por, revisado_por)
SELECT @c_cliente, 'compra', NOW() - INTERVAL 5 DAY, 'telefono', 'entregado', 'efectivo',
       @sub_b, @envio, ROUND((@sub_b + @envio) * 0.21, 2), @sub_b + @envio + ROUND((@sub_b + @envio) * 0.21, 2), @u_ventas, @u_ventas FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM pedido WHERE id_cliente = @c_cliente AND estado = 'entregado');
SET @pedido_b = (SELECT MAX(id_pedido) FROM pedido WHERE id_cliente = @c_cliente AND estado = 'entregado');
INSERT IGNORE INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario) VALUES
    (@pedido_b, @pr_sarten, 1, 27.50),
    (@pedido_b, @pr_vela, 3, 9.95);

SET @ultimo_alb = (SELECT COALESCE(MAX(CAST(SUBSTRING(numero, 10) AS UNSIGNED)), 0) FROM albaran WHERE numero LIKE CONCAT('ALB-', YEAR(CURDATE()), '-%'));
INSERT INTO albaran (numero, id_pedido, fecha, observaciones)
SELECT CONCAT('ALB-', YEAR(CURDATE()), '-', LPAD(CAST(@ultimo_alb + 1 AS UNSIGNED), 4, '0')), @pedido_b, CURDATE() - INTERVAL 4 DAY, 'Entregado en mano. Pendiente de facturar.' FROM DUAL
WHERE NOT EXISTS (SELECT 1 FROM albaran WHERE id_pedido = @pedido_b);
SET @albaran_b = (SELECT id_albaran FROM albaran WHERE id_pedido = @pedido_b);
-- Sin IGNORE: el trigger no deja servir dos veces lo mismo, así que solo si el albarán está vacío
INSERT INTO linea_albaran (id_albaran, id_producto, cantidad)
SELECT @albaran_b, x.p, x.n FROM (SELECT @pr_sarten AS p, 1 AS n UNION ALL SELECT @pr_vela, 3) x
WHERE NOT EXISTS (SELECT 1 FROM linea_albaran WHERE id_albaran = @albaran_b);

-- ---------------------------------------------------------------------
-- 6 · Paquetes de la empresa de prueba, sin ruta (para "Proponer rutas")
-- ---------------------------------------------------------------------

SET @tarifa_m = (SELECT id_tarifa FROM tarifa WHERE tipo_envio = 'paquete' AND tamano = 'M' AND activa ORDER BY id_tarifa LIMIT 1);
SET @tarifa_s = (SELECT id_tarifa FROM tarifa WHERE tipo_envio = 'paquete' AND tamano = 'S' AND activa ORDER BY id_tarifa LIMIT 1);

INSERT IGNORE INTO paquete (numero_seguimiento, codigo_recogida, id_empresa, id_cliente, id_tarifa, tipo_entrega, id_punto,
                            nombre_destinatario, dni_destinatario, direccion_destino, cp_destino, telefono_destino, peso_kg, fecha_estimada) VALUES
    ('AMS2026900001', '4821', @e_empresa, @c_empresa, @tarifa_m, 'domicilio', NULL, 'Ana López Prieto', '51000010V',
     'Paseo de la Castellana 200, Madrid', '28046', '600300001', 3.20, NOW() + INTERVAL 2 DAY),
    ('AMS2026900002', '1937', @e_empresa, @c_empresa, @tarifa_s, 'domicilio', NULL, 'Jorge Sanz Vidal', '51000011H',
     'Calle de Atocha 70, Madrid', '28012', '600300002', 1.40, NOW() + INTERVAL 2 DAY),
    ('AMS2026900003', '7350', @e_empresa, @c_empresa, @tarifa_s, 'punto_recogida', @u_punto, 'Marta Gil Romero', '51000012L',
     'Calle de Fuencarral 45, Madrid', '28004', '600300003', 0.90, NOW() + INTERVAL 3 DAY);

-- ---------------------------------------------------------------------
-- 7 · Solicitudes a la oficina (bandeja de solicitudes)
-- ---------------------------------------------------------------------

SET @u_reparto = (SELECT id_usuario FROM usuario WHERE email = 'reparto.prueba@amason.com');
INSERT INTO solicitud (id_usuario, etiqueta, asunto, mensaje, fecha)
SELECT x.u, x.etiqueta, x.asunto, x.mensaje, NOW() - INTERVAL x.horas HOUR
FROM (SELECT @u_reparto AS u, 'incidencia' AS etiqueta, 'Furgoneta sin cargador de móvil' AS asunto,
             'La furgoneta que me toca no tiene cargador y el móvil no aguanta toda la ruta.' AS mensaje, 3 AS horas
      UNION ALL SELECT @u_empresa, 'presupuesto', 'Presupuesto para enero',
             'Queremos enviar unos 200 paquetes medianos al mes a partir de enero. ¿Qué precio nos podéis hacer?', 20
      UNION ALL SELECT @u_punto, 'cambio_datos', 'Nuevo horario de Navidad',
             'Del 24 al 31 de diciembre abrimos solo por la mañana, de 10:00 a 14:00.', 30) x
WHERE NOT EXISTS (SELECT 1 FROM solicitud s WHERE s.id_usuario = x.u AND s.asunto = x.asunto);
