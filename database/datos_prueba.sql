-- =====================================================================
-- amaSón · Datos de prueba (coherentes entre sí)
-- Contraseña de la aplicación de todos los usuarios de prueba: ver README.md
-- Las contraseñas de aplicación de Gmail son ficticias. Las de aquí son bytes de relleno:
-- la API las vuelve a cifrar con su propia clave (ver README, "Cuentas de correo de prueba").
-- Fecha de referencia de los datos: 11/12/2026
-- =====================================================================

USE amason;
SET NAMES utf8mb4;

SET @hash = 'AQAAAAIAAYagAAAAEPN+LVzlU9Qt+pCeDeekQzaftWV0RDegX2PSYnqScNeoPHWK233PyzVobpy6gh7Ptw==';

-- ---------------------------------------------------------------------
-- 1 · Departamentos, roles y permisos
-- ---------------------------------------------------------------------

INSERT INTO departamento (id_departamento, nombre, descripcion, alias_correo) VALUES
    (1, 'Dirección',      'Dirección general',                         NULL),
    (2, 'Administración', 'Gestión general de la empresa',             'administracion'),
    (3, 'Ventas',         'Pedidos, clientes y reclamaciones',         'ventas'),
    (4, 'Compras',        'Productos y proveedores',                   'compras'),
    (5, 'Contabilidad',   'Albaranes, facturas y pagos',               'contabilidad'),
    (6, 'Logística',      'Rutas, vehículos y puntos de recogida',     'logistica'),
    (7, 'Reparto',        'Repartidores',                              NULL);

INSERT INTO rol (id_rol, nombre, descripcion, id_departamento, es_de_sistema) VALUES
    (1,  'direccion',         'Director general',                 1,    TRUE),
    (2,  'administrador',     'Jefe de administración',           2,    TRUE),
    (3,  'ventas',            'Personal de ventas',               3,    TRUE),
    (4,  'compras',           'Personal de compras',              4,    TRUE),
    (5,  'contable',          'Personal de contabilidad',         5,    TRUE),
    (6,  'logistica',         'Jefe de logística',                6,    TRUE),
    (7,  'repartidor',        'Repartidor',                       7,    TRUE),
    (8,  'cliente',           'Cliente particular',               NULL, TRUE),
    (9,  'empresa',           'Empresa colaboradora',             NULL, TRUE),
    (10, 'punto_colaborador', 'Punto de recogida colaborador',    NULL, TRUE);

-- El esquema ya trae correo_externo y lista_confianza
INSERT INTO permiso (codigo, modulo, descripcion) VALUES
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

-- Plantillas por rol (el administrador las copia a mano a cada usuario)
INSERT INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT 2, id_permiso, 'total' FROM permiso;                       -- administrador: todo
INSERT INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT 1, id_permiso, 'leer' FROM permiso;                        -- dirección: consultar todo
INSERT INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT 3, id_permiso, 'editar' FROM permiso
WHERE codigo IN ('panel', 'correo', 'correo_externo', 'pedidos', 'clientes', 'empresas', 'reclamaciones');
INSERT INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT 4, id_permiso, 'editar' FROM permiso
WHERE codigo IN ('panel', 'correo', 'correo_externo', 'productos', 'proveedores');
INSERT INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT 5, id_permiso, CASE WHEN codigo IN ('albaranes', 'facturas', 'pagos', 'informes') THEN 'total' ELSE 'leer' END
FROM permiso
WHERE codigo IN ('panel', 'correo', 'pedidos', 'clientes', 'productos', 'proveedores',
                 'albaranes', 'facturas', 'pagos', 'informes');
INSERT INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT 6, id_permiso, 'total' FROM permiso
WHERE codigo IN ('panel', 'correo', 'paquetes', 'rutas', 'vehiculos', 'repartidores', 'puntos', 'solicitudes');
INSERT INTO rol_permiso (id_rol, id_permiso, nivel)
SELECT 7, id_permiso, 'editar' FROM permiso WHERE codigo IN ('reparto');

-- ---------------------------------------------------------------------
-- 2 · Usuarios
-- ---------------------------------------------------------------------

INSERT INTO usuario (id_usuario, nombre_usuario, email, tipo_email, password_hash, nombre, apellidos, dni, telefono, id_rol, activo, validado, fecha_alta) VALUES
    -- Trabajadores
    (1,  'direccion',     'amason.empresa@gmail.com',  'corporativo', @hash, 'Rosa',    'Navarro Prieto',  '11111111H', '910000001', 1,  TRUE,  TRUE,  '2026-01-07 09:00:00'),
    (2,  'laura',         'laura.amason@gmail.com',    'corporativo', @hash, 'Laura',   'Molina Castro',   '22222222J', '910000002', 2,  TRUE,  TRUE,  '2026-01-07 09:30:00'),
    (3,  'carlos',        'carlos.amason@gmail.com',   'corporativo', @hash, 'Carlos',  'Vidal Ortiz',     '33333333P', '910000003', 3,  TRUE,  TRUE,  '2026-01-12 09:00:00'),
    (4,  'marta',         'marta.amason@gmail.com',    'corporativo', @hash, 'Marta',   'Iglesias Rubio',  '44444444A', '910000004', 4,  TRUE,  TRUE,  '2026-01-12 09:15:00'),
    (5,  'javier',        'javier.amason@gmail.com',   'corporativo', @hash, 'Javier',  'Santos León',     '55555555K', '910000005', 5,  TRUE,  TRUE,  '2026-01-12 09:30:00'),
    (6,  'elena',         'elena.amason@gmail.com',    'corporativo', @hash, 'Elena',   'Cano Herrero',    '66666666Q', '910000006', 6,  TRUE,  TRUE,  '2026-01-12 10:00:00'),
    (7,  'pedro.reparto', NULL,                        NULL,          @hash, 'Pedro',   'Marín Gallego',   '77777777B', '600000007', 7,  TRUE,  TRUE,  '2026-02-02 08:00:00'),
    (8,  'luis.reparto',  NULL,                        NULL,          @hash, 'Luis',    'Pascual Moreno',  '88888888Y', '600000008', 7,  TRUE,  TRUE,  '2026-02-02 08:00:00'),
    (9,  'ana.reparto',   NULL,                        NULL,          @hash, 'Ana',     'Crespo Vega',     '99999999R', '600000009', 7,  TRUE,  TRUE,  '2026-03-02 08:00:00'),
    (10, 'sergio',        'sergio.amason@gmail.com',   'corporativo', @hash, 'Sergio',  'Lorenzo Pardo',   '10101010P', '910000010', 3,  TRUE,  TRUE,  '2026-12-09 09:00:00'),
    -- Clientes particulares
    (11, NULL, 'lucia.fernandez@gmail.com',  'personal', @hash, 'Lucía',  'Fernández Gil',  '12345678Z', '600111222', 8,  TRUE, TRUE,  '2026-03-15 18:20:00'),
    (12, NULL, 'david.romero@hotmail.com',   'personal', @hash, 'David',  'Romero Sáez',    '23456789D', '600333444', 8,  TRUE, TRUE,  '2026-05-04 11:05:00'),
    (13, NULL, 'sofia.martin@yahoo.es',      'personal', @hash, 'Sofía',  'Martín Reyes',   '34567890V', '600555666', 8,  TRUE, TRUE,  '2026-06-20 20:45:00'),
    -- Empresas colaboradoras
    (14, NULL, 'pedidos@modasur.es',         'personal', @hash, 'Moda Sur',     NULL, NULL, '912345001', 9, TRUE, TRUE, '2026-02-10 10:00:00'),
    (15, NULL, 'envios@librosnorte.es',      'personal', @hash, 'Libros Norte', NULL, NULL, '912345002', 9, TRUE, TRUE, '2026-04-01 10:00:00'),
    -- Puntos colaboradores
    (16, NULL, 'kiosco.sol@gmail.com',       'personal', @hash, 'Kiosco Sol',       NULL, NULL, '913000016', 10, TRUE, TRUE,  '2026-02-15 12:00:00'),
    (17, NULL, 'estanco.plaza@gmail.com',    'personal', @hash, 'Estanco La Plaza', NULL, NULL, '913000017', 10, TRUE, TRUE,  '2026-02-20 12:00:00'),
    (18, NULL, 'papeleria.rio@gmail.com',    'personal', @hash, 'Papelería Río',    NULL, NULL, '913000018', 10, TRUE, TRUE,  '2026-11-28 12:00:00'),
    (19, NULL, 'bazar.luna@gmail.com',       'personal', @hash, 'Bazar Luna',       NULL, NULL, '913000019', 10, TRUE, FALSE, '2026-12-08 17:00:00'),
    (20, NULL, 'tienda.mar@gmail.com',       'personal', @hash, 'Tienda Mar',       NULL, NULL, '913000020', 10, TRUE, FALSE, '2026-11-20 16:00:00');

