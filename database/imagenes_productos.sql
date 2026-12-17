-- amaSón · Foto de cada producto de la tienda (fotos de Unsplash, licencia libre; están en frontend/public/img/productos).
-- Solo rellena producto.imagen_url de los que no tienen foto. Se puede cargar varias veces.
SET NAMES utf8mb4;

UPDATE producto p
JOIN (
    SELECT 'Auriculares Bluetooth' AS nombre, '/img/productos/ams-aur-001.jpg' AS url
    UNION ALL SELECT 'Cargador USB-C 20 W', '/img/productos/ams-car-002.jpg'
    UNION ALL SELECT 'Mochila urbana 20 L', '/img/productos/ams-moc-003.jpg'
    UNION ALL SELECT 'Pack 5 cuadernos A4', '/img/productos/ams-cua-004.jpg'
    UNION ALL SELECT 'Lámpara LED de escritorio', '/img/productos/ams-lam-005.jpg'
    UNION ALL SELECT 'Botella térmica 750 ml', '/img/productos/ams-bot-006.jpg'
    UNION ALL SELECT 'Guía práctica de logística', '/img/productos/ams-lib-007.jpg'
    UNION ALL SELECT 'Taza de cerámica amaSón', '/img/productos/ams-taz-008.jpg'
    UNION ALL SELECT 'Vestido de lino', '/img/productos/ams-ves-009.jpg'
    UNION ALL SELECT 'Chaqueta vaquera', '/img/productos/ams-cha-010.jpg'
    UNION ALL SELECT 'Robot aspirador', '/img/productos/ams-rob-011.jpg'
    UNION ALL SELECT 'Altavoz portátil resistente al agua', '/img/productos/ams-alt-026.jpg'
    UNION ALL SELECT 'Ratón inalámbrico ergonómico', '/img/productos/ams-rat-027.jpg'
    UNION ALL SELECT 'Teclado mecánico compacto', '/img/productos/ams-tec-028.jpg'
    UNION ALL SELECT 'Batería externa 10.000 mAh', '/img/productos/ams-bat-029.jpg'
    UNION ALL SELECT 'Sartén antiadherente 28 cm', '/img/productos/ams-sar-030.jpg'
    UNION ALL SELECT 'Juego de toallas de algodón', '/img/productos/ams-toa-031.jpg'
    UNION ALL SELECT 'Vela aromática de soja', '/img/productos/ams-vel-032.jpg'
    UNION ALL SELECT 'Agenda 2027 semana vista', '/img/productos/ams-age-033.jpg'
    UNION ALL SELECT 'Pack 10 bolígrafos de gel', '/img/productos/ams-bol-034.jpg'
    UNION ALL SELECT 'Libro de recetas de temporada', '/img/productos/ams-rec-035.jpg'
    UNION ALL SELECT 'Esterilla de yoga 6 mm', '/img/productos/ams-est-036.jpg'
    UNION ALL SELECT 'Mancuernas de 2 kg (par)', '/img/productos/ams-man-037.jpg'
    UNION ALL SELECT 'Camiseta técnica de running', '/img/productos/ams-cam-038.jpg'
    UNION ALL SELECT 'Gorra de algodón amaSón', '/img/productos/ams-gor-039.jpg'
    -- Productos de los datos de prueba
    UNION ALL SELECT 'Caja de cartón pequeña', '/img/productos/ams-cpq-101.jpg'
    UNION ALL SELECT 'Caja de cartón grande', '/img/productos/ams-cgr-102.jpg'
    UNION ALL SELECT 'Sobre acolchado A4', '/img/productos/ams-sob-103.jpg'
    UNION ALL SELECT 'Cinta de embalar 48 mm', '/img/productos/ams-cin-104.jpg'
    UNION ALL SELECT 'Báscula digital de paquetes', '/img/productos/ams-bas-105.jpg'
    UNION ALL SELECT 'Rollo de etiquetas térmicas', '/img/productos/ams-eti-106.jpg'
    UNION ALL SELECT 'Plástico de burbujas 10 m', '/img/productos/ams-bur-107.jpg'
    UNION ALL SELECT 'Camiseta básica algodón', '/img/productos/ams-cmb-108.jpg'
    UNION ALL SELECT 'Zapatillas de lona', '/img/productos/ams-zap-109.jpg'
    UNION ALL SELECT 'Novela tapa dura', '/img/productos/ams-nov-110.jpg'
) f ON f.nombre = p.nombre
SET p.imagen_url = f.url
WHERE p.imagen_url IS NULL OR p.imagen_url = '';