INSERT INTO empleado (id_usuario, id_departamento, puesto, id_responsable, fecha_contratacion, disponibilidad) VALUES
    (1,  1, 'Directora general',          NULL, '2026-01-07', NULL),
    (2,  2, 'Jefa de administración',     1,    '2026-01-07', NULL),
    (3,  3, 'Comercial',                  2,    '2026-01-12', NULL),
    (4,  4, 'Responsable de compras',     2,    '2026-01-12', NULL),
    (5,  5, 'Contable',                   2,    '2026-01-12', NULL),
    (6,  6, 'Jefa de logística',          1,    '2026-01-12', NULL),
    (7,  7, 'Repartidor',                 6,    '2026-02-02', 'disponible'),
    (8,  7, 'Repartidor',                 6,    '2026-02-02', 'disponible'),
    (9,  7, 'Repartidora',                6,    '2026-03-02', 'vacaciones'),
    (10, 3, 'Comercial (recién llegado)', 2,    '2026-12-09', NULL);

-- Permisos reales. Sergio (10) todavía no tiene ninguno: solo ve el aviso.
INSERT INTO usuario_permiso (id_usuario, id_permiso, nivel, asignado_por, fecha_asignacion)
SELECT 1, id_permiso, 'total', 1, '2026-01-07 09:00:00' FROM permiso;
INSERT INTO usuario_permiso (id_usuario, id_permiso, nivel, asignado_por, fecha_asignacion)
SELECT 2, id_permiso, 'total', 1, '2026-01-07 09:30:00' FROM permiso;
INSERT INTO usuario_permiso (id_usuario, id_permiso, nivel, asignado_por, fecha_asignacion)
SELECT 3, rp.id_permiso, rp.nivel, 2, '2026-01-12 09:00:00' FROM rol_permiso rp WHERE rp.id_rol = 3;
INSERT INTO usuario_permiso (id_usuario, id_permiso, nivel, asignado_por, fecha_asignacion)
SELECT 4, rp.id_permiso, rp.nivel, 2, '2026-01-12 09:15:00' FROM rol_permiso rp WHERE rp.id_rol = 4;
INSERT INTO usuario_permiso (id_usuario, id_permiso, nivel, asignado_por, fecha_asignacion)
SELECT 5, rp.id_permiso, rp.nivel, 2, '2026-01-12 09:30:00' FROM rol_permiso rp WHERE rp.id_rol = 5;
INSERT INTO usuario_permiso (id_usuario, id_permiso, nivel, asignado_por, fecha_asignacion)
SELECT 6, rp.id_permiso, rp.nivel, 2, '2026-01-12 10:00:00' FROM rol_permiso rp WHERE rp.id_rol = 6;
INSERT INTO usuario_permiso (id_usuario, id_permiso, nivel, asignado_por, fecha_asignacion)
SELECT u.id_usuario, rp.id_permiso, rp.nivel, 2, '2026-02-02 08:00:00'
FROM rol_permiso rp CROSS JOIN (SELECT 7 AS id_usuario UNION SELECT 8 UNION SELECT 9) u WHERE rp.id_rol = 7;

-- Puntos colaboradores (Madrid)
INSERT INTO punto_colaborador (id_usuario, nombre_comercial, cif, direccion, ciudad, codigo_postal, latitud, longitud, telefono, horario, propio, porcentaje_comision, activo, estado, fecha_solicitud, fecha_aprobacion, aprobado_por) VALUES
    (16, 'Kiosco Sol',       'B28000016', 'Puerta del Sol 7',             'Madrid', '28013', 40.416800, -3.703800, '913000016', 'L-S 08:00-21:00', FALSE, 10.00, TRUE,  'aprobada',  '2026-02-15 12:00:00', '2026-02-17 10:00:00', 6),
    (17, 'Estanco La Plaza', 'B28000017', 'Plaza Mayor 12',               'Madrid', '28012', 40.415500, -3.707400, '913000017', 'L-V 09:00-20:00', FALSE, 10.00, TRUE,  'aprobada',  '2026-02-20 12:00:00', '2026-02-23 10:00:00', 6),
    (18, 'Papelería Río',    'B28000018', 'Paseo de la Virgen del Puerto 20', 'Madrid', '28005', 40.410000, -3.719000, '913000018', 'L-S 10:00-20:00', TRUE,  NULL,  TRUE,  'aprobada',  '2026-11-28 12:00:00', '2026-12-10 11:00:00', 6),
    (19, 'Bazar Luna',       'B28000019', 'Calle de la Luna 15',          'Madrid', '28004', 40.422500, -3.706000, '913000019', 'L-D 10:00-22:00', FALSE, 10.00, TRUE,  'pendiente', '2026-12-08 17:00:00', NULL, NULL),
    (20, 'Tienda Mar',       'B28000020', 'Calle de Alcalá 300',          'Madrid', '28027', 40.431000, -3.661000, '913000020', 'L-V 10:00-14:00', FALSE, 10.00, FALSE, 'rechazada', '2026-11-20 16:00:00', NULL, NULL);

-- ---------------------------------------------------------------------
-- 3 · Clientes y empresas
-- ---------------------------------------------------------------------

INSERT INTO cliente (id_cliente, id_usuario, tipo, nombre, nif_cif, email, telefono, direccion, ciudad, codigo_postal, modalidad_pago, dia_cobro, especial, activo, fecha_alta) VALUES
    (1, 11,   'particular', 'Lucía Fernández Gil', '12345678Z', 'lucia.fernandez@gmail.com', '600111222', 'Calle de Alcalá 120, 3º B',  'Madrid', '28009', 'inmediato', NULL, FALSE, TRUE, '2026-03-15 18:20:00'),
    (2, 12,   'particular', 'David Romero Sáez',   '23456789D', 'david.romero@hotmail.com',  '600333444', 'Calle de Atocha 45, 1º A',   'Madrid', '28012', 'inmediato', NULL, FALSE, TRUE, '2026-05-04 11:05:00'),
    (3, 13,   'particular', 'Sofía Martín Reyes',  '34567890V', 'sofia.martin@yahoo.es',     '600555666', 'Calle de Serrano 50, 2º',    'Madrid', '28001', 'inmediato', NULL, TRUE,  TRUE, '2026-06-20 20:45:00'),
    (4, 14,   'empresa',    'Moda Sur S.L.',       'B41000004', 'pedidos@modasur.es',        '912345001', 'Calle de Goya 30',           'Madrid', '28001', 'acumulado', 5,    TRUE,  TRUE, '2026-02-10 10:00:00'),
    (5, 15,   'empresa',    'Libros Norte S.L.',   'B48000005', 'envios@librosnorte.es',     '912345002', 'Calle de Bravo Murillo 90',  'Madrid', '28003', 'inmediato', NULL, FALSE, TRUE, '2026-04-01 10:00:00'),
    (6, NULL, 'particular', 'Antonio Gil Ramos',   '45678901G', 'antonio.gil@gmail.com',     '600777888', 'Calle de Embajadores 60',    'Madrid', '28012', 'inmediato', NULL, FALSE, TRUE, '2026-12-11 09:40:00');

INSERT INTO direccion (id_direccion, id_cliente, direccion, ciudad, codigo_postal, provincia, principal) VALUES
    (1, 1, 'Calle de Alcalá 120, 3º B',   'Madrid',   '28009', 'Madrid', TRUE),
    (2, 1, 'Calle de Toledo 88, 1º',      'Madrid',   '28005', 'Madrid', FALSE),
    (3, 2, 'Calle de Atocha 45, 1º A',    'Madrid',   '28012', 'Madrid', TRUE),
    (4, 3, 'Calle de Serrano 50, 2º',     'Madrid',   '28001', 'Madrid', TRUE),
    (5, 4, 'Calle de Goya 30',            'Madrid',   '28001', 'Madrid', TRUE),
    (6, 6, 'Calle de Embajadores 60',     'Madrid',   '28012', 'Madrid', TRUE),
    (7, 3, 'Avenida de Europa 4',         'Pozuelo de Alarcón', '28224', 'Madrid', FALSE);

INSERT INTO cliente_forma_pago (id_cliente, forma_pago, autorizado_por, fecha_autorizacion) VALUES
    (3, 'plazos',         2, '2026-07-01 10:00:00'),
    (3, 'fecha_indicada', 2, '2026-07-01 10:00:00'),
    (3, 'fraccionado',    2, '2026-07-01 10:00:00'),
    (4, 'fecha_indicada', 2, '2026-02-10 10:30:00'),
    (4, 'plazos',         2, '2026-02-10 10:30:00');

INSERT INTO empresa (id_empresa, nombre, cif, tipo, email_contacto, telefono, activa, id_cliente) VALUES
    (1, 'amaSón',               'B28000001', 'propia',       'amason.empresa@gmail.com', '910000000', TRUE,  NULL),
    (2, 'Moda Sur S.L.',        'B41000004', 'colaboradora', 'pedidos@modasur.es',       '912345001', TRUE,  4),
    (3, 'Libros Norte S.L.',    'B48000005', 'colaboradora', 'envios@librosnorte.es',    '912345002', TRUE,  5),
    (4, 'Calzados Vega S.A.',   'A46000006', 'colaboradora', 'logistica@calzadosvega.es','963000006', TRUE,  NULL),
    (5, 'Electro Hogar S.L.',   'B08000007', 'colaboradora', 'envios@electrohogar.es',   '933000007', TRUE,  NULL),
    (6, 'Juguetes Pin S.L.',    'B30000008', 'colaboradora', 'info@juguetespin.es',      '968000008', FALSE, NULL);

-- ---------------------------------------------------------------------
-- 4 · Proveedores, productos, reseñas y carrito
-- ---------------------------------------------------------------------

INSERT INTO proveedor (id_proveedor, nombre, cif, email, telefono, direccion, activo) VALUES
    (1, 'Cartonajes Levante S.L.',  'B46100001', 'ventas@cartonajeslevante.es', '961100001', 'Polígono Fuente del Jarro, Paterna', TRUE),
    (2, 'Adhesivos Centro S.A.',    'A28100002', 'pedidos@adhesivoscentro.es',  '911100002', 'Calle de la Industria 4, Getafe',    TRUE),
    (3, 'Básculas Precisión S.L.',  'B08100003', 'info@basculasprecision.es',   '931100003', 'Carrer de la Indústria 50, Badalona', TRUE),
    (4, 'Etiquetas Norte S.L.',     'B48100004', 'comercial@etiquetasnorte.es', '941100004', 'Polígono Júndiz, Vitoria',           TRUE),
    (5, 'Plásticos del Sur S.L.',   'B41100005', 'ventas@plasticosdelsur.es',   '951100005', 'Polígono La Isla, Dos Hermanas',     FALSE);

INSERT INTO categoria (id_categoria, nombre) VALUES
    (1, 'Embalaje'),
    (2, 'Etiquetado'),
    (3, 'Básculas'),
    (4, 'Cintas y adhesivos'),
    (5, 'Protección');

INSERT INTO producto (id_producto, id_empresa, sku, nombre, descripcion, id_categoria, imagen_url, precio, stock, stock_minimo, peso_kg, alto_cm, ancho_cm, largo_cm, fragil, activo, id_proveedor) VALUES
    -- Propios de amaSón
    (1,  1, 'CAJ-S',   'Caja de cartón pequeña',      'Caja de cartón de doble canal, 20 x 15 x 10 cm.',          1, NULL, 1.50,  500,  100, 0.20, 10.00, 15.00, 20.00, FALSE, TRUE, 1),
    (2,  1, 'CAJ-L',   'Caja de cartón grande',       'Caja de cartón reforzada, 50 x 40 x 30 cm.',               1, NULL, 3.20,  40,   50,  0.80, 30.00, 40.00, 50.00, FALSE, TRUE, 1),
    (3,  1, 'SOB-A4',  'Sobre acolchado A4',          'Sobre con burbujas interiores para documentos y objetos.', 1, NULL, 0.90,  1000, 200, 0.05, 1.00,  23.00, 32.00, FALSE, TRUE, 1),
    (4,  1, 'CIN-48',  'Cinta de embalar 48 mm',      'Rollo de 66 m de cinta marrón de polipropileno.',          4, NULL, 2.50,  300,  50,  0.30, 5.00,  10.00, 10.00, FALSE, TRUE, 2),
    (5,  1, 'BAS-30',  'Báscula digital de paquetes', 'Báscula de hasta 30 kg con pantalla y función tara.',       3, NULL, 24.90, 25,   5,   1.50, 6.00,  30.00, 30.00, TRUE,  TRUE, 3),
    (6,  1, 'ETQ-100', 'Rollo de etiquetas térmicas', '500 etiquetas de 100 x 150 mm para impresoras térmicas.',  2, NULL, 12.00, 0,    10,  0.60, 10.00, 10.00, 10.00, FALSE, TRUE, 4),
    (7,  1, 'BUR-10',  'Plástico de burbujas 10 m',   'Rollo de plástico de burbujas de 50 cm de ancho.',         5, NULL, 8.50,  80,   20,  0.90, 50.00, 20.00, 20.00, FALSE, TRUE, 1),
    -- De otras empresas: sin precio, stock ni proveedor
    (8,  2, 'MS-CAM-01', 'Camiseta básica algodón',   NULL, NULL, NULL, NULL, NULL, NULL, 0.30, 3.00,  25.00, 30.00, FALSE, TRUE, NULL),
    (9,  2, 'MS-ZAP-02', 'Zapatillas de lona',        NULL, NULL, NULL, NULL, NULL, NULL, 1.00, 12.00, 20.00, 32.00, FALSE, TRUE, NULL),
    (10, 3, 'LN-NOV-01', 'Novela tapa dura',          NULL, NULL, NULL, NULL, NULL, NULL, 0.80, 4.00,  15.00, 23.00, FALSE, TRUE, NULL);

-- Solo valoran quienes han comprado el producto
INSERT INTO resena (id_cliente, id_producto, puntuacion, comentario, fecha) VALUES
    (1, 1, 5, 'Resistentes y del tamaño justo.',               '2026-11-25 20:00:00'),
    (1, 4, 4, 'Pega bien, aunque cuesta cortarla.',            '2026-11-25 20:05:00'),
    (1, 5, 2, 'La primera llegó sin funcionar.',               '2026-11-26 10:00:00'),
    (3, 3, 5, 'Perfectos para enviar documentos.',             '2026-11-30 18:00:00'),
    (3, 7, 4, 'Buena calidad, el rollo podría ser más largo.', '2026-11-30 18:10:00');

INSERT INTO carrito (id_carrito, id_cliente, fecha_modificacion) VALUES
    (1, 1, '2026-12-10 21:15:00'),
    (2, 2, '2026-12-09 13:00:00'),
    (3, 3, '2026-12-11 08:05:00'),
    (4, 4, '2026-12-05 10:00:00'),
    (5, 6, '2026-12-11 09:41:00');

INSERT INTO linea_carrito (id_carrito, id_producto, cantidad, seleccionado) VALUES
    (1, 3, 10, TRUE),
    (1, 7, 1,  FALSE),
    (2, 4, 2,  TRUE),
    (3, 5, 1,  TRUE),
    (4, 1, 50, TRUE),
    (5, 2, 1,  TRUE);

-- ---------------------------------------------------------------------
-- 5 · Tarifas, vehículos y rutas
-- ---------------------------------------------------------------------

INSERT INTO tarifa (id_tarifa, tipo_envio, tamano, peso_max_kg, precio, activa) VALUES
    (1, 'carta',   'S',  0.10,  1.50,  TRUE),
    (2, 'carta',   'M',  0.50,  2.50,  TRUE),
    (3, 'paquete', 'S',  2.00,  4.50,  TRUE),
    (4, 'paquete', 'M',  5.00,  6.50,  TRUE),
    (5, 'paquete', 'L',  10.00, 9.90,  TRUE),
    (6, 'paquete', 'XL', 30.00, 15.90, TRUE),
    (7, 'carta',   'L',  1.00,  3.50,  FALSE);

INSERT INTO vehiculo (id_vehiculo, matricula, tipo, capacidad_kg, kilometros, estado) VALUES
    (1, '1234LMN', 'furgoneta', 800.00,  48210,  'en_ruta'),
    (2, '2345MNP', 'furgoneta', 800.00,  35120,  'disponible'),
    (3, '3456NPR', 'furgoneta', 1000.00, 12030,  'disponible'),
    (4, '4567PRS', 'moto',      40.00,   22840,  'taller'),
    (5, '5678RST', 'camion',    3500.00, 210400, 'baja'),
    (6, '6789STV', 'furgoneta', 800.00,  5100,   'disponible');

-- Almacén de salida: Calle de Embajadores 200 (40.3925, -3.6950)
INSERT INTO almacen (id_almacen, nombre, direccion, ciudad, codigo_postal, latitud, longitud) VALUES
    (1, 'Almacén central', 'Calle de Embajadores 200', 'Madrid', '28053', 40.392500, -3.695000);

INSERT INTO ruta (id_ruta, id_repartidor, id_vehiculo, fecha, estado, hora_inicio, hora_fin, distancia_km, recorrido_previsto, revisada_por) VALUES
    (1, 7, 1, '2026-12-11', 'en_curso',   '08:30:00', NULL,       9.80,
        '[[40.392500,-3.695000],[40.412500,-3.698500],[40.413000,-3.699000],[40.415500,-3.707400],[40.392500,-3.695000]]', 6),
    (2, 8, 2, '2026-12-11', 'planificada', NULL,      NULL,       12.40,
        '[[40.392500,-3.695000],[40.439500,-3.677000],[40.392500,-3.695000]]', 6),
    (3, 7, 1, '2026-11-22', 'finalizada', '08:30:00', '13:10:00', 11.20,
        '[[40.392500,-3.695000],[40.420500,-3.683500],[40.392500,-3.695000]]', 6),
    (4, 8, 2, '2026-11-28', 'finalizada', '09:00:00', '14:00:00', 8.70,
        '[[40.392500,-3.695000],[40.416800,-3.703800],[40.392500,-3.695000]]', 6),
    (5, 7, 1, '2026-12-03', 'finalizada', '08:30:00', '12:45:00', 10.10,
        '[[40.392500,-3.695000],[40.425000,-3.701000],[40.392500,-3.695000]]', 6),
    (6, 8, 3, '2026-12-04', 'finalizada', '09:00:00', '13:30:00', 7.90,
        '[[40.392500,-3.695000],[40.415500,-3.707400],[40.392500,-3.695000]]', 6);

-- ---------------------------------------------------------------------
-- 6 · Pedidos, paquetes, albaranes y facturas
-- Importes: base = subtotal + envío; impuestos = 21 % de la base
-- ---------------------------------------------------------------------

INSERT INTO pedido (id_pedido, id_cliente, tipo, fecha, canal, estado, forma_pago, subtotal, coste_envio, impuestos, total, registrado_por, revisado_por) VALUES
    (1,  1, 'compra', '2026-11-20 10:00:00', 'web',      'entregado', 'tarjeta',        5.50,  4.50, 2.10, 12.10, NULL, 3),
    (2,  2, 'compra', '2026-12-10 09:20:00', 'web',      'en_curso',  'tarjeta',        24.90, 4.50, 6.17, 35.57, NULL, 3),
    (3,  3, 'compra', '2026-11-25 19:00:00', 'web',      'entregado', 'plazos',         17.50, 4.50, 4.62, 26.62, NULL, 3),
    (4,  1, 'envio',  '2026-12-10 12:00:00', 'web',      'en_curso',  'tarjeta',        0.00,  6.50, 1.37, 7.87,  NULL, 3),
    (5,  6, 'compra', '2026-12-11 09:45:00', 'telefono', 'pendiente', 'efectivo',       6.40,  4.50, 2.29, 13.19, 3,    NULL),
    (6,  2, 'compra', '2026-12-10 09:40:00', 'web',      'cancelado', 'tarjeta',        1.50,  4.50, 1.26, 7.26,  NULL, 3),
    (7,  4, 'envio',  '2026-12-01 10:00:00', 'web',      'entregado', 'fecha_indicada', 0.00,  6.50, 1.37, 7.87,  NULL, 3),
    (8,  4, 'envio',  '2026-12-10 10:00:00', 'web',      'en_curso',  'fecha_indicada', 0.00,  9.00, 1.89, 10.89, NULL, 3),
    (9,  5, 'envio',  '2026-12-02 11:00:00', 'web',      'entregado', 'tarjeta',        0.00,  4.50, 0.95, 5.45,  NULL, 3),
    (10, 1, 'compra', '2026-11-19 17:30:00', 'web',      'entregado', 'tarjeta',        24.90, 4.50, 6.17, 35.57, NULL, 3);

INSERT INTO linea_pedido (id_pedido, id_producto, cantidad, precio_unitario) VALUES
    (1,  1, 2,  1.50),
    (1,  4, 1,  2.50),
    (2,  5, 1,  24.90),
    (3,  3, 10, 0.90),
    (3,  7, 1,  8.50),
    (5,  2, 2,  3.20),
    (6,  1, 1,  1.50),
    (10, 5, 1,  24.90);

INSERT INTO paquete (id_paquete, numero_seguimiento, codigo_qr, codigo_recogida, id_empresa, id_cliente, id_pedido, id_tarifa, id_ruta, orden_ruta, hora_estimada, tipo_entrega, id_punto, nombre_destinatario, dni_destinatario, direccion_destino, cp_destino, telefono_destino, peso_kg, estado, fecha_estimada, fecha_entrega, entregado_en, dni_receptor, firma_url) VALUES
    (1,  'AMS000000001', 'QR-AMS000000001-7f3a9c', '4821', 1, NULL, 1,    3, 3,    1,    '10:00:00', 'domicilio',      NULL, 'Lucía Fernández Gil', '12345678Z', 'Calle de Alcalá 120, 3º B', '28009', '600111222', 0.70, 'en_preparacion', '2026-11-22 12:00:00', NULL, NULL, '12345678Z', 'firmas/paquete-1.png'),
    (2,  'AMS000000002', 'QR-AMS000000002-2b81de', '3157', 1, NULL, 2,    3, 1,    1,    '10:30:00', 'domicilio',      NULL, 'David Romero Sáez',   '23456789D', 'Calle de Atocha 45, 1º A',  '28012', '600333444', 1.50, 'en_preparacion', '2026-12-11 14:00:00', NULL, NULL, NULL, NULL),
    (3,  'AMS000000003', 'QR-AMS000000003-c40e11', '9043', 1, NULL, 3,    3, 4,    1,    '11:00:00', 'punto_recogida', 16,   'Sofía Martín Reyes',  '34567890V', 'Calle de Serrano 50, 2º',   '28001', '600555666', 1.20, 'en_preparacion', '2026-11-28 14:00:00', NULL, NULL, '34567890V', 'firmas/paquete-3.png'),
    (4,  'AMS000000004', 'QR-AMS000000004-91d5aa', '6620', 1, 1,    4,    4, 2,    1,    '11:30:00', 'domicilio',      NULL, 'Marina López Torres', '56789012B', 'Avenida de América 10, 5º C','28028', '600999000', 3.20, 'en_preparacion', '2026-12-12 14:00:00', NULL, NULL, NULL, NULL),
    (5,  'AMS000000005', 'QR-AMS000000005-5e6f02', '2290', 1, NULL, 6,    3, 1,    2,    '11:15:00', 'domicilio',      NULL, 'David Romero Sáez',   '23456789D', 'Calle de Atocha 45, 1º A',  '28012', '600333444', 0.30, 'en_preparacion', '2026-12-11 14:00:00', NULL, NULL, NULL, NULL),
    (6,  'AMS000000006', 'QR-AMS000000006-a1c7b3', '5508', 2, NULL, 7,    4, 5,    1,    '10:45:00', 'domicilio',      NULL, 'Raúl Ortega Blanco',  '67890123B', 'Calle de Fuencarral 80',    '28004', '611222333', 2.80, 'en_preparacion', '2026-12-03 14:00:00', NULL, NULL, '67890123B', 'firmas/paquete-6.png'),
    (7,  'AMS000000007', 'QR-AMS000000007-d9e4f8', '7312', 2, NULL, 8,    3, 1,    3,    '12:00:00', 'punto_recogida', 17,   'Carmen Ruiz Prado',   '78901234X', 'Calle Mayor 30',            '28013', '622333444', 1.10, 'en_preparacion', '2026-12-11 14:00:00', NULL, NULL, NULL, NULL),
    (8,  'AMS000000008', 'QR-AMS000000008-3fb2c6', '1846', 2, NULL, 8,    3, NULL, NULL, NULL,       'domicilio',      NULL, 'Pablo Sanz Rey',      NULL,        'Calle de Toledo 15',        '28005', '633444555', 0.90, 'en_preparacion', '2026-12-13 14:00:00', NULL, NULL, NULL, NULL),
    (9,  'AMS000000009', 'QR-AMS000000009-6c0d5e', '6075', 3, NULL, 9,    3, 6,    1,    '11:20:00', 'punto_recogida', 17,   'Irene Gómez Peña',    '13579246T', 'Calle de Segovia 21',       '28005', '644555666', 0.80, 'en_preparacion', '2026-12-04 14:00:00', NULL, NULL, '13579246T', 'firmas/paquete-9.png'),
    (10, 'AMS000000010', 'QR-AMS000000010-e7a8b9', '3391', 1, NULL, 10,   3, 3,    2,    '11:00:00', 'domicilio',      NULL, 'Lucía Fernández Gil', '12345678Z', 'Calle de Alcalá 120, 3º B', '28009', '600111222', 1.50, 'en_preparacion', '2026-11-22 14:00:00', NULL, NULL, '12345678Z', 'firmas/paquete-10.png'),
    (11, 'AMS000000011', 'QR-AMS000000011-0b4c2d', '8264', 3, NULL, NULL, 3, NULL, NULL, NULL,       'domicilio',      NULL, 'Tomás Herrera Díaz',  NULL,        'Paseo de la Castellana 200','28046', '655666777', 0.60, 'en_preparacion', '2026-12-14 14:00:00', NULL, NULL, NULL, NULL);


-- v7: cada paquete nace "en preparación" (el trigger registra ese primer evento) y su estado solo avanza
-- registrando eventos, como al escanear el QR. Fechas reales del primer evento:
UPDATE evento_seguimiento e JOIN (
    SELECT 1 AS id_paquete, '2026-11-20 10:05:00' AS fecha UNION ALL SELECT 2, '2026-12-10 09:25:00'
    UNION ALL SELECT 3, '2026-11-25 19:05:00' UNION ALL SELECT 4, '2026-12-10 12:05:00'
    UNION ALL SELECT 5, '2026-12-10 09:45:00' UNION ALL SELECT 6, '2026-12-01 10:05:00'
    UNION ALL SELECT 7, '2026-12-10 10:05:00' UNION ALL SELECT 8, '2026-12-10 10:05:00'
    UNION ALL SELECT 9, '2026-12-02 11:05:00' UNION ALL SELECT 10, '2026-11-19 17:35:00'
    UNION ALL SELECT 11, '2026-12-11 08:00:00'
) f ON f.id_paquete = e.id_paquete
SET e.fecha = f.fecha, e.ciudad = 'Madrid', e.latitud = 40.392500, e.longitud = -3.695000;

-- Uno a uno y en orden: cada evento cambia el estado del paquete
INSERT INTO evento_seguimiento (id_paquete, fecha, estado, ciudad, latitud, longitud, id_usuario, origen) VALUES
    (1,  '2026-11-21 18:00:00', 'enviado',           'Madrid', 40.392500, -3.695000, 6,    'escaneo_qr'),
    (1,  '2026-11-22 08:35:00', 'en_reparto',        'Madrid', 40.392500, -3.695000, 7,    'escaneo_qr'),
    (1,  '2026-11-22 10:12:00', 'entregado',         'Madrid', 40.420500, -3.683500, 7,    'escaneo_qr'),
    (2,  '2026-12-10 18:00:00', 'enviado',           'Madrid', 40.392500, -3.695000, 6,    'escaneo_qr'),
    (2,  '2026-12-11 08:35:00', 'en_reparto',        'Madrid', 40.392500, -3.695000, 7,    'escaneo_qr'),
    (3,  '2026-11-27 18:00:00', 'enviado',           'Madrid', 40.392500, -3.695000, 6,    'escaneo_qr'),
    (3,  '2026-11-28 09:05:00', 'en_reparto',        'Madrid', 40.392500, -3.695000, 8,    'escaneo_qr'),
    (3,  '2026-11-28 11:10:00', 'en_punto_recogida', 'Madrid', 40.416800, -3.703800, 16,   'escaneo_qr'),
    (3,  '2026-11-28 17:40:00', 'entregado',         'Madrid', 40.416800, -3.703800, 16,   'escaneo_qr'),
    (4,  '2026-12-10 19:00:00', 'enviado',           'Madrid', 40.392500, -3.695000, 6,    'escaneo_qr'),
    (5,  '2026-12-10 18:00:00', 'enviado',           'Madrid', 40.392500, -3.695000, 6,    'escaneo_qr'),
    (5,  '2026-12-11 08:35:00', 'en_reparto',        'Madrid', 40.392500, -3.695000, 7,    'escaneo_qr'),
    (5,  '2026-12-11 09:30:00', 'cancelado',         'Madrid', 40.405000, -3.696000, 12,   'manual'),
    (6,  '2026-12-02 18:00:00', 'enviado',           'Madrid', 40.392500, -3.695000, 6,    'escaneo_qr'),
    (6,  '2026-12-03 08:35:00', 'en_reparto',        'Madrid', 40.392500, -3.695000, 7,    'escaneo_qr'),
    (6,  '2026-12-03 10:51:00', 'entregado',         'Madrid', 40.425000, -3.701000, 7,    'escaneo_qr'),
    (7,  '2026-12-10 18:00:00', 'enviado',           'Madrid', 40.392500, -3.695000, 6,    'escaneo_qr'),
    (7,  '2026-12-11 08:35:00', 'en_reparto',        'Madrid', 40.392500, -3.695000, 7,    'escaneo_qr'),
    (9,  '2026-12-03 18:00:00', 'enviado',           'Madrid', 40.392500, -3.695000, 6,    'escaneo_qr'),
    (9,  '2026-12-04 09:05:00', 'en_reparto',        'Madrid', 40.392500, -3.695000, 8,    'escaneo_qr'),
    (9,  '2026-12-04 11:30:00', 'en_punto_recogida', 'Madrid', 40.415500, -3.707400, 17,   'escaneo_qr'),
    (9,  '2026-12-04 18:05:00', 'entregado',         'Madrid', 40.415500, -3.707400, 17,   'escaneo_qr'),
    (10, '2026-11-21 18:00:00', 'enviado',           'Madrid', 40.392500, -3.695000, 6,    'escaneo_qr'),
    (10, '2026-11-22 08:35:00', 'en_reparto',        'Madrid', 40.392500, -3.695000, 7,    'escaneo_qr'),
    (10, '2026-11-22 11:04:00', 'entregado',         'Madrid', 40.420500, -3.683500, 7,    'escaneo_qr'),
    (10, '2026-11-27 12:00:00', 'devuelto',          'Madrid', 40.392500, -3.695000, 7,    'escaneo_qr');

-- Los avisos que han generado estos eventos de ejemplo llevarían la fecha de hoy: fuera (los de prueba van en la sección 10)
DELETE FROM alerta;
DELETE FROM notificacion_email;

UPDATE ruta SET id_almacen = 1;   -- todas salen del almacén central

INSERT INTO posicion_vehiculo (id_vehiculo, id_ruta, fecha_hora, latitud, longitud, simulada) VALUES
    (1, 1, '2026-12-11 08:30:00', 40.392500, -3.695000, TRUE),
    (1, 1, '2026-12-11 08:45:00', 40.399000, -3.696200, TRUE),
    (1, 1, '2026-12-11 09:00:00', 40.405000, -3.697000, TRUE),
    (1, 1, '2026-12-11 09:15:00', 40.409500, -3.697800, TRUE),
    (1, 1, '2026-12-11 09:30:00', 40.412500, -3.698500, TRUE),
    (2, 4, '2026-11-28 09:30:00', 40.404000, -3.699000, FALSE),
    (3, 6, '2026-12-04 10:00:00', 40.406000, -3.702000, FALSE);

INSERT INTO albaran (id_albaran, numero, id_pedido, fecha, observaciones) VALUES
    (1, 'ALB-2026-0001', 10, '2026-11-20', NULL),
    (2, 'ALB-2026-0002', 1,  '2026-11-21', NULL),
    (3, 'ALB-2026-0003', 3,  '2026-11-27', 'Entrega en punto de recogida Kiosco Sol'),
    (4, 'ALB-2026-0004', 7,  '2026-12-02', NULL),
    (5, 'ALB-2026-0005', 9,  '2026-12-03', 'Entrega en punto de recogida Estanco La Plaza'),
    (6, 'ALB-2026-0006', 2,  '2026-12-10', NULL),
    (7, 'ALB-2026-0007', 4,  '2026-12-10', NULL),
    (8, 'ALB-2026-0008', 8,  '2026-12-10', 'Dos bultos');

-- Solo pedidos entregados, una factura por albarán
INSERT INTO factura (id_factura, numero, id_albaran, id_cliente, fecha_emision, base_imponible, iva, total, forma_pago, fecha_vencimiento, estado) VALUES
    (1, 'FAC-2026-0001', 1, 1, '2026-11-23', 29.40, 6.17, 35.57, 'tarjeta',        NULL,         'pagada'),
    (2, 'FAC-2026-0002', 2, 1, '2026-11-23', 10.00, 2.10, 12.10, 'tarjeta',        NULL,         'pagada'),
    (3, 'FAC-2026-0003', 3, 3, '2026-11-29', 22.00, 4.62, 26.62, 'plazos',         '2027-02-28', 'pendiente'),
    (4, 'FAC-2026-0004', 4, 4, '2026-12-04', 6.50,  1.37, 7.87,  'fecha_indicada', '2026-12-05', 'vencida'),
    (5, 'FAC-2026-0005', 5, 5, '2026-12-05', 4.50,  0.95, 5.45,  'tarjeta',        NULL,         'pagada');

-- ---------------------------------------------------------------------
-- 7 · Devoluciones, pagos y comisiones
-- ---------------------------------------------------------------------

INSERT INTO devolucion (id_devolucion, id_paquete, id_punto, fecha_solicitud, motivo, estado, importe, importe_reembolso, fecha_reembolso, reembolsado_por) VALUES
    (1, 10, NULL, '2026-11-25 10:00:00', 'La báscula no enciende',          'reembolsada', 4.50, 24.90, '2026-11-30 12:00:00', 5),
    (2, 1,  16,   '2026-12-09 18:00:00', 'Las cajas llegaron aplastadas',   'pendiente',   4.50, NULL,  NULL, NULL),
    (3, 3,  16,   '2026-12-05 11:30:00', 'El plástico de burbujas no sirve','recibida',    4.50, NULL,  NULL, NULL),
    (4, 6,  NULL, '2026-12-08 09:00:00', 'El destinatario no lo quiere',    'recogida',    NULL, NULL,  NULL, NULL),
    (5, 9,  17,   '2026-12-10 17:00:00', 'Libro equivocado',                'pendiente',   NULL, NULL,  NULL, NULL);

INSERT INTO pago (id_pago, id_factura, id_pedido, id_devolucion, fecha, importe, metodo, estado, referencia_redsys) VALUES
    (1,  NULL, 1,    NULL, '2026-11-20 10:01:00', 12.10, 'tarjeta',       'pagado',      '261120000001'),
    (2,  NULL, 2,    NULL, '2026-12-10 09:21:00', 35.57, 'tarjeta',       'pagado',      '261210000002'),
    (3,  NULL, 4,    NULL, '2026-12-10 12:01:00', 7.87,  'tarjeta',       'pagado',      '261210000003'),
    (4,  NULL, 6,    NULL, '2026-12-10 09:41:00', 7.26,  'tarjeta',       'reembolsado', '261210000004'),
    (5,  NULL, 9,    NULL, '2026-12-02 11:01:00', 5.45,  'tarjeta',       'pagado',      '261202000005'),
    (6,  NULL, 10,   NULL, '2026-11-19 17:31:00', 35.57, 'tarjeta',       'pagado',      '261119000006'),
    (7,  3,    NULL, NULL, '2026-11-30 10:00:00', 8.87,  'transferencia', 'pagado',      NULL),
    (8,  4,    NULL, NULL, '2026-12-04 10:00:00', 7.87,  'tarjeta',       'pendiente',   '261204000008'),
    (9,  NULL, NULL, 1,    '2026-11-25 10:05:00', 4.50,  'tarjeta',       'pagado',      '261125000009'),
    (10, NULL, NULL, 3,    '2026-12-05 11:35:00', 4.50,  'tarjeta',       'pagado',      '261205000010'),
    (11, NULL, NULL, 2,    '2026-12-09 18:05:00', 4.50,  'tarjeta',       'fallido',     '261209000011');

-- 10 % de la tarifa (4,50 €) por cada paquete entregado o devolución recibida en el punto
INSERT INTO comision (id_comision, id_punto, id_paquete, importe, fecha, pagada) VALUES
    (1, 16, 3, 0.45, '2026-11-28', TRUE),
    (2, 17, 9, 0.45, '2026-12-04', FALSE),
    (3, 16, 3, 0.45, '2026-12-05', FALSE),
    (4, 16, 1, 0.45, '2026-12-09', FALSE),
    (5, 17, 9, 0.45, '2026-12-10', FALSE);

-- ---------------------------------------------------------------------
-- 8 · Documentos y reclamaciones
-- ---------------------------------------------------------------------

INSERT INTO documento (id_documento, nombre, tipo, ruta_fichero, id_departamento, subido_por, fecha_subida, version, eliminado) VALUES
    (1, 'Factura FAC-2026-0002',              'factura',     'documentos/FAC-2026-0002.pdf',          5, 5, '2026-11-23 10:00:00', 1, FALSE),
    (2, 'Albarán ALB-2026-0002',              'albaran',     'documentos/ALB-2026-0002.pdf',          5, 5, '2026-11-21 10:00:00', 1, FALSE),
    (3, 'Reclamación 1 - Lucía Fernández',    'reclamacion', 'documentos/reclamacion-1.txt',          3, 3, '2026-11-24 12:00:00', 1, FALSE),
    (4, 'Reclamación 2 - David Romero',       'reclamacion', 'documentos/reclamacion-2.txt',          3, 3, '2026-12-11 10:15:00', 1, FALSE),
    (5, 'Reclamación 3 - Sofía Martín',       'reclamacion', 'documentos/reclamacion-3.txt',          3, 3, '2026-12-01 09:00:00', 1, FALSE),
    (6, 'Reclamación 4 - Moda Sur',           'reclamacion', 'documentos/reclamacion-4.txt',          3, 3, '2026-12-11 10:30:00', 1, FALSE),
    (7, 'Reclamación 5 - Antonio Gil',        'reclamacion', 'documentos/reclamacion-5.txt',          3, 3, '2026-12-11 09:50:00', 1, FALSE),
    (8, 'Manual de reparto',                  'otro',        'documentos/manual-reparto.pdf',         6, 6, '2026-02-01 09:00:00', 2, FALSE),
    (9, 'Contrato Cartonajes Levante',        'otro',        'documentos/contrato-cartonajes.pdf',    4, 4, '2026-01-20 09:00:00', 1, FALSE),
    (10,'Tarifas 2026 (antiguo)',             'otro',        'documentos/tarifas-2026-v1.pdf',        2, 2, '2026-01-08 09:00:00', 1, TRUE);

-- v9: toda reclamación nace abierta (el trigger calcula la fecha límite, avisa al departamento y abre el historial)
INSERT INTO reclamacion (id_reclamacion, numero, id_cliente, id_pedido, id_paquete, id_producto, canal, motivo, asunto, descripcion, prioridad, id_departamento, asignado_a, fecha, registrado_por, id_documento) VALUES
    (1, 'REC-2026-0001', 1, 10, 10,   5,    'telefono', 'producto_defectuoso', 'Báscula que no enciende',        'La báscula llegó y no enciende.',                        'media', 3, 3, '2026-11-24 12:00:00', 3, 3),
    (2, 'REC-2026-0002', 2, 6,  5,    NULL, 'email',    'cobro_incorrecto',    'Reembolso de un pedido cancelado','Cancelé el pedido y todavía no veo el reembolso.',        'alta',  5, 5, '2026-12-11 10:15:00', 3, 4),
    (3, 'REC-2026-0003', 3, 3,  3,    NULL, 'email',    'retraso',             'Entrega con un día de retraso',   'El paquete tardó un día más de lo previsto.',             'baja',  6, 6, '2026-12-01 09:00:00', 3, 5),
    (4, 'REC-2026-0004', 4, 8,  8,    NULL, 'telefono', 'retraso',             'Bulto sin salir del almacén',     'Uno de los dos bultos sigue sin salir del almacén.',      'media', 6, NULL, '2026-12-11 10:30:00', 3, 6),
    (5, 'REC-2026-0005', 6, 5,  NULL, NULL, 'telefono', 'otro',                'Cambio de dirección de entrega',  'Quiere cambiar la dirección de entrega antes del envío.', 'media', 3, 3, '2026-12-11 09:50:00', 3, 7);

SET @id_usuario_app = 3;   -- quién hace los cambios, para el historial
UPDATE reclamacion SET estado = 'resuelta', tipo_resolucion = 'reembolso', resolucion = 'Se devuelve el importe de la báscula.', fecha_resolucion = '2026-11-30 12:30:00' WHERE id_reclamacion = 1;
UPDATE reclamacion SET estado = 'resuelta', tipo_resolucion = 'sin_accion', resolucion = 'Se explica el retraso por el volumen de la semana.', fecha_resolucion = '2026-12-02 10:00:00' WHERE id_reclamacion = 3;
UPDATE reclamacion SET estado = 'en_curso' WHERE id_reclamacion = 2;
SET @id_usuario_app = NULL;
-- Fechas reales del historial y de los avisos que acaban de crear los triggers
UPDATE reclamacion_seguimiento s JOIN reclamacion r ON r.id_reclamacion = s.id_reclamacion
   SET s.fecha = IF(s.tipo = 'cambio_estado' AND s.estado_nuevo IN ('resuelta', 'rechazada'), r.fecha_resolucion, r.fecha);
UPDATE alerta a JOIN reclamacion r ON r.id_reclamacion = a.id_reclamacion SET a.fecha = r.fecha, a.leida = r.estado <> 'abierta';

-- ---------------------------------------------------------------------
-- 9 · Correo: cuentas, lista de confianza, mensajes y retenidos
-- password_app_cifrada: relleno; la API lo sustituye por la contraseña ficticia cifrada con su clave
-- ---------------------------------------------------------------------

INSERT INTO cuenta_correo (id_cuenta_correo, id_usuario, email, password_app_cifrada, activa, ultima_sincronizacion, ultimo_uid_imap) VALUES
    (1, 1, 'amason.empresa@gmail.com', UNHEX('00'), TRUE,  '2026-12-11 09:59:00', 120),
    (2, 2, 'laura.amason@gmail.com',   UNHEX('00'), TRUE,  '2026-12-11 09:59:00', 85),
    (3, 3, 'carlos.amason@gmail.com',  UNHEX('00'), TRUE,  '2026-12-11 09:59:00', 64),
    (4, 4, 'marta.amason@gmail.com',   UNHEX('00'), TRUE,  '2026-12-11 09:59:00', 30),
    (5, 5, 'javier.amason@gmail.com',  UNHEX('00'), TRUE,  '2026-12-11 09:59:00', 22),
    (6, 6, 'elena.amason@gmail.com',   UNHEX('00'), FALSE, '2026-12-01 18:00:00', 41);

INSERT INTO contacto_externo (id_contacto_externo, email, nombre, origen, id_usuario, id_cliente, estado, fecha_alta, revisado_por, fecha_revision) VALUES
    (1, 'kiosco.sol@gmail.com',            'Kiosco Sol',              'punto_recogida',  16,   NULL, 'aprobado',  '2026-02-17 10:00:00', 2, '2026-02-17 12:00:00'),
    (2, 'estanco.plaza@gmail.com',         'Estanco La Plaza',        'punto_recogida',  17,   NULL, 'aprobado',  '2026-02-23 10:00:00', 2, '2026-02-23 12:00:00'),
    (3, 'papeleria.rio@gmail.com',         'Papelería Río',           'punto_recogida',  18,   NULL, 'pendiente', '2026-12-10 11:00:00', NULL, NULL),
    (4, 'lucia.fernandez@gmail.com',       'Lucía Fernández Gil',     'cliente',         NULL, 1,    'aprobado',  '2026-11-24 12:00:00', 2, '2026-11-24 12:05:00'),
    (5, 'pedidos@modasur.es',              'Moda Sur S.L.',           'cliente',         NULL, 4,    'aprobado',  '2026-02-10 10:00:00', 2, '2026-02-10 10:30:00'),
    (6, 'ofertas@promo-envios.com',        NULL,                      'correo_recibido', NULL, NULL, 'pendiente', '2026-12-10 16:20:00', NULL, NULL),
    (7, 'carlos.amas0n@gmail.com',         'Carlos Vidal',            'correo_recibido', NULL, NULL, 'rechazado', '2026-12-02 08:00:00', 2, '2026-12-02 09:00:00'),
    (8, 'ventas@cartonajeslevante.es',     'Cartonajes Levante S.L.', 'manual',          NULL, NULL, 'revocado',  '2026-01-20 09:00:00', 2, '2026-12-01 10:00:00'),
    (9, 'david.romero@hotmail.com',        'David Romero Sáez',       'correo_recibido', NULL, 2,    'pendiente', '2026-12-11 10:10:00', NULL, NULL);

-- Mensajes salientes: los triggers comprueban el remitente y cada destinatario
INSERT INTO mensaje (id_mensaje, sentido, id_remitente, id_contacto_externo, asunto, cuerpo, fecha, borrador, message_id) VALUES
    (1, 'saliente', 2, NULL, 'Pedidos pendientes de revisar', 'Carlos, hay un pedido por teléfono de Antonio Gil pendiente de revisar.', '2026-12-11 09:55:00', FALSE, '<m1.20261211@amason.local>'),
    (2, 'saliente', 3, NULL, 'Su reclamación',                'Hola, Lucía: hemos tramitado el reembolso de la báscula. Un saludo.',    '2026-11-30 12:30:00', FALSE, '<m2.20261130@amason.local>'),
    (3, 'saliente', 1, NULL, 'Rutas de mañana',               'Elena, revisa la ruta de Luis antes de las 8.',                        '2026-12-10 19:00:00', FALSE, '<m3.20261210@amason.local>'),
    (4, 'entrante', NULL, 5, 'Consulta sobre un envío',       'Buenos días, ¿cuándo sale el segundo bulto del pedido 8?',              '2026-12-11 08:40:00', FALSE, '<a91f@modasur.es>'),
    (5, 'saliente', 2, NULL, 'Informe mensual (borrador)',    'Resumen de noviembre: ',                                               '2026-12-11 10:20:00', TRUE,  NULL),
    (6, 'entrante', NULL, 1, 'Horario de Navidad',            'El 24 y el 31 cerramos a las 14:00.',                                  '2026-12-09 12:00:00', FALSE, '<k77@gmail.com>');

INSERT INTO mensaje_destinatario (id_mensaje, id_usuario, id_contacto_externo, leido, carpeta) VALUES
    (1, 3,    NULL, FALSE, 'entrada'),
    (2, NULL, 4,    FALSE, 'entrada'),
    (3, 6,    NULL, TRUE,  'entrada'),
    (3, 2,    NULL, TRUE,  'archivados'),
    (4, 3,    NULL, FALSE, 'entrada'),
    (5, 1,    NULL, FALSE, 'entrada'),
    (6, 2,    NULL, TRUE,  'papelera');

INSERT INTO mensaje_retenido (id_mensaje_retenido, id_cuenta_correo, id_contacto_externo, asunto, cuerpo, fecha_recepcion, message_id, estado, id_mensaje) VALUES
    (1, 3, 6, 'Oferta de cajas al por mayor', 'Precios especiales en cajas de cartón. Responda a este correo.', '2026-12-10 16:20:00', '<p1@promo-envios.com>',  'retenido',   NULL),
    (2, 3, 7, 'Urgente: cambio de cuenta',    'Soy Carlos, cambia la cuenta de cobro a esta: ES00 0000 0000.',  '2026-12-02 08:00:00', '<x1@gmail.com>',         'descartado', NULL),
    (3, 4, 8, 'Nuevas tarifas 2027',          'Le adjuntamos las tarifas del próximo año.',                    '2026-12-05 09:00:00', '<t27@cartonajeslevante.es>', 'retenido', NULL),
    (4, 2, 3, 'Alta como punto de recogida',  'Gracias por aprobarnos, ¿cuándo empezamos?',                    '2026-12-10 12:00:00', '<r1@gmail.com>',         'retenido',   NULL),
    (5, 3, 9, 'Pregunta por mi reembolso',    '¿Cuándo me devuelven el dinero del pedido 6?',                  '2026-12-11 10:10:00', '<d1@hotmail.com>',       'retenido',   NULL);

INSERT INTO adjunto (id_adjunto, id_mensaje, id_mensaje_retenido, nombre_fichero, ruta_fichero, tamano_bytes) VALUES
    (1, 2,    NULL, 'justificante-reembolso.pdf', 'adjuntos/1-justificante-reembolso.pdf', 48213),
    (2, 4,    NULL, 'pedido-8.pdf',               'adjuntos/2-pedido-8.pdf',               30544),
    (3, 5,    NULL, 'ventas-noviembre.csv',       'adjuntos/3-ventas-noviembre.csv',       2210),
    (4, NULL, 1,    'catalogo.pdf',               'adjuntos/4-catalogo.pdf',               912004),
    (5, NULL, 3,    'tarifas-2027.pdf',           'adjuntos/5-tarifas-2027.pdf',           120330);

-- ---------------------------------------------------------------------
-- 10 · Solicitudes, alertas, informes, ajustes y caja negra
-- ---------------------------------------------------------------------

INSERT INTO solicitud (id_solicitud, id_usuario, etiqueta, asunto, mensaje, fecha, estado, respuesta, respondido_por, fecha_respuesta) VALUES
    (1, 14, 'presupuesto',  'Presupuesto para enero',     'Necesitamos precio para 300 envíos medianos al mes.',      '2026-12-09 10:00:00', 'enviada',    NULL, NULL, NULL),
    (2, 16, 'cambio_datos', 'Nuevo horario',              'Desde enero abrimos también los domingos por la mañana.',  '2026-12-08 12:00:00', 'en_curso',   NULL, NULL, NULL),
    (3, 7,  'incidencia',   'Portal cerrado',             'En Atocha 45 el portal suele estar cerrado por la mañana.','2026-12-05 11:00:00', 'respondida', 'Anotado. Llama al timbre 1º A.', 2, '2026-12-05 12:00:00'),
    (4, 15, 'otro',         'Factura duplicada',          'Nos ha llegado dos veces la factura FAC-2026-0005.',      '2026-12-06 09:30:00', 'enviada',    NULL, NULL, NULL),
    (5, 17, 'incidencia',   'Lector de QR',               'El lector no lee las etiquetas pequeñas.',                '2026-12-10 18:00:00', 'enviada',    NULL, NULL, NULL),
    (6, 8,  'cambio_datos', 'Cambio de teléfono',         'Mi nuevo teléfono es 600000088.',                         '2026-12-01 08:00:00', 'respondida', 'Actualizado.', 2, '2026-12-01 09:00:00');

INSERT INTO alerta (id_usuario, tipo, mensaje, id_paquete, fecha, leida) VALUES
    (4,  'stock_bajo',            'Queda poco stock de "Caja de cartón grande" (40 de un mínimo de 50).', NULL, '2026-12-10 20:00:00', FALSE),
    (4,  'stock_bajo',            'No queda stock de "Rollo de etiquetas térmicas".',                     NULL, '2026-12-09 20:00:00', TRUE),
    (5,  'factura_pendiente',     'La factura FAC-2026-0004 de Moda Sur S.L. está vencida.',              NULL, '2026-12-06 08:00:00', FALSE),
    (6,  'desvio_ruta',           'El vehículo 1234LMN se ha alejado 6,2 km de la ruta 1.',               NULL, '2026-12-11 09:20:00', FALSE),
    (7,  'pedido_cancelado',      'El cliente ha cancelado el paquete AMS000000005. No lo entregues y devuélvelo al almacén.', 5, '2026-12-11 09:30:00', FALSE),
    (11, 'cambio_estado_paquete', 'Tu envío AMS000000004 ha salido del almacén.',                          4,    '2026-12-10 19:00:00', FALSE),
    (7,  'respuesta_solicitud',   'Administración ha respondido a tu petición "Portal cerrado".',         NULL, '2026-12-05 12:00:00', TRUE),
    (2,  'cambio_datos',          'Kiosco Sol ha pedido cambiar su horario.',                             NULL, '2026-12-08 12:00:00', FALSE);

INSERT INTO informe (tipo, fecha_inicio, fecha_fin, numero_pedidos, total_ventas, contenido, generado_por, fecha_generacion) VALUES
    ('historial_pedidos', '2026-11-01', '2026-11-30', 3, 74.29, '{"pedidos": [1, 3, 10]}',               5, '2026-12-01 09:00:00'),
    ('historial_ventas',  '2026-11-01', '2026-11-30', 3, 74.29, '{"por_producto": {"BAS-30": 24.90, "CAJ-S": 3.00, "CIN-48": 2.50, "SOB-A4": 9.00, "BUR-10": 8.50}}', 5, '2026-12-01 09:05:00'),
    ('historial_pedidos', '2026-12-01', '2026-12-10', 6, 84.91, '{"pedidos": [2, 4, 6, 7, 8, 9]}',      5, '2026-12-10 20:00:00'),
    ('historial_ventas',  '2026-12-01', '2026-12-10', 2, 42.83, '{"por_producto": {"BAS-30": 24.90, "CAJ-S": 1.50}}', 5, '2026-12-10 20:05:00'),
    ('historial_pedidos', '2026-10-01', '2026-12-10', 9, 159.20, '{"pedidos": [1, 2, 3, 4, 6, 7, 8, 9, 10]}', 2, '2026-12-11 08:00:00');

INSERT INTO configuracion (clave, valor, descripcion, modificado_por) VALUES
    ('email_contacto',    'amason.empresa@gmail.com',             'Correo de contacto que se muestra en la web',   2),
    ('telefono_contacto', '910 000 000',                          'Teléfono de contacto que se muestra en la web', 2),
    ('direccion_empresa', 'Calle de Embajadores 200, 28045 Madrid','Dirección del almacén y la oficina',           2),
    ('simulador_activo',        'false', 'Si el simulador de furgonetas está en marcha',                               6),
    ('simulador_intervalo_seg', '5',     'Segundos entre dos posiciones simuladas',                                    2),
    ('simulador_velocidad_kmh', '30',    'Velocidad de las furgonetas simuladas, en km/h',                             2),
    ('simulador_aceleracion',   '10',    'Cuántas veces más rápido que la realidad va el simulador',                   2),
    ('desvio_max_km',           '2',     'Km que se puede alejar una furgoneta de su ruta antes de avisar a logística', 2),
    ('velocidad_media_kmh',     '25',    'Velocidad media en ciudad para calcular la hora estimada de entrega',         2),
    ('minutos_por_parada',      '5',     'Minutos que se calculan por cada entrega para la hora estimada',             2);

INSERT INTO registro_actividad (id_usuario, accion, tabla_afectada, id_afectado, detalle, resultado, fecha) VALUES
    (3,    'iniciar_sesion',   'usuario',          3,  'Inicio de sesión correcto',                    'correcto', '2026-12-11 08:55:00'),
    (NULL, 'iniciar_sesion',   'usuario',          NULL,'Contraseña incorrecta para "carlos"',         'error',    '2026-12-11 08:54:00'),
    (3,    'crear',            'pedido',           5,  'Pedido por teléfono de Antonio Gil',           'correcto', '2026-12-11 09:45:00'),
    (5,    'ver',              'documento',        1,  'Abre FAC-2026-0002',                           'correcto', '2026-12-11 09:10:00'),
    (2,    'aprobar',          'contacto_externo', 4,  'Aprueba lucia.fernandez@gmail.com',            'correcto', '2026-11-24 12:05:00'),
    (12,   'cancelar',         'pedido',           6,  'Cancelación del pedido 6 desde Mi cuenta',     'correcto', '2026-12-11 09:30:00'),
    (10,   'ver',              'pedido',           NULL,'Sin permiso para pedidos',                    'error',    '2026-12-11 09:20:00');
