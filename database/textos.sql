-- amaSón · Textos de las pantallas (v10), en español e inglés
-- Se carga después del esquema y de los datos de prueba. Los textos de errores y avisos de la base de datos
-- ya vienen con el esquema; aquí van los de la web.
SET NAMES utf8mb4;

INSERT IGNORE INTO pantalla (codigo, nombre, area, plataforma, ruta, orden) VALUES
    ('comun',            'Partes comunes (menú, pie, avisos)', 'comun',     'web', NULL,                1),
    ('inicio',           'Inicio',                     'publica',        'web', '/',                  2),
    ('productos',        'Productos',                  'publica',        'web', '/productos',         3),
    ('producto',         'Ficha de producto',          'publica',        'web', '/productos/:id',     4),
    ('carrito',          'Carrito',                    'publica',        'web', '/carrito',           5),
    ('pedido',           'Hacer el pedido',            'cliente',        'web', '/pedido',            6),
    ('pedido_resultado', 'Resultado del pago',         'cliente',        'web', '/pedido/resultado',  7),
    ('seguimiento',      'Seguimiento',                'publica',        'web', '/seguimiento',       8),
    ('puntos',           'Puntos de recogida',         'publica',        'web', '/puntos',            9),
    ('contacto',         'Contacto',                   'publica',        'web', '/contacto',         10),
    ('sobre_nosotros',   'Sobre nosotros',             'publica',        'web', '/sobre-nosotros',   11),
    ('privacidad',       'Política de privacidad',     'publica',        'web', '/privacidad',       12),
    ('terminos',         'Términos y condiciones',     'publica',        'web', '/terminos',         13),
    ('acceso',           'Iniciar sesión',             'publica',        'web', '/acceso',           14),
    ('registro',         'Registro',                   'publica',        'web', '/registro',         15),
    ('recuperar',        'Recuperar la contraseña',    'publica',        'web', '/recuperar',        16),
    ('cuenta',           'Mi cuenta',                  'cliente',        'web', '/cuenta',           17),
    ('mis_pedidos',      'Mis pedidos',                'cliente',        'web', '/cuenta/pedidos',   18),
    ('empleado',         'Inicio del empleado',        'comun',          'web', '/empleado',         19),
    ('mapa_logistica',   'Mapa de logística',          'logistica',      'web', '/logistica/mapa',   20),
    ('correo',           'Correo de la empresa',       'comun',          'web', '/correo',           21),
    ('correo_escribir',  'Escribir un correo',         'comun',          'web', '/correo/escribir',  22),
    ('lista_confianza',  'Lista de confianza',         'administracion', 'web', '/lista-confianza',  23);

-- Cada fila: clave, pantalla, tipo, texto en español, texto en inglés
CREATE TEMPORARY TABLE t_texto (
    clave    VARCHAR(150) NOT NULL PRIMARY KEY,
    pantalla VARCHAR(60)  NULL,
    tipo     VARCHAR(20)  NOT NULL,
    es       TEXT         NOT NULL,
    en       TEXT         NOT NULL
);

-- Estados de la base de datos (se usan en toda la aplicación)
INSERT INTO t_texto VALUES
    ('estado.en_preparacion',    'comun', 'estado', 'En preparación', 'Being prepared'),
    ('estado.enviado',           'comun', 'estado', 'Enviado', 'Shipped'),
    ('estado.en_reparto',        'comun', 'estado', 'En reparto', 'Out for delivery'),
    ('estado.en_punto_recogida', 'comun', 'estado', 'En el punto de recogida', 'At the pickup point'),
    ('estado.entregado',         'comun', 'estado', 'Entregado', 'Delivered'),
    ('estado.cancelado',         'comun', 'estado', 'Cancelado', 'Cancelled'),
    ('estado.devuelto',          'comun', 'estado', 'Devuelto', 'Returned'),
    ('estado.pendiente',         'comun', 'estado', 'Pendiente', 'Pending'),
    ('estado.en_curso',          'comun', 'estado', 'En curso', 'In progress'),
    ('estado.pagada',            'comun', 'estado', 'Pagada', 'Paid'),
    ('estado.vencida',           'comun', 'estado', 'Vencida', 'Overdue'),
    ('estado.anulada',           'comun', 'estado', 'Anulada', 'Voided'),
    ('estado.pagado',            'comun', 'estado', 'Pagado', 'Paid'),
    ('estado.pagado_en_parte',   'comun', 'estado', 'Pagado en parte', 'Partly paid'),
    ('estado.sin_pagos',         'comun', 'estado', 'Sin pagos', 'No payments'),
    ('estado.fallido',           'comun', 'estado', 'Fallido', 'Failed'),
    ('estado.reembolsado',       'comun', 'estado', 'Reembolsado', 'Refunded'),
    ('estado.recogida',          'comun', 'estado', 'Recogida', 'Collected'),
    ('estado.recibida',          'comun', 'estado', 'Recibida', 'Received'),
    ('estado.reembolsada',       'comun', 'estado', 'Reembolsada', 'Refunded'),
    ('estado.aprobada',          'comun', 'estado', 'Aprobada', 'Approved'),
    ('estado.rechazada',         'comun', 'estado', 'Rechazada', 'Rejected'),
    ('estado.aprobado',          'comun', 'estado', 'Aprobado', 'Approved'),
    ('estado.rechazado',         'comun', 'estado', 'Rechazado', 'Rejected'),
    ('estado.revocado',          'comun', 'estado', 'Revocado', 'Revoked'),
    ('estado.planificada',       'comun', 'estado', 'Planificada', 'Planned'),
    ('estado.finalizada',        'comun', 'estado', 'Finalizada', 'Finished'),
    ('estado.enviada',           'comun', 'estado', 'Enviada', 'Sent'),
    ('estado.respondida',        'comun', 'estado', 'Respondida', 'Answered'),
    ('estado.disponible',        'comun', 'estado', 'Disponible', 'Available'),
    ('estado.pocas',             'comun', 'estado', 'Quedan pocas', 'Few left'),
    ('estado.agotado',           'comun', 'estado', 'Agotado', 'Out of stock'),
    ('estado.en_ruta',           'comun', 'estado', 'En ruta', 'On the road'),
    ('estado.taller',            'comun', 'estado', 'En el taller', 'In the garage'),
    ('estado.baja',              'comun', 'estado', 'De baja', 'Out of service'),
    ('estado.vacaciones',        'comun', 'estado', 'De vacaciones', 'On holiday'),
    ('estado.abierta',           'comun', 'estado', 'Abierta', 'Open'),
    ('estado.cerrada',           'comun', 'estado', 'Cerrada', 'Closed'),
    ('estado.resuelta',          'comun', 'estado', 'Resuelta', 'Resolved');

-- Partes comunes
INSERT INTO t_texto VALUES
    ('comun.cargando',       'comun', 'mensaje', 'Cargando…', 'Loading…'),
    ('comun.error_cargar',   'comun', 'error',   'No se ha podido cargar', 'Could not load'),
    ('comun.reintentar',     'comun', 'boton',   'Volver a intentarlo', 'Try again'),
    ('comun.vacio',          'comun', 'mensaje', 'No hay nada que mostrar.', 'There is nothing to show.'),
    ('comun.volver',         'comun', 'boton',   'Volver', 'Go back'),
    ('comun.idioma',         'comun', 'etiqueta','Idioma', 'Language'),
    ('comun.idioma.es',      'comun', 'etiqueta','Español', 'Spanish'),
    ('comun.idioma.en',      'comun', 'etiqueta','Inglés', 'English'),
    ('comun.error.accion',   'comun', 'error',   'No se ha podido completar la acción. Inténtalo de nuevo.', 'The action could not be completed. Please try again.'),
    ('comun.error.conexion', 'comun', 'error',   'No hay conexión con el servidor. Comprueba tu conexión e inténtalo de nuevo.', 'Cannot reach the server. Check your connection and try again.'),
    ('comun.error.inesperado','comun','error',   'Ha ocurrido un error inesperado. Inténtalo de nuevo más tarde.', 'Something unexpected went wrong. Please try again later.'),
    ('comun.campo.este',     'comun', 'error',   'Este campo', 'This field'),
    ('comun.campo.obligatorio','comun','error',  'Rellena este campo.', 'Fill in this field.'),
    ('comun.campo.email',    'comun', 'error',   'Escribe un correo válido, por ejemplo nombre@correo.es.', 'Enter a valid email, for example name@mail.com.'),
    ('comun.campo.minimo',   'comun', 'error',   'Escribe al menos {n} caracteres.', 'Enter at least {n} characters.'),
    ('comun.campo.maximo',   'comun', 'error',   'No puede tener más de {n} caracteres.', 'It cannot be longer than {n} characters.'),
    ('comun.campo.formato',  'comun', 'error',   'El formato de «{campo}» no es correcto.', 'The format of “{campo}” is not valid.'),
    ('comun.campo.revisar',  'comun', 'error',   'Revisa este campo.', 'Check this field.'),
    ('comun.fases',          'comun', 'etiqueta','Fases del envío: {resumen}', 'Shipment stages: {resumen}'),
    ('comun.fase.hecha',     'comun', 'estado',  'hecho', 'done'),
    ('comun.fase.pendiente', 'comun', 'estado',  'pendiente', 'pending'),
    ('comun.fase.sin_fecha', 'comun', 'estado',  'Pendiente', 'Pending'),
    ('comun.mapa',           'comun', 'etiqueta','Mapa', 'Map'),
    ('formato.dia_hora',     'comun', 'otro',    'd ''de'' MMMM, HH:mm', 'MMMM d, HH:mm'),
    ('formato.dia',          'comun', 'otro',    'd ''de'' MMMM', 'MMMM d'),
    ('formato.dia_semana',   'comun', 'otro',    'EEEE d ''de'' MMMM', 'EEEE, MMMM d'),
    ('formato.dia_semana_hora','comun','otro',   'EEEE d ''de'' MMMM, HH:mm', 'EEEE, MMMM d, HH:mm'),
    ('formato.fecha_larga',  'comun', 'otro',    'd ''de'' MMMM ''de'' y', 'MMMM d, y'),
    ('formato.fecha_larga_hora','comun','otro',  'd ''de'' MMMM ''de'' y, HH:mm', 'MMMM d, y, HH:mm'),
    ('formato.dia_corto_hora','comun','otro',    'd MMM, HH:mm', 'MMM d, HH:mm'),
    ('formato.dia_corto',    'comun', 'otro',    'd MMM', 'MMM d'),
    ('formato.fecha',        'comun', 'otro',    'dd/MM/yyyy', 'dd/MM/yyyy');

-- Roles y perfil
INSERT INTO t_texto VALUES
    ('rol.direccion',         'comun', 'etiqueta', 'Dirección', 'Management'),
    ('rol.administrador',     'comun', 'etiqueta', 'Administración', 'Administration'),
    ('rol.ventas',            'comun', 'etiqueta', 'Ventas', 'Sales'),
    ('rol.compras',           'comun', 'etiqueta', 'Compras', 'Purchasing'),
    ('rol.contable',          'comun', 'etiqueta', 'Contabilidad', 'Accounting'),
    ('rol.logistica',         'comun', 'etiqueta', 'Logística', 'Logistics'),
    ('rol.repartidor',        'comun', 'etiqueta', 'Repartidor', 'Delivery driver'),
    ('rol.cliente',           'comun', 'etiqueta', 'Cliente', 'Customer'),
    ('rol.empresa',           'comun', 'etiqueta', 'Empresa colaboradora', 'Partner company'),
    ('rol.punto_colaborador', 'comun', 'etiqueta', 'Punto de recogida', 'Pickup point'),
    ('perfil.titulo',         'cuenta', 'titulo',   'Tu perfil', 'Your profile'),
    ('perfil.nombre',         'cuenta', 'etiqueta', 'Nombre', 'Name'),
    ('perfil.tipo',           'cuenta', 'etiqueta', 'Tipo de cuenta', 'Account type'),
    ('perfil.trabajador',     'cuenta', 'etiqueta', 'Trabajador de amaSón', 'amaSón employee'),
    ('perfil.rol',            'cuenta', 'etiqueta', 'Rol', 'Role'),
    ('perfil.departamento',   'cuenta', 'etiqueta', 'Departamento', 'Department'),
    ('perfil.usuario',        'cuenta', 'etiqueta', 'Usuario', 'Username'),
    ('perfil.correo',         'cuenta', 'etiqueta', 'Correo', 'Email'),
    ('perfil.solicitud_punto','cuenta', 'etiqueta', 'Solicitud de punto', 'Pickup point application');

-- Marcos de página (cabecera, menú y pie)
INSERT INTO t_texto VALUES
    ('comun.saltar',               'comun', 'enlace', 'Saltar al contenido', 'Skip to content'),
    ('comun.ir_inicio',            'comun', 'enlace', 'amaSón, ir al inicio', 'amaSón, go to home page'),
    ('comun.ir_inicio_area',       'comun', 'enlace', 'Ir al inicio de mi área', 'Go to my area'),
    ('comun.cerrar_sesion',        'comun', 'boton',  'Cerrar sesión', 'Sign out'),
    ('comun.cerrar_sesion.pregunta','comun','mensaje','¿Quieres cerrar tu sesión en este dispositivo?', 'Do you want to sign out on this device?'),
    ('comun.menu',                 'comun', 'boton',  'Menú', 'Menu'),
    ('comun.menu.cerrar',          'comun', 'boton',  'Cerrar', 'Close'),
    ('comun.menu.principal',       'comun', 'menu',   'Principal', 'Main'),
    ('comun.menu.inicio',          'comun', 'menu',   'Inicio', 'Home'),
    ('comun.menu.productos',       'comun', 'menu',   'Productos', 'Products'),
    ('comun.menu.seguimiento',     'comun', 'menu',   'Seguimiento', 'Tracking'),
    ('comun.menu.puntos',          'comun', 'menu',   'Puntos de recogida', 'Pickup points'),
    ('comun.menu.contacto',        'comun', 'menu',   'Contacto', 'Contact'),
    ('comun.menu.sobre_nosotros',  'comun', 'menu',   'Sobre nosotros', 'About us'),
    ('comun.menu.carrito',         'comun', 'menu',   'Carrito', 'Cart'),
    ('comun.menu.articulos',       'comun', 'menu',   'artículos', 'items'),
    ('comun.menu.mi_area',         'comun', 'menu',   'Mi área', 'My area'),
    ('comun.menu.mi_cuenta',       'comun', 'menu',   'Mi cuenta', 'My account'),
    ('comun.pie.seguir',           'comun', 'enlace', 'Seguir un envío', 'Track a parcel'),
    ('comun.pie.ser_punto',        'comun', 'enlace', 'Quiero ser punto de recogida', 'Become a pickup point'),
    ('comun.pie.privacidad',       'comun', 'enlace', 'Política de privacidad', 'Privacy policy'),
    ('comun.pie.terminos',         'comun', 'enlace', 'Términos y condiciones', 'Terms and conditions'),
    ('comun.pie.lema',             'comun', 'parrafo','amaSón · Paquetería y tienda', 'amaSón · Parcels and shop');

-- Inicio
INSERT INTO t_texto VALUES
    ('inicio.titulo',          'inicio', 'titulo',   '¿Dónde está tu paquete?', 'Where is your parcel?'),
    ('inicio.entrada',         'inicio', 'parrafo',  'Escribe el número de seguimiento que aparece en la confirmación de tu pedido.', 'Enter the tracking number shown in your order confirmation.'),
    ('inicio.numero',          'inicio', 'etiqueta', 'Número de seguimiento', 'Tracking number'),
    ('inicio.seguir',          'inicio', 'boton',    'Seguir envío', 'Track parcel'),
    ('inicio.falta_numero',    'inicio', 'error',    'Escribe el número de seguimiento.', 'Enter the tracking number.'),
    ('inicio.fases',           'inicio', 'etiqueta', 'Las cuatro fases de un envío: en preparación, enviado, en reparto y entregado', 'The four stages of a shipment: being prepared, shipped, out for delivery and delivered'),
    ('inicio.accesos',         'inicio', 'titulo',   'Qué puedes hacer', 'What you can do'),
    ('inicio.punto.titulo',    'inicio', 'titulo',   'Recoger en un punto', 'Collect at a pickup point'),
    ('inicio.punto.texto',     'inicio', 'parrafo',  'Elige una tienda cercana y recoge cuando te venga bien con tu código.', 'Choose a shop near you and collect your parcel with your code whenever it suits you.'),
    ('inicio.tienda.titulo',   'inicio', 'titulo',   'Comprar en la tienda', 'Shop with us'),
    ('inicio.tienda.texto',    'inicio', 'parrafo',  'Cajas, sobres y todo lo necesario para enviar, con el envío incluido en el seguimiento.', 'Boxes, envelopes and everything you need to ship, with delivery included in tracking.'),
    ('inicio.empresas.titulo', 'inicio', 'titulo',   'Para empresas', 'For businesses'),
    ('inicio.empresas.texto',  'inicio', 'parrafo',  'Crea una cuenta de empresa y consulta el estado de todos tus paquetes.', 'Create a business account and check the status of all your parcels.'),
    ('inicio.destacados',      'inicio', 'titulo',   'Lo más vendido', 'Best sellers'),
    ('inicio.ver_productos',   'inicio', 'enlace',   'Ver todos los productos', 'See all products'),
    ('inicio.sin_productos',   'inicio', 'mensaje',  'Todavía no hay productos a la venta.', 'There are no products for sale yet.'),
    ('inicio.escaparate',      'inicio', 'etiqueta', 'Productos de la tienda en una estantería con la forma de la ruta del logo', 'Shop products on a shelf shaped like the route in the logo'),
    ('inicio.devolver.titulo', 'inicio', 'titulo',   'Devolver un pedido', 'Return an order'),
    ('inicio.devolver.texto',  'inicio', 'parrafo',  'Solicítalo en tu cuenta. Se usa el mismo código QR del paquete.', 'Request it from your account. The parcel''s own QR code is used.'),
    ('inicio.categorias',      'inicio', 'titulo',   'Compra por categoría', 'Shop by category'),
    ('producto.valoracion',    'producto', 'etiqueta', '{nota} de 5 en las reseñas', 'Rated {nota} out of 5'),
    ('producto.sin_resenas',   'producto', 'etiqueta', 'Sin reseñas todavía', 'No reviews yet');

-- Seguimiento
INSERT INTO t_texto VALUES
    ('entrega.domicilio',             'comun', 'etiqueta', 'A domicilio', 'Home delivery'),
    ('entrega.punto_recogida',        'comun', 'etiqueta', 'En punto de recogida', 'At a pickup point'),
    ('seguimiento.titulo',            'seguimiento', 'titulo',  'Seguimiento de envíos', 'Parcel tracking'),
    ('seguimiento.buscando',          'seguimiento', 'mensaje', 'Buscando el envío…', 'Looking for the parcel…'),
    ('seguimiento.envio',             'seguimiento', 'etiqueta','Envío {numero}', 'Parcel {numero}'),
    ('seguimiento.aviso.cancelado',   'seguimiento', 'aviso',   'Este envío se canceló y no se va a entregar.', 'This parcel was cancelled and will not be delivered.'),
    ('seguimiento.aviso.devuelto',    'seguimiento', 'aviso',   'Este envío se ha devuelto al remitente.', 'This parcel has been returned to the sender.'),
    ('seguimiento.ultima_ciudad',     'seguimiento', 'etiqueta','Última ciudad', 'Last city'),
    ('seguimiento.llegada',           'seguimiento', 'etiqueta','Llegada prevista', 'Expected arrival'),
    ('seguimiento.hoy_hacia',         'seguimiento', 'etiqueta','Hoy, hacia las {hora}', 'Today, around {hora}'),
    ('seguimiento.entrega_prevista',  'seguimiento', 'etiqueta','Entrega prevista', 'Expected delivery'),
    ('seguimiento.entrega',           'seguimiento', 'etiqueta','Entrega', 'Delivery'),
    ('seguimiento.destinatario',      'seguimiento', 'etiqueta','Destinatario', 'Recipient'),
    ('seguimiento.direccion',         'seguimiento', 'etiqueta','Dirección', 'Address'),
    ('seguimiento.codigo',            'seguimiento', 'etiqueta','Código de recogida', 'Collection code'),
    ('seguimiento.codigo.ayuda',      'seguimiento', 'ayuda',   'Dalo en el punto junto con tu DNI. No lo compartas con nadie más.', 'Show it at the pickup point together with your ID. Do not share it with anyone else.'),
    ('seguimiento.punto',             'seguimiento', 'titulo',  'Punto de recogida', 'Pickup point'),
    ('seguimiento.horario',           'seguimiento', 'etiqueta','Horario: {horario}', 'Opening hours: {horario}'),
    ('seguimiento.mapa',              'seguimiento', 'etiqueta','Mapa con la ubicación del envío', 'Map with the parcel location'),
    ('seguimiento.inicia.antes',      'seguimiento', 'parrafo', 'Si el envío es tuyo,', 'If this parcel is yours,'),
    ('seguimiento.inicia.enlace',     'seguimiento', 'enlace',  'inicia sesión', 'sign in'),
    ('seguimiento.inicia.despues',    'seguimiento', 'parrafo', 'para ver su ubicación exacta y el código de recogida.', 'to see its exact location and the collection code.'),
    ('seguimiento.historial',         'seguimiento', 'titulo',  'Historial', 'History'),
    ('seguimiento.titular.en_preparacion','seguimiento','titulo','Estamos preparando el envío', 'We are preparing your parcel'),
    ('seguimiento.titular.enviado',   'seguimiento', 'titulo',  'En camino', 'On its way'),
    ('seguimiento.titular.enviado_en','seguimiento', 'titulo',  'En camino, ahora en {ciudad}', 'On its way, now in {ciudad}'),
    ('seguimiento.titular.al_punto',  'seguimiento', 'titulo',  'De camino al punto de recogida', 'On its way to the pickup point'),
    ('seguimiento.titular.llega_hoy', 'seguimiento', 'titulo',  'Llega hoy', 'Arriving today'),
    ('seguimiento.titular.en_punto',  'seguimiento', 'titulo',  'Ya puedes recogerlo en el punto', 'Ready to collect at the pickup point'),
    ('seguimiento.titular.recogido',  'seguimiento', 'titulo',  'Recogido', 'Collected'),
    ('seguimiento.titular.cancelado', 'seguimiento', 'titulo',  'Envío cancelado', 'Parcel cancelled'),
    ('seguimiento.titular.devuelto',  'seguimiento', 'titulo',  'Envío devuelto', 'Parcel returned'),
    ('seguimiento.furgoneta',         'seguimiento', 'etiqueta','Furgoneta de reparto', 'Delivery van'),
    ('seguimiento.ultima_ubicacion',  'seguimiento', 'etiqueta','Última ubicación', 'Last location');

-- Puntos de recogida
INSERT INTO t_texto VALUES
    ('comun.buscar',            'comun',  'boton',    'Buscar', 'Search'),
    ('puntos.entrada',          'puntos', 'parrafo',  'Tiendas donde puedes recoger tus paquetes con tu código y tu DNI, en su horario.', 'Shops where you can collect your parcels with your code and ID, during their opening hours.'),
    ('puntos.buscar',           'puntos', 'etiqueta', 'Ciudad o código postal', 'City or postcode'),
    ('puntos.buscar.ejemplo',   'puntos', 'ayuda',    'Madrid o 28013', 'Madrid or 28013'),
    ('puntos.localizando',      'puntos', 'mensaje',  'Localizando…', 'Locating…'),
    ('puntos.cerca',            'puntos', 'boton',    'Cerca de mí', 'Near me'),
    ('puntos.vacio',            'puntos', 'mensaje',  'No hay puntos de recogida en esa zona. Prueba con otra ciudad o con un código postal cercano.', 'There are no pickup points in that area. Try another city or a nearby postcode.'),
    ('puntos.mapa',             'puntos', 'etiqueta', 'Mapa de puntos de recogida', 'Map of pickup points'),
    ('puntos.distancia',        'puntos', 'etiqueta', 'A {km} km', '{km} km away'),
    ('puntos.tienda',           'puntos', 'parrafo',  '¿Tienes una tienda?', 'Do you have a shop?'),
    ('puntos.hazte',            'puntos', 'enlace',   'Hazte punto de recogida', 'Become a pickup point'),
    ('puntos.sin_ubicacion',    'puntos', 'aviso',    'Tu navegador no permite saber tu ubicación. Busca por ciudad o código postal.', 'Your browser cannot share your location. Search by city or postcode.'),
    ('puntos.ubicacion_fallo',  'puntos', 'aviso',    'No hemos podido saber tu ubicación. Busca por ciudad o código postal.', 'We could not get your location. Search by city or postcode.');

-- Contacto, sobre nosotros y páginas de aviso
INSERT INTO t_texto VALUES
    ('contacto.telefono',              'contacto', 'etiqueta', 'Teléfono', 'Phone'),
    ('contacto.oficinas',              'contacto', 'etiqueta', 'Oficinas', 'Offices'),
    ('contacto.antes',                 'contacto', 'titulo',   'Antes de escribirnos', 'Before you write to us'),
    ('contacto.ayuda.seguimiento.antes','contacto','parrafo',  'Para saber dónde está un paquete, usa el', 'To find out where a parcel is, use'),
    ('contacto.ayuda.seguimiento.enlace','contacto','enlace',  'seguimiento de envíos', 'parcel tracking'),
    ('contacto.ayuda.seguimiento.despues','contacto','parrafo',': es más rápido.', ': it is quicker.'),
    ('contacto.ayuda.pedido.antes',    'contacto', 'parrafo',  'Si tienes un problema con un pedido, entra en', 'If you have a problem with an order, go to'),
    ('contacto.ayuda.pedido.enlace',   'contacto', 'enlace',   'tu cuenta', 'your account'),
    ('contacto.ayuda.pedido.despues',  'contacto', 'parrafo',  'y abre una reclamación desde el pedido.', 'and open a claim from the order.'),
    ('contacto.ayuda.punto.antes',     'contacto', 'parrafo',  'Si quieres que tu tienda sea punto de recogida,', 'If you want your shop to be a pickup point,'),
    ('contacto.ayuda.punto.enlace',    'contacto', 'enlace',   'envía la solicitud', 'send an application'),
    ('sobre.titulo',                   'sobre_nosotros', 'titulo',  'Sobre amaSón', 'About amaSón'),
    ('sobre.entrada',                  'sobre_nosotros', 'parrafo', 'Texto pendiente: presentación breve de la empresa.', 'Text pending: a short introduction to the company.'),
    ('sobre.historia.titulo',          'sobre_nosotros', 'titulo',  'Nuestra historia', 'Our story'),
    ('sobre.historia.texto',           'sobre_nosotros', 'parrafo', 'Texto pendiente: cómo y por qué nació amaSón.', 'Text pending: how and why amaSón started.'),
    ('sobre.como.titulo',              'sobre_nosotros', 'titulo',  'Cómo trabajamos', 'How we work'),
    ('sobre.como.texto',               'sobre_nosotros', 'parrafo', 'Texto pendiente: reparto, seguimiento y puntos de recogida.', 'Text pending: delivery, tracking and pickup points.'),
    ('sobre.valores.titulo',           'sobre_nosotros', 'titulo',  'Nuestros valores', 'Our values'),
    ('sobre.valores.texto',            'sobre_nosotros', 'parrafo', 'Texto pendiente: qué es importante para la empresa.', 'Text pending: what matters to the company.'),
    ('sobre.equipo.titulo',            'sobre_nosotros', 'titulo',  'Nuestro equipo', 'Our team'),
    ('sobre.equipo.texto',             'sobre_nosotros', 'parrafo', 'Texto pendiente: departamentos y a qué se dedica cada uno.', 'Text pending: departments and what each one does.'),
    ('sobre.trabaja.titulo',           'sobre_nosotros', 'titulo',  'Trabaje con nosotros', 'Work with us'),
    ('sobre.trabaja.comercio',         'sobre_nosotros', 'parrafo', '¿Tiene un comercio?', 'Do you have a shop?'),
    ('sobre.trabaja.punto',            'sobre_nosotros', 'enlace',  'Solicite ser punto de recogida', 'Apply to be a pickup point'),
    ('sobre.trabaja.empresa',          'sobre_nosotros', 'parrafo', '¿Quiere que repartamos los paquetes de su empresa?', 'Would you like us to deliver your company''s parcels?'),
    ('sobre.trabaja.escribenos',       'sobre_nosotros', 'enlace',  'Escríbanos', 'Write to us'),
    ('proximamente.titulo',            'comun', 'titulo',  'Próximamente', 'Coming soon'),
    ('proximamente.texto',             'comun', 'parrafo', 'Esta sección todavía no está disponible.', 'This section is not available yet.'),
    ('proximamente.reparto',           'comun', 'titulo',  'Mi ruta de hoy', 'My route today'),
    ('comun.volver_inicio',            'comun', 'boton',   'Volver al inicio', 'Back to home page'),
    ('comun.ir_inicio.boton',          'comun', 'boton',   'Ir al inicio', 'Go to home page'),
    ('no_encontrada.titulo',           'comun', 'titulo',  'No encontramos esta página', 'We cannot find this page'),
    ('no_encontrada.texto',            'comun', 'parrafo', 'Puede que el enlace esté mal escrito o que la página ya no exista.', 'The link may be wrong or the page may no longer exist.');

-- Páginas legales: cada una es un texto en HTML sencillo (se muestra saneado por Angular)
INSERT INTO t_texto VALUES
    ('privacidad.contenido', 'privacidad', 'parrafo', '<h1>Política de privacidad</h1>
<p class="secundario">Última actualización: [fecha]. amaSón es una empresa ficticia creada para un proyecto académico.</p>

<h2>1. Responsable</h2>
<p>[Razón social], NIF [NIF], con domicilio en [domicilio]. Correo: [correo]. Teléfono: [teléfono].</p>

<h2>2. A quién se aplica</h2>
<p>A visitantes, clientes, empresas colaboradoras, puntos de recogida y destinatarios. El personal dispone de un aviso propio.</p>

<h2>3. Qué datos tratamos</h2>
<ul>
  <li><strong>Cuenta:</strong> nombre, apellidos, DNI, NIE o CIF, correo, teléfono, direcciones y contraseña, que se guarda cifrada de forma irreversible.</li>
  <li><strong>Compras:</strong> productos, importes, forma y estado del pago, facturas, devoluciones y reseñas.</li>
  <li><strong>Entregas:</strong> nombre, dirección y teléfono del destinatario, seguimiento, DNI de quien recibe y firma.</li>
  <li><strong>Puntos de recogida:</strong> nombre comercial, CIF, contacto, dirección, horario y comisiones.</li>
  <li><strong>Comunicaciones:</strong> correos, peticiones y reclamaciones.</li>
  <li><strong>Uso y seguridad:</strong> accesos, acciones realizadas, errores y dirección IP.</li>
  <li><strong>Ubicación:</strong> solo si pulsa «Cerca de mí» y lo autoriza. Sirve para ordenar los puntos por cercanía y no se guarda en su cuenta.</li>
</ul>
<p>Si una empresa autoriza el cobro en su cuenta bancaria, guardamos el IBAN y la fecha de la autorización hasta que la quita.</p>
<p><strong>No almacenamos los datos de su tarjeta.</strong> Los introduce en la pasarela de Redsys y nosotros conservamos la referencia y el resultado del pago.</p>

<h2>4. De dónde proceden</h2>
<p>De usted o de la empresa que le envía un paquete. En ese caso, recibimos los datos necesarios para entregarlo.</p>

<h2>5. Para qué los usamos y con qué base legal</h2>
<div class="tabla-contenedor">
  <table class="tabla">
    <thead><tr><th scope="col">Finalidad</th><th scope="col">Base legal</th></tr></thead>
    <tbody>
      <tr><td>Gestionar cuentas, pedidos, pagos, entregas y devoluciones</td><td>Ejecución del contrato</td></tr>
      <tr><td>Entregar paquetes de empresas colaboradoras</td><td>Interés legítimo en completar el envío, o encargo de la empresa remitente</td></tr>
      <tr><td>Comprobar la identidad y acreditar la entrega</td><td>Interés legítimo en evitar fraudes y entregas erróneas</td></tr>
      <tr><td>Emitir facturas y atender obligaciones fiscales y de consumo</td><td>Obligación legal</td></tr>
      <tr><td>Tramitar solicitudes de puntos de recogida</td><td>Medidas precontractuales y contrato</td></tr>
      <tr><td>Proteger la aplicación y registrar la actividad</td><td>Interés legítimo en la seguridad</td></tr>
      <tr><td>Mostrar puntos cercanos</td><td>Consentimiento</td></tr>
    </tbody>
  </table>
</div>
<p>No enviamos publicidad, no elaboramos perfiles comerciales ni tomamos decisiones exclusivamente automatizadas que le afecten de forma significativa.</p>
<p>Los datos obligatorios están indicados en los formularios. Sin ellos no podremos crear la cuenta o realizar la entrega.</p>

<h2>6. Quién puede recibirlos</h2>
<ul>
  <li><strong>Puntos de recogida</strong>, para entregar paquetes y recibir devoluciones.</li>
  <li><strong>Empresas remitentes</strong>, para conocer el estado de sus envíos. No ven el código de recogida.</li>
  <li><strong>Redsys y entidades bancarias</strong>, para gestionar los pagos.</li>
  <li><strong>Google (Gmail)</strong>, para enviar y recibir correos.</li>
  <li><strong>OpenStreetMap</strong>, para mostrar mapas y localizar direcciones mediante Nominatim. Al abrir un mapa, recibe su dirección IP.</li>
  <li><strong>OpenRouteService (HeiGIT, Alemania)</strong>, para localizar direcciones y calcular las rutas. Recibe la calle, el portal y el código postal, sin nombres.</li>
  <li><strong>Administraciones, juzgados y fuerzas de seguridad</strong>, cuando la ley lo exija.</li>
</ul>
<p>No vendemos sus datos. La base de datos se aloja en servidores propios.</p>

<h2>7. Transferencias internacionales</h2>
<p>Google y OpenStreetMap pueden tratar datos fuera del Espacio Económico Europeo. En ese caso, se aplicarán decisiones de adecuación, cláusulas contractuales tipo u otra garantía legal.</p>

<h2>8. Cuánto tiempo los conservamos</h2>
<div class="tabla-contenedor">
  <table class="tabla">
    <thead><tr><th scope="col">Datos</th><th scope="col">Plazo orientativo</th></tr></thead>
    <tbody>
      <tr><td>Cuenta</td><td>Mientras esté activa; después, bloqueados hasta que prescriban las responsabilidades</td></tr>
      <tr><td>Pedidos y reclamaciones</td><td>[5 años]</td></tr>
      <tr><td>Facturas y contabilidad</td><td>[6 años]</td></tr>
      <tr><td>DNI del receptor y firma</td><td>[1 año desde la entrega]</td></tr>
      <tr><td>Posiciones de vehículos</td><td>[30 días]</td></tr>
      <tr><td>Registros de actividad</td><td>[1 año]</td></tr>
      <tr><td>Solicitudes de punto rechazadas</td><td>[1 año]</td></tr>
      <tr><td>Correos retenidos de remitentes no aprobados</td><td>[3 meses]</td></tr>
    </tbody>
  </table>
</div>

<h2>9. Sus derechos</h2>
<p>Puede solicitar el acceso, rectificación, supresión, oposición, limitación y portabilidad de sus datos, y retirar su consentimiento en cualquier momento.</p>
<p>Escriba a [correo] indicando qué derecho desea ejercer. Solo pediremos información adicional si hay dudas sobre su identidad. Responderemos en un mes, ampliable en dos más si la solicitud es compleja. También puede reclamar ante la <a href="https://www.aepd.es">Agencia Española de Protección de Datos</a>.</p>

<h2>10. Cookies y almacenamiento</h2>
<p>No usamos cookies de analítica ni publicidad. Guardamos en su navegador solo lo necesario para mantener la sesión, el carrito y el idioma. Los datos de sesión se borran de su navegador al cerrarla.</p>

<h2>11. Seguridad</h2>
<p>Aplicamos permisos por usuario, contraseñas protegidas, límites de intentos de acceso y registros de actividad. Si una brecha supone un alto riesgo para usted, se lo comunicaremos.</p>

<h2>12. Menores</h2>
<p>Para crear una cuenta debe tener al menos 18 años.</p>

<h2>13. Cambios</h2>
<p>Publicaremos aquí cualquier cambio y le avisaremos si es importante.</p>', '<h1>Privacy policy</h1>
<p class="secundario">Last updated: [date]. amaSón is a fictitious company created for an academic project.</p>

<h2>1. Data controller</h2>
<p>[Company name], tax ID [tax ID], registered office at [address]. Email: [email]. Phone: [phone].</p>

<h2>2. Who this applies to</h2>
<p>Visitors, customers, partner companies, pickup points and recipients. Staff have their own notice.</p>

<h2>3. What data we process</h2>
<ul>
  <li><strong>Account:</strong> first name, surnames, ID or tax number, email, phone, addresses and password, which is stored with irreversible encryption.</li>
  <li><strong>Purchases:</strong> products, amounts, payment method and status, invoices, returns and reviews.</li>
  <li><strong>Deliveries:</strong> recipient name, address and phone, tracking, ID of the person receiving the parcel and signature.</li>
  <li><strong>Pickup points:</strong> trading name, tax ID, contact details, address, opening hours and commissions.</li>
  <li><strong>Communications:</strong> emails, requests and claims.</li>
  <li><strong>Use and security:</strong> sign-ins, actions taken, errors and IP address.</li>
  <li><strong>Location:</strong> only if you press “Near me” and allow it. It is used to sort pickup points by distance and is not stored in your account.</li>
</ul>
<p>If a company authorises payment from its bank account, we keep the IBAN and the date of the authorisation until it is removed.</p>
<p><strong>We do not store your card details.</strong> You enter them in the Redsys payment gateway, and we keep the payment reference and result.</p>

<h2>4. Where the data comes from</h2>
<p>From you, or from the company sending you a parcel. In that case we receive the data needed to deliver it.</p>

<h2>5. What we use it for and on what legal basis</h2>
<div class="tabla-contenedor">
  <table class="tabla">
    <thead><tr><th scope="col">Purpose</th><th scope="col">Legal basis</th></tr></thead>
    <tbody>
      <tr><td>Managing accounts, orders, payments, deliveries and returns</td><td>Performance of the contract</td></tr>
      <tr><td>Delivering parcels from partner companies</td><td>Legitimate interest in completing the delivery, or instructions from the sending company</td></tr>
      <tr><td>Checking identity and proving delivery</td><td>Legitimate interest in preventing fraud and wrong deliveries</td></tr>
      <tr><td>Issuing invoices and meeting tax and consumer obligations</td><td>Legal obligation</td></tr>
      <tr><td>Processing pickup point applications</td><td>Pre-contractual steps and contract</td></tr>
      <tr><td>Protecting the application and logging activity</td><td>Legitimate interest in security</td></tr>
      <tr><td>Showing nearby pickup points</td><td>Consent</td></tr>
    </tbody>
  </table>
</div>
<p>We do not send advertising, build marketing profiles or make solely automated decisions that significantly affect you.</p>
<p>Required data is marked in the forms. Without it we cannot create the account or make the delivery.</p>

<h2>6. Who may receive it</h2>
<ul>
  <li><strong>Pickup points</strong>, to hand over parcels and receive returns.</li>
  <li><strong>Sending companies</strong>, to know the status of their parcels. They do not see the collection code.</li>
  <li><strong>Redsys and banks</strong>, to process payments.</li>
  <li><strong>Google (Gmail)</strong>, to send and receive emails.</li>
  <li><strong>OpenStreetMap</strong>, to show maps and find addresses through Nominatim. When you open a map, it receives your IP address.</li>
  <li><strong>OpenRouteService (HeiGIT, Germany)</strong>, to find addresses and work out routes. It receives the street, number and postcode, without names.</li>
  <li><strong>Public authorities, courts and law enforcement</strong>, when required by law.</li>
</ul>
<p>We do not sell your data. The database is hosted on our own servers.</p>

<h2>7. International transfers</h2>
<p>Google and OpenStreetMap may process data outside the European Economic Area. In that case, adequacy decisions, standard contractual clauses or another legal safeguard will apply.</p>

<h2>8. How long we keep it</h2>
<div class="tabla-contenedor">
  <table class="tabla">
    <thead><tr><th scope="col">Data</th><th scope="col">Approximate period</th></tr></thead>
    <tbody>
      <tr><td>Account</td><td>While it is active; afterwards, blocked until any liabilities expire</td></tr>
      <tr><td>Orders and claims</td><td>[5 years]</td></tr>
      <tr><td>Invoices and accounting</td><td>[6 years]</td></tr>
      <tr><td>Recipient ID and signature</td><td>[1 year from delivery]</td></tr>
      <tr><td>Vehicle positions</td><td>[30 days]</td></tr>
      <tr><td>Activity logs</td><td>[1 year]</td></tr>
      <tr><td>Rejected pickup point applications</td><td>[1 year]</td></tr>
      <tr><td>Held emails from unapproved senders</td><td>[3 months]</td></tr>
    </tbody>
  </table>
</div>

<h2>9. Your rights</h2>
<p>You can request access to, rectification, erasure, objection, restriction and portability of your data, and withdraw your consent at any time.</p>
<p>Write to [email] stating which right you want to exercise. We will only ask for more information if there is doubt about your identity. We will reply within one month, which may be extended by two more if the request is complex. You can also complain to the <a href="https://www.aepd.es">Spanish Data Protection Agency</a>.</p>

<h2>10. Cookies and storage</h2>
<p>We do not use analytics or advertising cookies. We only store in your browser what is needed to keep your session, your cart and your language. Session data is deleted from your browser when you sign out.</p>

<h2>11. Security</h2>
<p>We apply per-user permissions, protected passwords, limits on sign-in attempts and activity logs. If a breach poses a high risk to you, we will tell you.</p>

<h2>12. Minors</h2>
<p>You must be at least 18 years old to create an account.</p>

<h2>13. Changes</h2>
<p>We will publish any changes here and let you know if they are important.</p>'),
    ('terminos.contenido', 'terminos', 'parrafo', '<h1>Términos y condiciones</h1>
<p class="secundario">Última actualización: [fecha]. amaSón es una empresa ficticia creada para un proyecto académico.</p>

<h2>A. Condiciones generales</h2>
<h3>1. Titular</h3>
<p>[Razón social], NIF [NIF], [domicilio], [datos registrales], [correo], [teléfono].</p>
<h3>2. Aceptación</h3>
<p>Estas condiciones regulan el uso de la web, la tienda, el reparto y los puntos de recogida. Se aplicará la versión vigente en el momento de cada pedido. El uso de sus datos se explica en la <a href="/privacidad">política de privacidad</a>.</p>
<h3>3. Cuentas</h3>
<p>Debe ser mayor de 18 años y facilitar datos correctos. Custodie su contraseña y avísenos si sospecha de un uso no autorizado. Las cuentas de empresas colaboradoras las crea nuestra oficina.</p>
<h3>4. Uso correcto</h3>
<p>No está permitido suplantar a otras personas, acceder a datos ajenos, alterar el servicio ni publicar reseñas falsas u ofensivas. Podemos suspender una cuenta por incumplimiento grave, informando del motivo siempre que sea posible.</p>

<h2>B. Clientes de la tienda</h2>
<h3>5. Productos y precios</h3>
<p>En la tienda se venden productos propios de amaSón. Antes de pagar verá el precio, los gastos de envío, los impuestos y el total.</p>
<h3>6. Pedidos</h3>
<p>Seleccione los productos, elija la entrega y el pago, revise el resumen y confirme. Recibirá un acuse de recibo. El contrato se formaliza cuando nuestra oficina confirma el pedido. Si no podemos aceptarlo, le devolveremos lo pagado.</p>
<h3>7. Pago</h3>
<p>Puede pagar con tarjeta mediante Redsys o en efectivo cuando se ofrezca esa opción. El pago a plazos, en fecha indicada o fraccionado requiere autorización previa. Si el pago falla, el pedido no se considerará pagado.</p>
<h3>8. Factura</h3>
<p>Se emite tras la entrega. Puede solicitar una copia en [correo].</p>
<h3>9. Entrega</h3>
<ul>
  <li>Zona de reparto: [Comunidad de Madrid].</li>
  <li>Plazo orientativo: [3 días] desde la confirmación. El máximo legal es de 30 días, salvo acuerdo distinto.</li>
  <li>La hora mostrada es una estimación.</li>
  <li>Haremos hasta [2] intentos de entrega.</li>
  <li>En un punto de recogida, dispondrá de [7 días naturales] para retirar el paquete.</li>
  <li>Si no se entrega o recoge, volverá al almacén y contactaremos con usted.</li>
</ul>
<h3>10. Identificación</h3>
<p>Para recibir un paquete deberá facilitar el código de cuatro cifras y el número de DNI, y firmar. No comparta el código con nadie que no vaya a recogerlo. Si los datos no coinciden, no se entregará.</p>
<h3>11. Cancelación</h3>
<p>Puede cancelar sin coste antes de la entrega. Le devolveremos lo pagado por el mismo medio.</p>
<h3>12. Desistimiento</h3>
<p>Si es consumidor, dispone de <strong>14 días naturales desde la recepción</strong> para devolver el producto sin dar explicaciones. Puede hacerlo desde su cuenta, por correo o con el formulario del anexo.</p>
<ul>
  <li>Deberá enviarlo en los 14 días siguientes a su comunicación.</li>
  <li><strong>El coste de la devolución corre por su cuenta</strong>, y se lo mostraremos antes de confirmarla.</li>
  <li>Le reembolsaremos el producto y el envío estándar inicial en un máximo de 14 días. Podemos esperar hasta recibir el producto o una prueba de su envío.</li>
  <li>Puede probar el producto como en una tienda. Un uso mayor puede reducir el reembolso.</li>
  <li>No se aplica a las excepciones legales, como los productos personalizados.</li>
</ul>
<h3>13. Productos defectuosos o equivocados</h3>
<p>Asumiremos los costes de devolución. Los productos nuevos tienen una garantía legal de <strong>tres años</strong>. Puede pedir la reparación o sustitución y, cuando proceda, una rebaja o el reembolso.</p>
<h3>14. Pérdida o daños</h3>
<p>En las compras de nuestra tienda respondemos hasta que usted reciba el producto. Si se pierde o llega dañado, lo sustituiremos o le devolveremos el dinero. Avísenos cuanto antes, si es posible con fotografías.</p>
<h3>15. Reseñas</h3>
<p>Solo puede valorar un producto quien lo haya comprado.</p>

<h2>C. Empresas colaboradoras</h2>
<h3>16. Servicio</h3>
<p>Repartimos los paquetes entregados por la empresa según las tarifas acordadas. La empresa debe facilitar datos correctos, embalar adecuadamente e informar a los destinatarios del uso de sus datos para la entrega.</p>
<h3>17. Límites</h3>
<p>Peso máximo de [30 kg] y medidas máximas de [medidas] por paquete.</p>
<h3>18. Objetos prohibidos</h3>
<p>Mercancías peligrosas, explosivos, armas, drogas, productos ilegales, animales, restos humanos, dinero, joyas y alimentos que requieran frío.</p>
<h3>19. Facturación</h3>
<p>Los servicios se pagan por envío o acumulados hasta el día del mes acordado. El impago puede suspender nuevos envíos, previo aviso.</p>
<h3>20. Responsabilidad</h3>
<p>Los daños visibles deben comunicarse en la entrega y los ocultos, en los 7 días naturales siguientes. Salvo pacto o declaración de valor, se aplicarán los límites de la Ley 15/2009, del contrato de transporte terrestre. No se aplicarán cuando la ley los excluya, como en caso de dolo.</p>

<h2>D. Puntos de recogida</h2>
<h3>21. Alta</h3>
<p>La solicitud queda pendiente hasta que Logística la apruebe o rechace. Enviarla no garantiza la aprobación.</p>
<h3>22. Obligaciones</h3>
<p>El punto debe:</p>
<ul>
  <li>cumplir el horario publicado y custodiar los paquetes;</li>
  <li>comprobar el código y el DNI, y recoger la firma;</li>
  <li>no abrir paquetes ni usar los datos para otros fines;</li>
  <li>aceptar devoluciones y avisar de cualquier incidencia.</li>
</ul>
<h3>23. Comisión</h3>
<p>Será el porcentaje acordado al aprobar el alta: [porcentaje y base de cálculo]. Se pagará [periodicidad] y podrá consultarse en la cuenta.</p>
<h3>24. Baja</h3>
<p>Cualquiera de las partes puede terminar la colaboración avisando con [30 días]. Antes deberán entregarse los paquetes y liquidarse las comisiones pendientes.</p>

<h2>E. Disposiciones finales</h2>
<h3>25. Disponibilidad</h3>
<p>Procuramos que la web funcione siempre, pero puede haber interrupciones por mantenimiento o causas ajenas.</p>
<h3>26. Responsabilidad</h3>
<p>Nada en estas condiciones limita los derechos de los consumidores ni las responsabilidades que la ley no permite excluir.</p>
<h3>27. Propiedad intelectual</h3>
<p>La marca, los textos, el diseño y el software pertenecen a amaSón o a sus licenciantes.</p>
<h3>28. Cambios</h3>
<p>Las modificaciones no afectarán a los pedidos ya realizados.</p>
<h3>29. Reclamaciones</h3>
<p>Puede reclamar en [correo] o [teléfono]. También puede solicitar una hoja de reclamaciones o acudir a los servicios de consumo.</p>
<h3>30. Ley y tribunales</h3>
<p>Se aplica la ley española. Los consumidores pueden acudir a los tribunales de su domicilio. Para empresas y puntos serán competentes los de [Madrid].</p>

<h2>Anexo: formulario de desistimiento</h2>
<div class="formulario-desistimiento">
  <p>A la atención de [razón social], [domicilio], [correo]:</p>
  <p>Le comunico que desisto del contrato de venta del siguiente producto: ______</p>
  <p>Pedido n.º ______, recibido el ______</p>
  <p>Nombre y dirección: ______</p>
  <p>Fecha y firma (solo si se presenta en papel): ______</p>
</div>', '<h1>Terms and conditions</h1>
<p class="secundario">Last updated: [date]. amaSón is a fictitious company created for an academic project.</p>

<h2>A. General terms</h2>
<h3>1. Owner</h3>
<p>[Company name], tax ID [tax ID], [address], [registry details], [email], [phone].</p>
<h3>2. Acceptance</h3>
<p>These terms govern the use of the website, the shop, delivery and pickup points. The version in force at the time of each order applies. How we use your data is explained in the <a href="/privacidad">privacy policy</a>.</p>
<h3>3. Accounts</h3>
<p>You must be over 18 and provide accurate details. Keep your password safe and tell us if you suspect unauthorised use. Partner company accounts are created by our office.</p>
<h3>4. Proper use</h3>
<p>You may not impersonate other people, access other people''s data, disrupt the service or post false or offensive reviews. We may suspend an account for a serious breach, explaining why whenever possible.</p>

<h2>B. Shop customers</h2>
<h3>5. Products and prices</h3>
<p>The shop sells amaSón''s own products. Before paying you will see the price, delivery costs, taxes and the total.</p>
<h3>6. Orders</h3>
<p>Choose your products, delivery and payment, check the summary and confirm. You will receive an acknowledgement. The contract is formed when our office confirms the order. If we cannot accept it, we will refund what you paid.</p>
<h3>7. Payment</h3>
<p>You can pay by card through Redsys, or in cash when that option is offered. Paying in instalments, on a chosen date or in two parts requires prior authorisation. If the payment fails, the order will not be considered paid.</p>
<h3>8. Invoice</h3>
<p>It is issued after delivery. You can ask for a copy at [email].</p>
<h3>9. Delivery</h3>
<ul>
  <li>Delivery area: [Community of Madrid].</li>
  <li>Approximate time: [3 days] from confirmation. The legal maximum is 30 days unless otherwise agreed.</li>
  <li>The time shown is an estimate.</li>
  <li>We will make up to [2] delivery attempts.</li>
  <li>At a pickup point, you will have [7 calendar days] to collect the parcel.</li>
  <li>If it is not delivered or collected, it will go back to the warehouse and we will contact you.</li>
</ul>
<h3>10. Identification</h3>
<p>To receive a parcel you must give the four-digit code and your ID number, and sign. Do not share the code with anyone who is not collecting it. If the details do not match, the parcel will not be handed over.</p>
<h3>11. Cancellation</h3>
<p>You can cancel free of charge before delivery. We will refund what you paid using the same method.</p>
<h3>12. Withdrawal</h3>
<p>If you are a consumer, you have <strong>14 calendar days from receipt</strong> to return the product without giving a reason. You can do it from your account, by email or with the form in the annex.</p>
<ul>
  <li>You must send it within 14 days of telling us.</li>
  <li><strong>You pay the cost of the return</strong>, and we will show it to you before you confirm.</li>
  <li>We will refund the product and the original standard delivery within 14 days. We may wait until we receive the product or proof that you sent it.</li>
  <li>You may try the product as you would in a shop. Greater use may reduce the refund.</li>
  <li>This does not apply to legal exceptions, such as personalised products.</li>
</ul>
<h3>13. Faulty or wrong products</h3>
<p>We will pay the return costs. New products have a legal guarantee of <strong>three years</strong>. You can ask for repair or replacement and, where appropriate, a price reduction or a refund.</p>
<h3>14. Loss or damage</h3>
<p>For purchases from our shop we are responsible until you receive the product. If it is lost or arrives damaged, we will replace it or refund you. Let us know as soon as possible, with photos if you can.</p>
<h3>15. Reviews</h3>
<p>Only people who bought a product can review it.</p>

<h2>C. Partner companies</h2>
<h3>16. Service</h3>
<p>We deliver the parcels the company hands over to us at the agreed rates. The company must provide accurate details, package items properly and tell recipients how their data is used for the delivery.</p>
<h3>17. Limits</h3>
<p>Maximum weight of [30 kg] and maximum size of [dimensions] per parcel.</p>
<h3>18. Prohibited items</h3>
<p>Dangerous goods, explosives, weapons, drugs, illegal products, animals, human remains, money, jewellery and food that needs refrigeration.</p>
<h3>19. Billing</h3>
<p>Services are paid per shipment or accumulated until the agreed day of the month. Non-payment may suspend new shipments, after notice.</p>
<h3>20. Liability</h3>
<p>Visible damage must be reported on delivery and hidden damage within the following 7 calendar days. Unless agreed otherwise or a value is declared, the limits of Spanish Law 15/2009 on land transport contracts apply. They do not apply where the law excludes them, such as in cases of wilful misconduct.</p>

<h2>D. Pickup points</h2>
<h3>21. Joining</h3>
<p>An application stays pending until Logistics approves or rejects it. Sending it does not guarantee approval.</p>
<h3>22. Obligations</h3>
<p>The pickup point must:</p>
<ul>
  <li>keep to its published opening hours and look after the parcels;</li>
  <li>check the code and the ID, and collect the signature;</li>
  <li>not open parcels or use the data for any other purpose;</li>
  <li>accept returns and report any incident.</li>
</ul>
<h3>23. Commission</h3>
<p>It will be the percentage agreed on approval: [percentage and calculation basis]. It will be paid [frequency] and can be checked in the account.</p>
<h3>24. Leaving</h3>
<p>Either party can end the partnership with [30 days''] notice. Before that, parcels must be handed over and pending commissions settled.</p>

<h2>E. Final provisions</h2>
<h3>25. Availability</h3>
<p>We try to keep the website running at all times, but there may be interruptions for maintenance or reasons beyond our control.</p>
<h3>26. Liability</h3>
<p>Nothing in these terms limits consumer rights or liabilities that the law does not allow to be excluded.</p>
<h3>27. Intellectual property</h3>
<p>The brand, texts, design and software belong to amaSón or its licensors.</p>
<h3>28. Changes</h3>
<p>Changes will not affect orders already placed.</p>
<h3>29. Complaints</h3>
<p>You can complain at [email] or [phone]. You can also ask for a complaint form or go to the consumer services.</p>
<h3>30. Law and courts</h3>
<p>Spanish law applies. Consumers may go to the courts where they live. For companies and pickup points, the courts of [Madrid] have jurisdiction.</p>

<h2>Annex: withdrawal form</h2>
<div class="formulario-desistimiento">
  <p>To [company name], [address], [email]:</p>
  <p>I hereby give notice that I withdraw from the contract of sale of the following product: ______</p>
  <p>Order no. ______, received on ______</p>
  <p>Name and address: ______</p>
  <p>Date and signature (only if submitted on paper): ______</p>
</div>');

-- Iniciar sesión y recuperar la contraseña
INSERT INTO t_texto VALUES
    ('comun.enviando',               'comun',  'mensaje',  'Enviando…', 'Sending…'),
    ('comun.actividad.guardando',    'comun',  'mensaje',  'Guardando…', 'Saving…'),
    ('comun.actividad.lento',        'comun',  'mensaje',  'Sigue en marcha: el servidor está tardando más de lo normal. No cierres la página.', 'Still working: the server is taking longer than usual. Do not close the page.'),
    ('comun.guardando',              'comun',  'mensaje',  'Guardando…', 'Saving…'),
    ('acceso.titulo',                'acceso', 'titulo',   'Iniciar sesión', 'Sign in'),
    ('acceso.entrada',               'acceso', 'parrafo',  'Con tu correo o tu nombre de usuario. Al entrar irás a tu área según el tipo de cuenta.', 'With your email or username. After signing in you will go to your area, depending on your account type.'),
    ('acceso.usuario',               'acceso', 'etiqueta', 'Correo o nombre de usuario', 'Email or username'),
    ('acceso.password',              'acceso', 'etiqueta', 'Contraseña', 'Password'),
    ('acceso.entrando',              'acceso', 'mensaje',  'Entrando…', 'Signing in…'),
    ('acceso.entrar',                'acceso', 'boton',    'Entrar', 'Sign in'),
    ('acceso.olvidada',              'acceso', 'enlace',   'He olvidado mi contraseña', 'I forgot my password'),
    ('acceso.sin_cuenta',            'acceso', 'parrafo',  '¿No tienes cuenta?', 'No account yet?'),
    ('acceso.crear_cuenta',          'acceso', 'enlace',   'Crea una', 'Create one'),
    ('acceso.password.letras_numeros','acceso','error',    'Usa letras y números.', 'Use letters and numbers.'),
    ('recuperar.titulo',             'recuperar', 'titulo',  'Recuperar la contraseña', 'Recover your password'),
    ('recuperar.revisa',             'recuperar', 'titulo',  'Revisa tu correo', 'Check your email'),
    ('recuperar.enviado',            'recuperar', 'parrafo', 'Si hay una cuenta con ese correo, te hemos enviado un enlace para crear una contraseña nueva. Caduca en una hora.', 'If there is an account with that email, we have sent you a link to create a new password. It expires in one hour.'),
    ('recuperar.volver',             'recuperar', 'enlace',  'Volver a iniciar sesión', 'Back to sign in'),
    ('recuperar.entrada',            'recuperar', 'parrafo', 'Escribe el correo con el que te registraste y te enviaremos un enlace.', 'Enter the email you signed up with and we will send you a link.'),
    ('recuperar.enviar',             'recuperar', 'boton',   'Enviar enlace', 'Send link'),
    ('recuperar.empleados',          'recuperar', 'ayuda',   'Si eres empleado de amaSón, pide una contraseña nueva a administración.', 'If you work at amaSón, ask administration for a new password.'),
    ('restablecer.titulo',           'recuperar', 'titulo',  'Crear una contraseña nueva', 'Create a new password'),
    ('restablecer.hecho',            'recuperar', 'titulo',  'Contraseña cambiada', 'Password changed'),
    ('restablecer.hecho.texto',      'recuperar', 'parrafo', 'Ya puedes entrar con tu contraseña nueva.', 'You can now sign in with your new password.'),
    ('restablecer.no_valido',        'recuperar', 'error',   'El enlace no es válido. Pide uno nuevo desde', 'The link is not valid. Ask for a new one from'),
    ('restablecer.no_valido.enlace', 'recuperar', 'enlace',  'recuperar la contraseña', 'recover your password'),
    ('restablecer.password',         'recuperar', 'etiqueta','Contraseña nueva', 'New password'),
    ('restablecer.guardar',          'recuperar', 'boton',   'Guardar contraseña', 'Save password');

-- Registro
INSERT INTO t_texto VALUES
    ('comun.otra_pestana',         'comun',    'etiqueta', '(se abre en otra pestaña)', '(opens in a new tab)'),
    ('campo.ciudad',               'comun',    'etiqueta', 'Ciudad', 'City'),
    ('campo.codigo_postal',        'comun',    'etiqueta', 'Código postal', 'Postcode'),
    ('campo.provincia',            'comun',    'etiqueta', 'Provincia', 'Province'),
    ('campo.cif',                  'comun',    'etiqueta', 'CIF', 'Tax ID (CIF)'),
    ('registro.titulo',            'registro', 'titulo',   'Crear una cuenta', 'Create an account'),
    ('registro.listo',             'registro', 'titulo',   'Listo', 'Done'),
    ('registro.que_tipo',          'registro', 'etiqueta', '¿Qué tipo de cuenta necesitas?', 'What kind of account do you need?'),
    ('registro.tipo.particular',   'registro', 'etiqueta', 'Particular', 'Individual'),
    ('registro.tipo.particular.texto','registro','ayuda',  'Compra en la tienda y sigue tus pedidos.', 'Shop with us and track your orders.'),
    ('registro.tipo.empresa',      'registro', 'etiqueta', 'Empresa', 'Business'),
    ('registro.tipo.empresa.texto','registro', 'ayuda',    'Compra en la tienda y consulta los paquetes que repartimos por tu empresa.', 'Shop and check the parcels we deliver for your company.'),
    ('registro.tipo.proveedor',    'registro', 'etiqueta', 'Proveedor', 'Supplier'),
    ('registro.tipo.proveedor.texto','registro','ayuda',   'Vende tus productos en la tienda de amaSón.', 'Sell your products in the amaSón shop.'),
    ('registro.proveedor.aviso',   'registro', 'aviso',    'Creamos la cuenta de tu empresa y enviamos tu solicitud para vender. Cuando la oficina la apruebe, podrás publicar tus productos.', 'We create your business account and send your application to sell. Once the office approves it, you can publish your products.'),
    ('registro.tipo.punto',        'registro', 'etiqueta', 'Punto de recogida', 'Pickup point'),
    ('registro.tipo.punto.texto',  'registro', 'ayuda',    'Tu tienda guarda paquetes y cobra comisión.', 'Your shop keeps parcels and earns a commission.'),
    ('registro.punto.aviso',       'registro', 'aviso',    'Logística revisará tu solicitud. Mientras tanto podrás entrar y ver en qué estado está.', 'Logistics will review your application. Meanwhile you can sign in and check its status.'),
    ('registro.nombre_comercio',   'registro', 'etiqueta', 'Nombre del comercio', 'Shop name'),
    ('registro.direccion_comercio','registro', 'etiqueta', 'Dirección del comercio', 'Shop address'),
    ('registro.horario',           'registro', 'etiqueta', 'Horario', 'Opening hours'),
    ('registro.horario.ayuda',     'registro', 'ayuda',    'Por ejemplo: L-V 9:00-14:00 y 17:00-20:00', 'For example: Mon-Fri 9:00-14:00 and 17:00-20:00'),
    ('registro.password.ayuda',    'registro', 'ayuda',    'Al menos 8 caracteres, con letras y números.', 'At least 8 characters, with letters and numbers.'),
    ('registro.acepto',            'registro', 'etiqueta', 'Acepto que amaSón guarde y use estos datos para gestionar la cuenta y los envíos', 'I agree that amaSón may store and use this data to manage my account and deliveries'),
    ('registro.acepto.falta',      'registro', 'error',    'Para registrarte tienes que aceptar la política de privacidad.', 'To sign up you must accept the privacy policy.'),
    ('registro.enviar_solicitud',  'registro', 'boton',    'Enviar solicitud', 'Send application'),
    ('registro.razon_social',      'registro', 'etiqueta', 'Razón social', 'Company name'),
    ('registro.apellidos',         'registro', 'etiqueta', 'Apellidos', 'Surnames'),
    ('registro.dni',               'registro', 'etiqueta', 'DNI o NIE', 'ID number (DNI or NIE)'),
    ('registro.direccion.ayuda',   'registro', 'ayuda',    'Será tu dirección de envío principal.', 'This will be your main delivery address.'),
    ('registro.creando',           'registro', 'mensaje',  'Creando…', 'Creating…'),
    ('registro.crear',             'registro', 'boton',    'Crear cuenta', 'Create account'),
    ('registro.ya_tienes',         'registro', 'parrafo',  '¿Ya tienes cuenta?', 'Already have an account?'),
    ('registro.inicia',            'registro', 'enlace',   'Inicia sesión', 'Sign in');

-- Mi cuenta e inicio del empleado
INSERT INTO t_texto VALUES
    ('comun.estado',                 'comun',   'etiqueta', 'Estado', 'Status'),
    ('cuenta.hola',                  'cuenta',  'titulo',   'Hola, {nombre}', 'Hello, {nombre}'),
    ('cuenta.accesos',               'cuenta',  'etiqueta', 'Accesos de tu cuenta', 'Account shortcuts'),
    ('cuenta.ir_tienda',             'cuenta',  'enlace',   'Ver la tienda', 'Go to the shop'),
    ('cuenta.punto.pendiente',       'cuenta',  'titulo',   'Tu solicitud está pendiente', 'Your application is pending'),
    ('cuenta.punto.pendiente.texto', 'cuenta',  'parrafo',  'Logística está revisando tu solicitud para ser punto de recogida. Te avisaremos por correo cuando haya respuesta.', 'Logistics is reviewing your pickup point application. We will email you when there is an answer.'),
    ('cuenta.punto.rechazada',       'cuenta',  'titulo',   'Tu solicitud no se ha aprobado', 'Your application has not been approved'),
    ('cuenta.punto.rechazada.texto', 'cuenta',  'parrafo',  'Si quieres saber el motivo o volver a intentarlo,', 'If you want to know why or try again,'),
    ('cuenta.punto.rechazada.enlace','cuenta',  'enlace',   'ponte en contacto con nosotros', 'get in touch with us'),
    ('cuenta.punto.activo',          'cuenta',  'titulo',   'Tu punto de recogida está activo', 'Your pickup point is active'),
    ('cuenta.punto.activo.texto',    'cuenta',  'parrafo',  'Desde tu punto entregas los paquetes, recibes devoluciones, imprimes etiquetas y ves tus comisiones.', 'From your point you hand over parcels, receive returns, print labels and see your commissions.'),
    ('cuenta.envios',                'cuenta',  'titulo',   'Envíos de la empresa', 'Company parcels'),
    ('cuenta.mis_envios',            'cuenta',  'titulo',   'Mis envíos', 'My parcels'),
    ('cuenta.sin_envios',            'cuenta',  'mensaje',  'Todavía no tienes envíos.', 'You have no parcels yet.'),
    ('cuenta.envios.tabla',          'cuenta',  'etiqueta', 'Envíos de tu cuenta', 'Parcels in your account'),
    ('cuenta.col.numero',            'cuenta',  'etiqueta', 'Número', 'Number'),
    ('cuenta.prevista',              'cuenta',  'etiqueta', 'Prevista el {fecha}', 'Expected on {fecha}'),
    ('cuenta.sin_fecha',             'cuenta',  'etiqueta', 'Sin fecha', 'No date'),
    ('empleado.secciones',           'empleado','titulo',   'Tus secciones', 'Your sections'),
    ('empleado.sin_acceso',          'empleado','titulo',   'No tienes acceso a esa sección', 'You do not have access to that section'),
    ('empleado.sin_acceso.texto',    'empleado','parrafo',  'Necesitas el permiso «{permiso}». Pídeselo a administración.', 'You need the “{permiso}” permission. Ask administration for it.'),
    ('empleado.sin_permisos',        'empleado','titulo',   'Todavía no tienes permisos', 'You have no permissions yet'),
    ('empleado.sin_permisos.texto',  'empleado','parrafo',  'Administración tiene que asignarte los permisos de tu puesto. Hasta entonces no podrás usar ninguna sección.', 'Administration has to give you the permissions for your job. Until then you cannot use any section.'),
    ('empleado.permisos',            'empleado','titulo',   'Tus permisos', 'Your permissions'),
    ('empleado.permisos.texto',      'empleado','parrafo',  'Las secciones de cada permiso se irán activando en esta pantalla.', 'The sections for each permission will be enabled on this screen over time.'),
    ('empleado.permisos.tabla',      'empleado','etiqueta', 'Permisos de tu usuario', 'Your user permissions'),
    ('empleado.col.seccion',         'empleado','etiqueta', 'Sección', 'Section'),
    ('empleado.col.modulo',          'empleado','etiqueta', 'Módulo', 'Module'),
    ('empleado.col.nivel',           'empleado','etiqueta', 'Nivel', 'Level'),
    ('nivel.leer',                   'comun',   'etiqueta', 'Consultar', 'View'),
    ('nivel.editar',                 'comun',   'etiqueta', 'Consultar y editar', 'View and edit'),
    ('nivel.total',                  'comun',   'etiqueta', 'Total', 'Full'),
    ('correo.titulo',                'correo',  'titulo',   'Correo', 'Email'),
    ('lista_confianza.titulo',       'lista_confianza', 'titulo', 'Lista de confianza', 'Trusted list'),
    ('mapa_logistica.titulo',        'mapa_logistica',  'titulo', 'Mapa de logística', 'Logistics map');

-- Mapa de logística
INSERT INTO t_texto VALUES
    ('mapa_logistica.dia',                'mapa_logistica', 'etiqueta', 'Día', 'Day'),
    ('mapa_logistica.dia_anterior',       'mapa_logistica', 'boton',    'Día anterior', 'Previous day'),
    ('mapa_logistica.dia_siguiente',      'mapa_logistica', 'boton',    'Día siguiente', 'Next day'),
    ('mapa_logistica.hoy',                'mapa_logistica', 'boton',    'Hoy', 'Today'),
    ('mapa_logistica.solo_mapa',          'mapa_logistica', 'boton',    'Solo mapa', 'Map only'),
    ('mapa_logistica.mostrar_paneles',    'mapa_logistica', 'boton',    'Mostrar paneles', 'Show panels'),
    ('mapa_logistica.ver_todas',          'mapa_logistica', 'boton',    'Ver todas', 'Show all'),
    ('mapa_logistica.resumen',            'mapa_logistica', 'mensaje',  'Rutas: {rutas} (terminadas: {terminadas}, atrasadas: {atrasadas}). Paquetes pendientes: {pendientes}. Entregados: {entregados}.', 'Routes: {rutas} (finished: {terminadas}, overdue: {atrasadas}). Pending parcels: {pendientes}. Delivered: {entregados}.'),
    ('mapa_logistica.directo',            'mapa_logistica', 'mensaje',  'Furgonetas en directo: {n}', 'Vans live: {n}'),
    ('mapa_logistica.atrasada',           'mapa_logistica', 'estado',   'Atrasada, del {fecha}', 'Overdue, from {fecha}'),
    ('mapa_logistica.terminada',          'mapa_logistica', 'estado',   'Terminada', 'Finished'),
    ('mapa_logistica.progreso',           'mapa_logistica', 'etiqueta', '{hechos} de {total} entregados', '{hechos} of {total} delivered'),
    ('mapa_logistica.desvio.una',         'mapa_logistica', 'aviso',    '{repartidor} se ha salido de su ruta. Ver en el mapa', '{repartidor} has gone off route. Show on the map'),
    ('mapa_logistica.desvio.varias',      'mapa_logistica', 'aviso',    '{n} furgonetas fuera de su ruta: {lista}. Ver en el mapa', '{n} vans off route: {lista}. Show on the map'),
    ('mapa_logistica.ficha.domicilio',    'mapa_logistica', 'titulo',   'Entregado a domicilio', 'Delivered to the door'),
    ('mapa_logistica.ficha.punto',        'mapa_logistica', 'titulo',   'Dejado en un punto de recogida', 'Left at a pickup point'),
    ('mapa_logistica.ficha.parada',       'mapa_logistica', 'titulo',   'Parada {n}', 'Stop {n}'),
    ('mapa_logistica.ficha.para',         'mapa_logistica', 'etiqueta', 'Para {destinatario}', 'For {destinatario}'),
    ('mapa_logistica.ficha.paquete',      'mapa_logistica', 'etiqueta', 'Paquete {numero}', 'Parcel {numero}'),
    ('mapa_logistica.ficha.seguimiento',  'mapa_logistica', 'boton',    'Ver seguimiento', 'Show tracking'),
    ('mapa_logistica.ficha.aproximada',   'mapa_logistica', 'mensaje',  'Posición no guardada: es la de la dirección.', 'Position not saved: this is the address.'),
    ('mapa_logistica.ficha.horario',      'mapa_logistica', 'etiqueta', 'Horario: {horario}', 'Opening hours: {horario}'),
    ('mapa_logistica.ficha.telefono',     'mapa_logistica', 'etiqueta', 'Teléfono: {telefono}', 'Phone: {telefono}'),
    ('mapa_logistica.ficha.paquetes',     'mapa_logistica', 'etiqueta', 'Paquetes en el punto: {aqui}. En camino: {camino}.', 'Parcels at the point: {aqui}. On the way: {camino}.'),
    ('mapa.cerrar',                       'comun',          'boton',    'Cerrar', 'Close'),
    ('mapa.siguiente',                    'comun',          'boton',    '{n} de {total}: ver el siguiente', '{n} of {total}: show the next one'),
    ('mapa_logistica.simulador',          'mapa_logistica', 'titulo',   'Simulador de furgonetas', 'Van simulator'),
    ('mapa_logistica.simulador.texto',    'mapa_logistica', 'parrafo',  '{estado}. Mueve las rutas de hoy en curso a {velocidad} km/h, {veces} veces más rápido que la realidad. Avisa si una furgoneta se aleja más de {km} km de su ruta.', '{estado}. It moves today''s routes in progress at {velocidad} km/h, {veces} times faster than real life. It warns if a van goes more than {km} km off its route.'),
    ('mapa_logistica.simulador.en_marcha','mapa_logistica', 'estado',   'En marcha', 'Running'),
    ('mapa_logistica.simulador.parado',   'mapa_logistica', 'estado',   'Parado', 'Stopped'),
    ('mapa_logistica.simulador.parar',    'mapa_logistica', 'boton',    'Parar el simulador', 'Stop the simulator'),
    ('mapa_logistica.simulador.arrancar', 'mapa_logistica', 'boton',    'Poner en marcha el simulador', 'Start the simulator'),
    ('mapa_logistica.mapa',               'mapa_logistica', 'etiqueta', 'Mapa con las furgonetas y sus rutas', 'Map with the vans and their routes'),
    ('mapa_logistica.sin_rutas',          'mapa_logistica', 'mensaje',  'No hay rutas este día.', 'There are no routes on this day.'),
    ('mapa_logistica.ruta',               'mapa_logistica', 'etiqueta', 'Ruta {id}', 'Route {id}'),
    ('mapa_logistica.fuera',              'mapa_logistica', 'titulo',   'Fuera de ruta', 'Off route'),
    ('mapa_logistica.fuera.texto',        'mapa_logistica', 'aviso',    'Está a {km} km del recorrido previsto. Logística ya tiene el aviso.', 'It is {km} km from the planned route. Logistics has already been alerted.'),
    ('mapa_logistica.salio',              'mapa_logistica', 'etiqueta', 'Salió a las {hora}.', 'Left at {hora}.'),
    ('mapa_logistica.volvio',             'mapa_logistica', 'etiqueta', 'Volvió a las {hora}.', 'Returned at {hora}.'),
    ('mapa_logistica.recorrido',          'mapa_logistica', 'etiqueta', 'Recorrido de {km} km.', 'Route of {km} km.'),
    ('mapa_logistica.ultima',             'mapa_logistica', 'etiqueta', 'Última posición a las {hora}.', 'Last position at {hora}.'),
    ('mapa_logistica.ultima.simulada',    'mapa_logistica', 'etiqueta', 'Última posición a las {hora} (simulada).', 'Last position at {hora} (simulated).'),
    ('mapa_logistica.de',                 'mapa_logistica', 'etiqueta', 'De {empresa}', 'From {empresa}'),
    ('mapa_logistica.llegada',            'mapa_logistica', 'etiqueta', 'Llegada prevista hacia las {hora}', 'Expected around {hora}'),
    ('mapa_logistica.iniciar',            'mapa_logistica', 'boton',    'Iniciar ruta', 'Start route'),
    ('mapa_logistica.iniciar.titulo',     'mapa_logistica', 'titulo',   'Iniciar la ruta {id}', 'Start route {id}'),
    ('mapa_logistica.iniciar.mensaje',    'mapa_logistica', 'mensaje',  'La furgoneta {matricula} sale ahora con {repartidor}. La ruta pasa a estar en curso.', 'Van {matricula} leaves now with {repartidor}. The route will be in progress.'),
    ('mapa_logistica.simular_desvio',     'mapa_logistica', 'boton',    'Simular un desvío', 'Simulate a detour'),
    ('mapa_logistica.reiniciar',          'mapa_logistica', 'boton',    'Volver a la salida', 'Back to the start'),
    ('mapa_logistica.vehiculos',          'mapa_logistica', 'titulo',   'Vehículos', 'Vehicles'),
    ('mapa_logistica.vehiculos.tabla',    'mapa_logistica', 'etiqueta', 'Estado de los vehículos', 'Vehicle status'),
    ('mapa_logistica.col.matricula',      'mapa_logistica', 'etiqueta', 'Matrícula', 'Number plate'),
    ('mapa_logistica.col.tipo',           'mapa_logistica', 'etiqueta', 'Tipo', 'Type'),
    ('mapa_logistica.col.capacidad',      'mapa_logistica', 'etiqueta', 'Capacidad', 'Capacity'),
    ('mapa_logistica.marcador',           'mapa_logistica', 'etiqueta', 'Ruta {id}: {matricula}, {repartidor}', 'Route {id}: {matricula}, {repartidor}'),
    ('mapa_logistica.marcador.fuera',     'mapa_logistica', 'etiqueta', 'Ruta {id}: {matricula}, {repartidor} (fuera de ruta)', 'Route {id}: {matricula}, {repartidor} (off route)');

-- Correo: bandeja, escribir y lista de confianza
INSERT INTO t_texto VALUES
    ('comun.campo.opcional',       'comun',  'etiqueta', '(opcional)', '(optional)'),
    ('comun.no_se_ha_podido',      'comun',  'titulo',   'No se ha podido hacer', 'It could not be done'),
    ('formato.hora',               'comun',  'otro',     'HH:mm', 'HH:mm'),
    ('correo.carpetas',            'correo', 'etiqueta', 'Carpetas del correo', 'Mail folders'),
    ('correo.carpeta.entrada',     'correo', 'menu',     'Entrada', 'Inbox'),
    ('correo.carpeta.pendientes',  'correo', 'menu',     'Pendientes', 'Held'),
    ('correo.carpeta.borradores',  'correo', 'menu',     'Borradores', 'Drafts'),
    ('correo.carpeta.enviados',    'correo', 'menu',     'Enviados', 'Sent'),
    ('correo.carpeta.archivados',  'correo', 'menu',     'Archivados', 'Archived'),
    ('correo.carpeta.papelera',    'correo', 'menu',     'Papelera', 'Bin'),
    ('correo.destinatario.pertenece',    'correo', 'etiqueta', 'Pertenece', 'Internal'),
    ('correo.destinatario.en_lista',     'correo', 'etiqueta', 'En la lista', 'On the list'),
    ('correo.destinatario.no_pertenece', 'correo', 'etiqueta', 'No pertenece', 'Not allowed'),
    ('correo.escribir',            'correo', 'boton',    'Escribir correo', 'Write email'),
    ('correo.sin_leer',            'correo', 'etiqueta', 'sin leer', 'unread'),
    ('correo.no_leido',            'correo', 'estado',   'Sin leer', 'Unread'),
    ('correo.sin_cuenta',          'correo', 'mensaje',  'Sin cuenta de correo', 'No email account'),
    ('correo.direccion_externa',   'correo', 'mensaje',  'Desde fuera te escriben a {email}', 'People outside write to you at {email}'),
    ('correo.revisando',           'correo', 'mensaje',  'Revisando…', 'Checking…'),
    ('correo.revisar',             'correo', 'boton',    'Revisar correo nuevo', 'Check for new email'),
    ('correo.inactiva',            'correo', 'titulo',   'Tu cuenta de correo no está activa', 'Your email account is not active'),
    ('correo.inactiva.texto',      'correo', 'aviso',    'Pide a Administración que la active para poder leer y enviar correos.', 'Ask Administration to activate it so you can read and send email.'),
    ('correo.lista',               'correo', 'etiqueta', 'Correos de {carpeta}', 'Emails in {carpeta}'),
    ('correo.vacia',               'correo', 'mensaje',  'No hay correos en {carpeta}.', 'There are no emails in {carpeta}.'),
    ('correo.para_lista',          'correo', 'etiqueta', 'Para: {nombres}', 'To: {nombres}'),
    ('correo.sin_asunto',          'correo', 'etiqueta', '(Sin asunto)', '(No subject)'),
    ('correo.de_fuera',            'correo', 'etiqueta', 'De fuera', 'External'),
    ('correo.de_fuera_amason',     'correo', 'etiqueta', 'De fuera de amaSón', 'From outside amaSón'),
    ('correo.adjunto',             'correo', 'etiqueta', '1 adjunto', '1 attachment'),
    ('correo.adjuntos.n',          'correo', 'etiqueta', '{n} adjuntos', '{n} attachments'),
    ('correo.adjuntos',            'correo', 'titulo',   'Adjuntos', 'Attachments'),
    ('correo.abierto',             'correo', 'etiqueta', 'Correo abierto', 'Open email'),
    ('correo.volver_a',            'correo', 'enlace',   'Volver a {carpeta}', 'Back to {carpeta}'),
    ('correo.de',                  'correo', 'etiqueta', 'De', 'From'),
    ('correo.para',                'correo', 'etiqueta', 'Para', 'To'),
    ('correo.fecha',               'correo', 'etiqueta', 'Fecha', 'Date'),
    ('correo.parecido',            'correo', 'titulo',   'Cuidado: la dirección se parece a la de un compañero', 'Careful: the address looks like a colleague''s'),
    ('correo.parecido.texto',      'correo', 'aviso',    '{email} se parece a {parecido}, que es de amaSón, pero no es la misma. Puede ser un engaño: no respondas con datos ni abras los adjuntos sin confirmarlo antes por otra vía.', '{email} looks like {parecido}, which belongs to amaSón, but it is not the same. It may be a scam: do not reply with data or open attachments until you have checked another way.'),
    ('correo.externo',             'correo', 'titulo',   'Correo de fuera de amaSón', 'Email from outside amaSón'),
    ('correo.externo.texto',       'correo', 'aviso',    'No abras adjuntos ni enlaces que no esperabas.', 'Do not open attachments or links you were not expecting.'),
    ('correo.retenido',            'correo', 'titulo',   'Correo retenido', 'Email held'),
    ('correo.retenido.texto',      'correo', 'aviso',    'El remitente no está aprobado en la lista de confianza (estado: {estado}). Si lo aprueban, el correo pasará a tu Entrada y podrás responder.', 'The sender is not approved on the trusted list (status: {estado}). If they are approved, the email will move to your Inbox and you will be able to reply.'),
    ('correo.descargar',           'correo', 'boton',    'Descargar {nombre}', 'Download {nombre}'),
    ('correo.responder',           'correo', 'boton',    'Responder', 'Reply'),
    ('correo.responder_todos',     'correo', 'boton',    'Responder a todos', 'Reply all'),
    ('correo.archivar',            'correo', 'boton',    'Archivar', 'Archive'),
    ('correo.a_entrada',           'correo', 'boton',    'Mover a la entrada', 'Move to inbox'),
    ('correo.a_papelera',          'correo', 'boton',    'Mover a la papelera', 'Move to bin'),
    ('correo.elige',               'correo', 'mensaje',  'Elige un correo de la lista para leerlo.', 'Choose an email from the list to read it.'),
    ('correo.error.carpeta',       'correo', 'error',    'No se ha podido cargar la carpeta.', 'The folder could not be loaded.'),
    ('correo.error.abrir',         'correo', 'error',    'No se ha podido abrir el correo.', 'The email could not be opened.'),
    ('correo.error.adjunto',       'correo', 'error',    'No se ha podido descargar el adjunto.', 'The attachment could not be downloaded.'),
    ('correo.nuevos',              'correo', 'mensaje',  'Han llegado {n} correos nuevos.', '{n} new emails have arrived.'),
    ('correo.sin_nuevos',          'correo', 'mensaje',  'No hay correo nuevo.', 'No new email.'),
    ('correo.movido',              'correo', 'mensaje',  'Correo movido a {carpeta}.', 'Email moved to {carpeta}.'),
    ('correo.sin_destinatarios',   'correo', 'etiqueta', '(sin destinatarios)', '(no recipients)'),
    ('correo_escribir.no_puedes',        'correo_escribir', 'titulo',   'No puedes escribir correos', 'You cannot write emails'),
    ('correo_escribir.no_puedes.texto',  'correo_escribir', 'aviso',    'Tu cuenta solo permite leer el correo. Si lo necesitas, pide el permiso a tu responsable.', 'Your account can only read email. If you need to write, ask your manager for permission.'),
    ('correo_escribir.descartados',      'correo_escribir', 'titulo',   'Algunos destinatarios no se han guardado en el borrador', 'Some recipients were not saved in the draft'),
    ('correo_escribir.mezcla',           'correo_escribir', 'titulo',   'Mezclas compañeros y contactos de fuera', 'You are mixing colleagues and outside contacts'),
    ('correo_escribir.mezcla.texto',     'correo_escribir', 'mensaje',  'Un correo va solo a cuentas de amaSón o solo a contactos de fuera. Quita unos y escribe otro correo para ellos.', 'An email goes only to amaSón accounts or only to outside contacts. Remove one group and write them another email.'),
    ('correo_escribir.no_se_puede',      'correo_escribir', 'aviso',    '{emails}: no se les puede escribir.', '{emails}: you cannot write to them.'),
    ('correo_escribir.para.ayuda',       'correo_escribir', 'ayuda',    'Escribe el correo o el nombre y pulsa Intro. Puedes poner varios.', 'Type the email or the name and press Enter. You can add several.'),
    ('correo_escribir.destinatarios',    'correo_escribir', 'etiqueta', 'Destinatarios', 'Recipients'),
    ('correo_escribir.quitar',           'correo_escribir', 'boton',    'Quitar', 'Remove'),
    ('correo_escribir.quitar_a',         'correo_escribir', 'etiqueta', 'Quitar {nombre}', 'Remove {nombre}'),
    ('correo_escribir.quitar_adjunto',   'correo_escribir', 'etiqueta', 'Quitar el adjunto {nombre}', 'Remove attachment {nombre}'),
    ('correo_escribir.parecido',         'correo_escribir', 'aviso',    'Se parece a {parecido}, de amaSón. Comprueba que es la dirección correcta.', 'It looks like {parecido}, from amaSón. Check it is the right address.'),
    ('correo_escribir.sugerencias',      'correo_escribir', 'etiqueta', 'Sugerencias', 'Suggestions'),
    ('correo_escribir.asunto',           'correo_escribir', 'etiqueta', 'Asunto', 'Subject'),
    ('correo_escribir.adjuntos.ayuda',   'correo_escribir', 'ayuda',    'Hasta 10 MB por fichero y 20 MB en total.', 'Up to 10 MB per file and 20 MB in total.'),
    ('correo_escribir.subiendo',         'correo_escribir', 'mensaje',  'Subiendo…', 'Uploading…'),
    ('correo_escribir.enviar',           'correo_escribir', 'boton',    'Enviar', 'Send'),
    ('correo_escribir.guardar',          'correo_escribir', 'boton',    'Guardar borrador', 'Save draft'),
    ('correo_escribir.borrar',           'correo_escribir', 'boton',    'Borrar borrador', 'Delete draft'),
    ('correo_escribir.borrador',         'correo_escribir', 'titulo',   'Borrador', 'Draft'),
    ('correo_escribir.cita',             'correo_escribir', 'otro',     'El {fecha}, {nombre} escribió:', 'On {fecha}, {nombre} wrote:'),
    ('correo_escribir.guardado',         'correo_escribir', 'mensaje',  'Borrador guardado.', 'Draft saved.'),
    ('correo_escribir.enviado',          'correo_escribir', 'mensaje',  'Correo enviado.', 'Email sent.'),
    ('correo_escribir.borrado',          'correo_escribir', 'mensaje',  'Borrador borrado.', 'Draft deleted.'),
    ('correo_escribir.error.comprobar',  'correo_escribir', 'error',    'No se han podido comprobar los destinatarios.', 'The recipients could not be checked.'),
    ('correo_escribir.error.guardar',    'correo_escribir', 'error',    'No se ha podido guardar el borrador.', 'The draft could not be saved.'),
    ('correo_escribir.error.grande',     'correo_escribir', 'error',    '{nombres}: cada fichero puede tener como mucho 10 MB.', '{nombres}: each file can be 10 MB at most.'),
    ('correo_escribir.error.adjuntar',   'correo_escribir', 'error',    'No se ha podido adjuntar el fichero.', 'The file could not be attached.'),
    ('correo_escribir.error.quitar_adjunto','correo_escribir','error',  'No se ha podido quitar el adjunto.', 'The attachment could not be removed.'),
    ('correo_escribir.error.sin_destinatarios','correo_escribir','error','Pon al menos un destinatario.', 'Add at least one recipient.'),
    ('correo_escribir.error.quita',      'correo_escribir', 'error',    'Quita a {emails}: no se les puede escribir.', 'Remove {emails}: you cannot write to them.'),
    ('correo_escribir.error.sin_asunto', 'correo_escribir', 'error',    'Escribe un asunto.', 'Write a subject.'),
    ('correo_escribir.error.enviar',     'correo_escribir', 'error',    'No se ha podido enviar el correo.', 'The email could not be sent.'),
    ('correo_escribir.error.borrar',     'correo_escribir', 'error',    'No se ha podido borrar el borrador.', 'The draft could not be deleted.'),
    ('correo_escribir.riesgo.adjunto',   'correo_escribir', 'aviso',    'Lleva un adjunto.', 'It has an attachment.'),
    ('correo_escribir.riesgo.adjuntos',  'correo_escribir', 'aviso',    'Lleva {n} adjuntos.', 'It has {n} attachments.'),
    ('correo_escribir.riesgo.persona',   'correo_escribir', 'aviso',    'También va a una persona de amaSón, que verá las direcciones de fuera.', 'It also goes to one person at amaSón, who will see the external addresses.'),
    ('correo_escribir.riesgo.personas',  'correo_escribir', 'aviso',    'También va a {n} personas de amaSón, que verán las direcciones de fuera.', 'It also goes to {n} people at amaSón, who will see the external addresses.'),
    ('correo_escribir.riesgo.todos',     'correo_escribir', 'aviso',    'Es una respuesta a todos.', 'It is a reply to all.'),
    ('correo_escribir.fuera.titulo',     'correo_escribir', 'titulo',   'Este correo sale de amaSón', 'This email leaves amaSón'),
    ('correo_escribir.fuera.mensaje',    'correo_escribir', 'mensaje',  'Revisa que estas direcciones de fuera son las correctas. Una vez enviado no se puede recuperar.', 'Check these external addresses are correct. Once sent, it cannot be recalled.'),
    ('correo_escribir.fuera.confirmar',  'correo_escribir', 'boton',    'Enviar fuera', 'Send outside'),
    ('correo_escribir.fuera.revisar',    'correo_escribir', 'boton',    'Revisar', 'Review'),
    ('correo_escribir.borrar.titulo',    'correo_escribir', 'titulo',   'Borrar el borrador', 'Delete the draft'),
    ('correo_escribir.borrar.mensaje',   'correo_escribir', 'mensaje',  'Se borra el borrador con sus adjuntos. No se puede deshacer.', 'The draft and its attachments will be deleted. This cannot be undone.'),
    ('lista_confianza.entrada',          'lista_confianza', 'parrafo',  'Direcciones de fuera de amaSón. Solo se puede escribir a las aprobadas, y solo sus correos llegan a la Entrada; los de las pendientes se quedan retenidos hasta que alguien las revisa.', 'Addresses outside amaSón. You can only write to approved ones, and only their emails reach the Inbox; emails from pending ones are held until someone reviews them.'),
    ('lista_confianza.mostrar',          'lista_confianza', 'etiqueta', 'Mostrar', 'Show'),
    ('lista_confianza.filtro.pendiente', 'lista_confianza', 'etiqueta', 'Pendientes de revisar', 'Waiting for review'),
    ('lista_confianza.filtro.aprobado',  'lista_confianza', 'etiqueta', 'Aprobadas', 'Approved'),
    ('lista_confianza.filtro.rechazado', 'lista_confianza', 'etiqueta', 'Rechazadas', 'Rejected'),
    ('lista_confianza.filtro.revocado',  'lista_confianza', 'etiqueta', 'Revocadas', 'Revoked'),
    ('lista_confianza.filtro.todas',     'lista_confianza', 'etiqueta', 'Todas', 'All'),
    ('lista_confianza.nueva',            'lista_confianza', 'titulo',   'Añadir una dirección', 'Add an address'),
    ('lista_confianza.anadir',           'lista_confianza', 'boton',    'Añadir y aprobar', 'Add and approve'),
    ('lista_confianza.vacia',            'lista_confianza', 'mensaje',  'No hay direcciones en este estado.', 'There are no addresses with this status.'),
    ('lista_confianza.origen',           'lista_confianza', 'etiqueta', '{origen}, desde el {fecha}.', '{origen}, since {fecha}.'),
    ('lista_confianza.origen.correo_recibido','lista_confianza','etiqueta','Escribió a la empresa', 'Wrote to the company'),
    ('lista_confianza.origen.punto_recogida', 'lista_confianza','etiqueta','Punto de recogida', 'Pickup point'),
    ('lista_confianza.origen.cliente',   'lista_confianza', 'etiqueta', 'Cliente', 'Customer'),
    ('lista_confianza.origen.manual',    'lista_confianza', 'etiqueta', 'Añadido a mano', 'Added by hand'),
    ('lista_confianza.revisado',         'lista_confianza', 'etiqueta', 'Revisado por {quien} el {fecha}.', 'Reviewed by {quien} on {fecha}.'),
    ('lista_confianza.parecido',         'lista_confianza', 'titulo',   'Se parece a una dirección de amaSón', 'It looks like an amaSón address'),
    ('lista_confianza.parecido.texto',   'lista_confianza', 'aviso',    '{email} se parece a {parecido}, pero no es la misma. Antes de aprobarla, confirma quién es.', '{email} looks like {parecido}, but it is not the same. Before approving it, check who it is.'),
    ('lista_confianza.ver_retenido',     'lista_confianza', 'boton',    'Ver el correo retenido', 'See the held email'),
    ('lista_confianza.ver_retenidos',    'lista_confianza', 'boton',    'Ver los {n} correos retenidos', 'See the {n} held emails'),
    ('lista_confianza.retenido.para',    'lista_confianza', 'etiqueta', 'Para {para}, {fecha}', 'To {para}, {fecha}'),
    ('lista_confianza.aprobado',         'lista_confianza', 'boton',    'Aprobar', 'Approve'),
    ('lista_confianza.rechazado',        'lista_confianza', 'boton',    'Rechazar', 'Reject'),
    ('lista_confianza.revocado',         'lista_confianza', 'boton',    'Revocar', 'Revoke'),
    ('lista_confianza.aprobado.titulo',  'lista_confianza', 'titulo',   'Aprobar {email}', 'Approve {email}'),
    ('lista_confianza.rechazado.titulo', 'lista_confianza', 'titulo',   'Rechazar {email}', 'Reject {email}'),
    ('lista_confianza.revocado.titulo',  'lista_confianza', 'titulo',   'Revocar {email}', 'Revoke {email}'),
    ('lista_confianza.aprobado.mensaje', 'lista_confianza', 'mensaje',  'Se podrá escribir a esta dirección y sus correos llegarán a la Entrada.', 'You will be able to write to this address and its emails will reach the Inbox.'),
    ('lista_confianza.aprobado.mensaje.uno','lista_confianza','mensaje', 'Se podrá escribir a esta dirección y su correo retenido llegará ahora a la Entrada de quien lo recibió.', 'You will be able to write to this address and its held email will now reach the Inbox of whoever received it.'),
    ('lista_confianza.aprobado.mensaje.varios','lista_confianza','mensaje','Se podrá escribir a esta dirección y sus {n} correos retenidos llegarán ahora a la Entrada de quien los recibió.', 'You will be able to write to this address and its {n} held emails will now reach the Inbox of whoever received them.'),
    ('lista_confianza.rechazado.mensaje','lista_confianza', 'mensaje',  'Los correos que envíe se descartarán y no se le podrá escribir.', 'Emails it sends will be discarded and you will not be able to write to it.'),
    ('lista_confianza.rechazado.mensaje.uno','lista_confianza','mensaje','Su correo retenido se descarta y no llegará a nadie. Los correos que envíe después también se descartarán.', 'Its held email is discarded and will not reach anyone. Emails it sends later will also be discarded.'),
    ('lista_confianza.rechazado.mensaje.varios','lista_confianza','mensaje','Sus {n} correos retenidos se descartan y no llegarán a nadie. Los correos que envíe después también se descartarán.', 'Its {n} held emails are discarded and will not reach anyone. Emails it sends later will also be discarded.'),
    ('lista_confianza.revocado.mensaje', 'lista_confianza', 'mensaje',  'Ya no se le podrá escribir y sus correos nuevos se quedarán retenidos.', 'You will no longer be able to write to it and its new emails will be held.'),
    ('lista_confianza.aprobado.hecho',   'lista_confianza', 'mensaje',  '{email}: aprobada.', '{email}: approved.'),
    ('lista_confianza.rechazado.hecho',  'lista_confianza', 'mensaje',  '{email}: rechazada.', '{email}: rejected.'),
    ('lista_confianza.revocado.hecho',   'lista_confianza', 'mensaje',  '{email}: revocada.', '{email}: revoked.'),
    ('lista_confianza.anadida',          'lista_confianza', 'mensaje',  '{email}: añadida y aprobada.', '{email}: added and approved.'),
    ('lista_confianza.alta.intro',       'lista_confianza', 'parrafo',  'Su correo queda aprobado para que pueda escribiros. Si además le eliges un rol, se le crea su cuenta: como cliente entra con este correo; como empleado, con su cuenta @amason.com.', 'Their address is approved so they can write to you. If you also choose a role, their account is created: as a customer they sign in with this address; as an employee, with their @amason.com account.'),
    ('lista_confianza.alta.como',        'lista_confianza', 'etiqueta', 'Darle de alta como', 'Register them as'),
    ('lista_confianza.alta.solo_correo', 'lista_confianza', 'etiqueta', 'Solo contacto, sin cuenta', 'Contact only, no account'),
    ('lista_confianza.alta.cliente',     'lista_confianza', 'etiqueta', 'Cliente', 'Customer'),
    ('lista_confianza.alta.empleado',    'lista_confianza', 'etiqueta', 'Empleado', 'Employee'),
    ('lista_confianza.alta.datos_cliente','lista_confianza','titulo',   'Datos del cliente', 'Customer details'),
    ('lista_confianza.alta.datos_empleado','lista_confianza','titulo',  'Datos del empleado', 'Employee details'),
    ('lista_confianza.alta.tipo',        'lista_confianza', 'etiqueta', 'Tipo de cliente', 'Customer type'),
    ('lista_confianza.alta.particular',  'lista_confianza', 'etiqueta', 'Particular', 'Individual'),
    ('lista_confianza.alta.empresa',     'lista_confianza', 'etiqueta', 'Empresa', 'Company'),
    ('lista_confianza.alta.razon_social','lista_confianza', 'etiqueta', 'Razón social', 'Company name'),
    ('lista_confianza.alta.apellidos',   'lista_confianza', 'etiqueta', 'Apellidos', 'Surname'),
    ('lista_confianza.alta.cif',         'lista_confianza', 'etiqueta', 'CIF', 'Tax ID (CIF)'),
    ('lista_confianza.alta.dni',         'lista_confianza', 'etiqueta', 'DNI o NIE', 'ID number (DNI or NIE)'),
    ('lista_confianza.alta.direccion',   'lista_confianza', 'etiqueta', 'Dirección', 'Address'),
    ('lista_confianza.alta.ciudad',      'lista_confianza', 'etiqueta', 'Ciudad', 'City'),
    ('lista_confianza.alta.cp',          'lista_confianza', 'etiqueta', 'Código postal', 'Postcode'),
    ('lista_confianza.alta.cuenta',      'lista_confianza', 'etiqueta', 'Cuenta amaSón', 'amaSón account'),
    ('lista_confianza.alta.cuenta.ayuda','lista_confianza', 'parrafo',  'Entrará con {cuenta}. Se propone con su nombre y su apellido; puedes cambiarla.', 'They will sign in with {cuenta}. It is suggested from their name and surname; you can change it.'),
    ('lista_confianza.alta.puesto',      'lista_confianza', 'etiqueta', 'Puesto', 'Job title'),
    ('lista_confianza.alta.telefono',    'lista_confianza', 'etiqueta', 'Teléfono', 'Phone'),
    ('lista_confianza.alta.password',    'lista_confianza', 'etiqueta', 'Contraseña provisional', 'Temporary password'),
    ('lista_confianza.alta.password.ayuda','lista_confianza','parrafo', 'Al menos 8 caracteres, con letras y números. Dásela por otro medio: tendrá que cambiarla al entrar.', 'At least 8 characters, with letters and numbers. Give it to them another way: they will have to change it when they sign in.'),
    ('lista_confianza.alta.crear',       'lista_confianza', 'boton',    'Dar de alta y aprobar el correo', 'Register and approve the address'),
    ('lista_confianza.alta.revisa',      'lista_confianza', 'error',    'Revisa los campos marcados.', 'Check the highlighted fields.'),
    ('lista_confianza.alta.intro_rol',   'lista_confianza', 'parrafo',  'Para añadirlo tienes que darle un rol, y se le crea su cuenta a la vez que se aprueba su correo: como cliente entra con este correo; como empleado, con su cuenta @amason.com.', 'To add them you have to give them a role, and their account is created as their address is approved: as a customer they sign in with this address; as an employee, with their @amason.com account.'),
    ('lista_confianza.alta.ya_en_lista', 'lista_confianza', 'parrafo',  'Vale también para quien ya está en la lista porque pidió contacto o se le quitó: queda aprobado y su solicitud deja de estar pendiente.', 'It also works for someone already on the list because they asked to be added or were removed: they are approved and their request is no longer pending.'),
    ('lista_confianza.alta.elige_rol',   'lista_confianza', 'etiqueta', 'Elige un rol…', 'Choose a role…'),
    ('lista_confianza.alta.e.rol',       'lista_confianza', 'error',    'Elige el rol que tendrá: sin rol no se aprueba.', 'Choose the role they will have: without a role they are not approved.'),
    ('lista_confianza.aprobar.titulo',   'lista_confianza', 'titulo',   'Aprobar {email}', 'Approve {email}'),
    ('lista_confianza.aprobar.intro',    'lista_confianza', 'parrafo',  'Aún no tiene cuenta en amaSón. Elige su rol y rellena sus datos: se le da de alta y se aprueba a la vez. Si no le das un rol, no se aprueba.', 'They do not have an amaSón account yet. Choose their role and fill in their details: they are registered and approved at the same time. Without a role, they are not approved.'),
    ('lista_confianza.aprobar.ya_tiene', 'lista_confianza', 'parrafo',  'Ya tiene cuenta en amaSón con el rol {rol}: se aprueba con ese rol.', 'They already have an amaSón account with the role {rol}: they are approved with that role.'),
    ('lista_confianza.aprobar.con_su_rol','lista_confianza','boton',    'Aprobar con este rol', 'Approve with this role'),
    ('lista_confianza.aprobar.volver',   'lista_confianza', 'boton',    'Volver sin aprobar', 'Go back without approving'),
    ('lista_confianza.aprobar.otra_vez', 'lista_confianza', 'boton',    'Volver a aprobar', 'Approve again'),
    ('lista_confianza.rol.boton',        'lista_confianza', 'boton',    'Darle un rol', 'Give them a role'),
    ('lista_confianza.rol.crear',        'lista_confianza', 'boton',    'Darle de alta', 'Register them'),
    ('lista_confianza.rol.titulo',       'lista_confianza', 'titulo',   'Darle un rol a {email}', 'Give {email} a role'),
    ('lista_confianza.rol.intro',        'lista_confianza', 'parrafo',  'Su correo ya está aprobado, pero no tiene cuenta en amaSón (se aprobó cuando se podía añadir solo el correo). Elige su rol y rellena sus datos para darle de alta.', 'Their address is already approved, but they have no amaSón account (it was approved when only the address could be added). Choose their role and fill in their details to register them.'),
    ('lista_confianza.rol.volver',       'lista_confianza', 'boton',    'Volver sin darle rol', 'Go back without a role'),
    ('lista_confianza.aprobar.sin_permiso','lista_confianza','error',   'Para aprobarlo hay que darle un rol, y necesitas el permiso de editar clientes o empleados.', 'To approve them you have to give them a role, and you need permission to edit customers or employees.'),
    ('lista_confianza.alta.hecho_cliente','lista_confianza','mensaje',  '{email}: correo aprobado y cuenta de cliente creada. Tendrá que cambiar la contraseña al entrar.', '{email}: address approved and customer account created. They will have to change the password when they sign in.'),
    ('lista_confianza.alta.hecho_empleado','lista_confianza','mensaje', '{email}: correo aprobado. Su cuenta de empleado es {cuenta}; tendrá que cambiar la contraseña al entrar.', '{email}: address approved. Their employee account is {cuenta}; they will have to change the password when they sign in.'),
    ('lista_confianza.alta.e.email',     'lista_confianza', 'error',    'Escribe un correo válido, como nombre@dominio.com.', 'Enter a valid email address, such as name@domain.com.'),
    ('lista_confianza.alta.e.interno',   'lista_confianza', 'error',    'Las cuentas @amason.com son internas: no van en la lista de confianza.', '@amason.com accounts are internal: they do not go on the trusted list.'),
    ('lista_confianza.alta.e.obligatorio','lista_confianza','error',    'Este campo es obligatorio.', 'This field is required.'),
    ('lista_confianza.alta.e.telefono',  'lista_confianza', 'error',    'Escribe solo números (de 9 a 15), con el prefijo si hace falta.', 'Use digits only (9 to 15), with the country code if needed.'),
    ('lista_confianza.alta.e.cif',       'lista_confianza', 'error',    'El CIF no es válido: una letra, 7 números y un carácter de control.', 'The CIF is not valid: a letter, 7 digits and a check character.'),
    ('lista_confianza.alta.e.dni',       'lista_confianza', 'error',    'El DNI o NIE no es válido. Revisa los números y la letra.', 'The DNI or NIE is not valid. Check the numbers and the letter.'),
    ('lista_confianza.alta.e.cp',        'lista_confianza', 'error',    'El código postal tiene 5 números.', 'The postcode has 5 digits.'),
    ('lista_confianza.alta.e.cuenta',    'lista_confianza', 'error',    'Solo letras sin acentos, números, puntos, guiones y guiones bajos.', 'Only letters without accents, numbers, dots, hyphens and underscores.'),
    ('lista_confianza.entregar_a',       'lista_confianza', 'etiqueta', 'Entregar a', 'Deliver to'),
    ('lista_confianza.entregar',         'lista_confianza', 'boton',    'Entregar', 'Deliver'),
    ('lista_confianza.entregado',        'lista_confianza', 'mensaje',  'Correo entregado a {nombre}.', 'Email delivered to {nombre}.'),
    ('lista_confianza.error.cargar',     'lista_confianza', 'error',    'No se ha podido cargar la lista.', 'The list could not be loaded.'),
    ('lista_confianza.error.sin_email',  'lista_confianza', 'error',    'Escribe el correo que quieres añadir.', 'Type the email you want to add.');

-- Títulos de las páginas (pestaña del navegador)
INSERT INTO t_texto VALUES
    ('titulo.seguimiento',      'seguimiento',     'titulo', 'Seguimiento', 'Tracking'),
    ('titulo.puntos',           'puntos',          'titulo', 'Puntos de recogida', 'Pickup points'),
    ('titulo.contacto',         'contacto',        'titulo', 'Contacto', 'Contact'),
    ('titulo.sobre_nosotros',   'sobre_nosotros',  'titulo', 'Sobre nosotros', 'About us'),
    ('titulo.privacidad',       'privacidad',      'titulo', 'Política de privacidad', 'Privacy policy'),
    ('titulo.terminos',         'terminos',        'titulo', 'Términos y condiciones', 'Terms and conditions'),
    ('titulo.acceso',           'acceso',          'titulo', 'Iniciar sesión', 'Sign in'),
    ('titulo.registro',         'registro',        'titulo', 'Crear cuenta', 'Create account'),
    ('titulo.recuperar',        'recuperar',       'titulo', 'Recuperar contraseña', 'Recover password'),
    ('titulo.restablecer',      'recuperar',       'titulo', 'Nueva contraseña', 'New password'),
    ('titulo.cuenta',           'cuenta',          'titulo', 'Mi cuenta', 'My account'),
    ('titulo.mis_pedidos',      'mis_pedidos',     'titulo', 'Mis pedidos', 'My orders'),
    ('titulo.productos',        'productos',       'titulo', 'Productos', 'Products'),
    ('titulo.producto',         'producto',        'titulo', 'Producto', 'Product'),
    ('titulo.carrito',          'carrito',         'titulo', 'Carrito', 'Cart'),
    ('titulo.pedido',           'pedido',          'titulo', 'Finalizar pedido', 'Checkout'),
    ('titulo.pedido_resultado', 'pedido_resultado','titulo', 'Resultado del pago', 'Payment result'),
    ('titulo.empleado',         'empleado',        'titulo', 'Área de empleado', 'Staff area'),
    ('titulo.reparto',          'empleado',        'titulo', 'Reparto', 'Delivery');

-- Tienda: catálogo, ficha y carrito
INSERT INTO t_texto VALUES
    ('contacto.mensaje',             'contacto',  'etiqueta', 'Mensaje', 'Message'),
    ('productos.titulo',             'productos', 'titulo',   'Tienda', 'Shop'),
    ('productos.buscar',             'productos', 'etiqueta', 'Buscar productos', 'Search products'),
    ('productos.filtros',            'productos', 'etiqueta', 'Filtros', 'Filters'),
    ('productos.categorias',         'productos', 'titulo',   'Categorías', 'Categories'),
    ('productos.todas',              'productos', 'menu',     'Todas', 'All'),
    ('productos.precio',             'productos', 'etiqueta', 'Precio con IVA (€)', 'Price incl. VAT (€)'),
    ('productos.desde',              'productos', 'etiqueta', 'Desde', 'From'),
    ('productos.hasta',              'productos', 'etiqueta', 'Hasta', 'To'),
    ('productos.aplicar',            'productos', 'boton',    'Aplicar precio', 'Apply price'),
    ('productos.solo_disponibles',   'productos', 'etiqueta', 'Solo con stock', 'In stock only'),
    ('productos.uno',                'productos', 'mensaje',  '1 producto', '1 product'),
    ('productos.total',              'productos', 'mensaje',  '{n} productos', '{n} products'),
    ('productos.ordenar',            'productos', 'etiqueta', 'Ordenar por', 'Sort by'),
    ('productos.orden.nombre',       'productos', 'etiqueta', 'Nombre', 'Name'),
    ('productos.orden.precio_asc',   'productos', 'etiqueta', 'Precio: de menor a mayor', 'Price: low to high'),
    ('productos.orden.precio_desc',  'productos', 'etiqueta', 'Precio: de mayor a menor', 'Price: high to low'),
    ('productos.orden.valoracion',   'productos', 'etiqueta', 'Mejor valorados', 'Top rated'),
    ('productos.orden.vendidos',     'productos', 'etiqueta', 'Más vendidos', 'Best sellers'),
    ('productos.vacio',              'productos', 'mensaje',  'No hay productos con estos filtros.', 'No products match these filters.'),
    ('productos.quitar_filtros',     'productos', 'boton',    'Quitar los filtros', 'Clear filters'),
    ('productos.paginas',            'productos', 'etiqueta', 'Páginas de resultados', 'Result pages'),
    ('productos.anterior',           'productos', 'boton',    'Anterior', 'Previous'),
    ('productos.siguiente',          'productos', 'boton',    'Siguiente', 'Next'),
    ('productos.pagina',             'productos', 'etiqueta', 'Página {n} de {total}', 'Page {n} of {total}'),
    ('producto.resena',              'producto',  'etiqueta', '1 reseña', '1 review'),
    ('producto.resenas',             'producto',  'etiqueta', '{n} reseñas', '{n} reviews'),
    ('producto.anadir',              'producto',  'boton',    'Añadir al carrito', 'Add to cart'),
    ('producto.anadiendo',           'producto',  'mensaje',  'Añadiendo…', 'Adding…'),
    ('producto.anadido',             'producto',  'mensaje',  'Añadido al carrito', 'Added to cart'),
    ('producto.ir_carrito',          'producto',  'enlace',   'Ver el carrito', 'View cart'),
    ('producto.volver',              'producto',  'enlace',   'Volver a la tienda', 'Back to the shop'),
    ('producto.fotos',               'producto',  'etiqueta', 'Fotos del producto', 'Product photos'),
    ('producto.foto',                'producto',  'etiqueta', 'Ver la foto {n}', 'See photo {n}'),
    ('producto.iva_incluido',        'producto',  'etiqueta', 'IVA incluido', 'VAT included'),
    ('producto.quedan',              'producto',  'aviso',    'Quedan {n} unidades.', '{n} left in stock.'),
    ('producto.cantidad',            'producto',  'etiqueta', 'Cantidad', 'Quantity'),
    ('producto.referencia',          'producto',  'etiqueta', 'Referencia', 'Reference'),
    ('producto.peso',                'producto',  'etiqueta', 'Peso', 'Weight'),
    ('producto.medidas',             'producto',  'etiqueta', 'Medidas', 'Dimensions'),
    ('producto.fragil',              'producto',  'etiqueta', 'Frágil', 'Fragile'),
    ('producto.fragil.si',           'producto',  'etiqueta', 'Sí, se envía con cuidado', 'Yes, it is shipped with care'),
    ('producto.resenas.titulo',      'producto',  'titulo',   'Reseñas', 'Reviews'),
    ('producto.tu_resena',           'producto',  'etiqueta', 'Tu reseña', 'Your review'),
    ('producto.cambiar_resena',      'producto',  'etiqueta', 'Cambiar tu reseña', 'Change your review'),
    ('producto.puntos',              'producto',  'etiqueta', '{n} de 5', '{n} out of 5'),
    ('producto.comentario',          'producto',  'etiqueta', 'Comentario', 'Comment'),
    ('producto.publicar',            'producto',  'boton',    'Publicar reseña', 'Post review'),
    ('producto.resena.sesion',       'producto',  'ayuda',    'Para valorar un producto, inicia sesión cuando lo hayas recibido.', 'To review a product, sign in once you have received it.'),
    ('producto.tuya',                'producto',  'etiqueta', 'la tuya', 'yours'),
    ('producto.sin_resenas.largo',   'producto',  'mensaje',  'Todavía nadie ha valorado este producto.', 'Nobody has reviewed this product yet.'),
    ('producto.similares',           'producto',  'titulo',   'Productos parecidos', 'Similar products'),
    ('productos.valoracion',         'productos', 'etiqueta', 'Valoración', 'Rating'),
    ('productos.valoracion.todas',   'productos', 'etiqueta', 'Cualquiera', 'Any'),
    ('productos.valoracion.desde',   'productos', 'etiqueta', '{n} o más de 5', '{n} or more out of 5'),
    ('producto.como_llega',          'producto',  'titulo',   'Cómo te llega', 'Delivery'),
    ('producto.entrega_dias',        'producto',  'ayuda',    'Entrega prevista en {n} días. Podrás seguir el paquete desde tu cuenta.', 'Estimated delivery in {n} days. You can track the parcel from your account.'),
    ('producto.caracteristicas',     'producto',  'titulo',   'Características', 'Details'),
    ('producto.anadir_tambien',      'producto',  'etiqueta', 'Añadir también', 'Add too'),
    ('producto.anadir_marcados',     'producto',  'boton',    'Añadir los marcados ({n})', 'Add selected ({n})'),
    ('producto.suman',               'producto',  'etiqueta', 'Suman {importe}', 'Total {importe}'),
    ('carrito.titulo',               'carrito',   'titulo',   'Carrito', 'Cart'),
    ('carrito.vacio',                'carrito',   'mensaje',  'Tu carrito está vacío.', 'Your cart is empty.'),
    ('carrito.lineas',               'carrito',   'etiqueta', 'Productos del carrito', 'Products in the cart'),
    ('carrito.precio_unidad',        'carrito',   'etiqueta', '{precio} la unidad', '{precio} each'),
    ('carrito.comprar_ahora',        'carrito',   'etiqueta', 'Comprar ahora', 'Buy now'),
    ('carrito.menos',                'carrito',   'etiqueta', 'Una unidad menos de {nombre}', 'One less {nombre}'),
    ('carrito.mas',                  'carrito',   'etiqueta', 'Una unidad más de {nombre}', 'One more {nombre}'),
    ('carrito.unidades',             'carrito',   'etiqueta', '{n} unidades', '{n} units'),
    ('carrito.quitar',               'carrito',   'boton',    'Quitar', 'Remove'),
    ('carrito.aviso.no_se_vende',    'carrito',   'aviso',    'Este producto ya no se vende.', 'This product is no longer sold.'),
    ('carrito.aviso.agotado',        'carrito',   'aviso',    'Agotado: quítalo o deja de marcarlo para comprar lo demás.', 'Out of stock: remove it or untick it to buy the rest.'),
    ('carrito.aviso.faltan',         'carrito',   'aviso',    'Solo quedan {n} unidades.', 'Only {n} left.'),
    ('carrito.resumen',              'carrito',   'etiqueta', 'Resumen del pedido', 'Order summary'),
    ('carrito.entrega',              'carrito',   'etiqueta', 'Entrega', 'Delivery'),
    ('carrito.entrega.domicilio',    'carrito',   'etiqueta', 'A domicilio', 'Home delivery'),
    ('carrito.entrega.punto_recogida','carrito',  'etiqueta', 'En un punto de recogida', 'At a pickup point'),
    ('carrito.subtotal',             'carrito',   'etiqueta', 'Productos (sin IVA)', 'Products (excl. VAT)'),
    ('carrito.envio',                'carrito',   'etiqueta', 'Envío (sin IVA)', 'Delivery (excl. VAT)'),
    ('carrito.iva',                  'carrito',   'etiqueta', 'IVA', 'VAT'),
    ('carrito.total',                'carrito',   'etiqueta', 'Total', 'Total'),
    ('carrito.no_se_puede',          'carrito',   'aviso',    'Marca algún producto y revisa los avisos para poder seguir.', 'Tick a product and check the warnings to continue.'),
    ('carrito.tramitar',             'carrito',   'boton',    'Tramitar pedido', 'Go to checkout'),
    ('carrito.sesion',               'carrito',   'ayuda',    'Para comprar te pediremos que inicies sesión. Tu carrito se guarda.', 'You will be asked to sign in to buy. Your cart is kept.'),
    ('carrito.solo_clientes',        'carrito',   'error',    'Solo las cuentas de cliente pueden comprar en la tienda.', 'Only customer accounts can buy in the shop.'),
    -- Finalizar pedido y resultado del pago
    ('pedido.titulo',                'pedido',    'titulo',   'Finalizar pedido', 'Checkout'),
    ('pedido.vacio',                 'pedido',    'mensaje',  'No hay productos marcados para comprar.', 'There are no products ticked to buy.'),
    ('pedido.volver_carrito',        'pedido',    'enlace',   'Volver al carrito', 'Back to the cart'),
    ('pedido.entrega',               'pedido',    'titulo',   '1. Entrega', '1. Delivery'),
    ('pedido.principal',             'pedido',    'etiqueta', 'principal', 'main'),
    ('pedido.otra_direccion',        'pedido',    'etiqueta', 'Otra dirección', 'Another address'),
    ('pedido.guardar_direccion',     'pedido',    'etiqueta', 'Guardar esta dirección en mi cuenta', 'Save this address in my account'),
    ('pedido.sin_puntos',            'pedido',    'mensaje',  'No hay puntos de recogida con esa búsqueda.', 'No pickup points match that search.'),
    ('pedido.destinatario',          'pedido',    'titulo',   '2. Quién lo recibe', '2. Recipient'),
    ('pedido.pago',                  'pedido',    'titulo',   '3. Pago', '3. Payment'),
    ('pedido.forma.tarjeta',         'pedido',    'etiqueta', 'Tarjeta', 'Card'),
    ('pedido.forma.tarjeta.texto',   'pedido',    'ayuda',    'Pagas ahora en la pasarela segura del banco.', 'Pay now on the bank''s secure gateway.'),
    ('pedido.forma.efectivo',        'pedido',    'etiqueta', 'Al recibirlo', 'On delivery'),
    ('pedido.forma.efectivo.texto',  'pedido',    'ayuda',    'Pagas en efectivo cuando te lo entregamos.', 'Pay in cash when we deliver it.'),
    ('pedido.forma.plazos',          'pedido',    'etiqueta', 'A plazos', 'In instalments'),
    ('pedido.forma.plazos.texto',    'pedido',    'ayuda',    'En 2, 3 o 6 pagos mensuales con tarjeta. El primero, ahora.', 'In 2, 3 or 6 monthly card payments. The first one now.'),
    ('pedido.forma.fecha_indicada',  'pedido',    'etiqueta', 'En una fecha', 'On a date'),
    ('pedido.forma.fecha_indicada.texto','pedido','ayuda',    'Pagas todo el día que elijas, como mucho dentro de 30 días.', 'Pay everything on the day you choose, at most 30 days from now.'),
    ('pedido.forma.fraccionado',     'pedido',    'etiqueta', 'Mitad y mitad', 'Half and half'),
    ('pedido.forma.fraccionado.texto','pedido',   'ayuda',    'La mitad con tarjeta ahora y la otra mitad al recibirlo.', 'Half by card now and the other half on delivery.'),
    ('pedido.plazos',                'pedido',    'etiqueta', 'Número de plazos', 'Number of instalments'),
    ('pedido.plazos.n',              'pedido',    'etiqueta', '{n} plazos de unos {importe}', '{n} instalments of about {importe}'),
    ('pedido.fecha_pago',            'pedido',    'etiqueta', 'Día del pago', 'Payment date'),
    ('pedido.resumen',               'pedido',    'titulo',   'Tu pedido', 'Your order'),
    ('pedido.ahora',                 'pedido',    'parrafo',  'Ahora se cobran {importe} con tarjeta.', '{importe} will be charged to your card now.'),
    ('pedido.confirmar',             'pedido',    'boton',    'Confirmar pedido', 'Place order'),
    ('pedido.confirmar_pagar',       'pedido',    'boton',    'Confirmar y pagar', 'Place order and pay'),
    ('pedido.acepto',                'pedido',    'ayuda',    'Al confirmar aceptas los', 'By confirming you accept the'),
    ('pedido.falta.direccion',       'pedido',    'error',    'Completa la dirección de entrega (el código postal tiene 5 cifras).', 'Complete the delivery address (the postcode has 5 digits).'),
    ('pedido.falta.punto',           'pedido',    'error',    'Elige un punto de recogida.', 'Choose a pickup point.'),
    ('pedido.falta.nombre',          'pedido',    'error',    'Escribe el nombre de quien lo recibe.', 'Enter the recipient''s name.'),
    ('pedido.falta.pago',            'pedido',    'error',    'Elige cómo quieres pagar.', 'Choose how you want to pay.'),
    ('pedido.falta.fecha',           'pedido',    'error',    'Elige un día de pago entre mañana y dentro de 30 días.', 'Choose a payment date between tomorrow and 30 days from now.'),
    ('pedido_resultado.titulo',      'pedido_resultado', 'titulo',  'Resultado del pago', 'Payment result'),
    ('pedido_resultado.ok',          'pedido_resultado', 'titulo',  'Pago hecho', 'Payment completed'),
    ('pedido_resultado.ok.texto',    'pedido_resultado', 'mensaje', 'Hemos recibido tu pedido n.º {n}. Te avisaremos cuando salga.', 'We have received your order no. {n}. We will let you know when it ships.'),
    ('pedido_resultado.ko',          'pedido_resultado', 'titulo',  'El banco no ha aceptado el pago', 'The bank did not accept the payment'),
    ('pedido_resultado.ko.texto',    'pedido_resultado', 'mensaje', 'El pedido está guardado: puedes volver a intentarlo desde Mis pedidos.', 'Your order is saved: you can try again from My orders.'),
    ('pedido_resultado.ver',         'pedido_resultado', 'enlace',  'Ver el pedido', 'View the order'),
    ('pedido_resultado.seguir',      'pedido_resultado', 'enlace',  'Seguir comprando', 'Keep shopping'),
    -- Mis pedidos
    ('mis_pedidos.titulo',           'mis_pedidos', 'titulo',   'Mis pedidos', 'My orders'),
    ('mis_pedidos.creado',           'mis_pedidos', 'mensaje',  'Pedido hecho. Te avisaremos cuando salga.', 'Order placed. We will let you know when it ships.'),
    ('mis_pedidos.lista',            'mis_pedidos', 'etiqueta', 'Tus pedidos', 'Your orders'),
    ('mis_pedidos.vacio',            'mis_pedidos', 'mensaje',  'Todavía no has hecho ningún pedido.', 'You have not placed any orders yet.'),
    ('mis_pedidos.numero',           'mis_pedidos', 'etiqueta', 'Pedido n.º {n}', 'Order no. {n}'),
    ('mis_pedidos.articulo',         'mis_pedidos', 'etiqueta', '1 artículo', '1 item'),
    ('mis_pedidos.articulos',        'mis_pedidos', 'etiqueta', '{n} artículos', '{n} items'),
    ('mis_pedidos.detalle',          'mis_pedidos', 'etiqueta', 'Pedido abierto', 'Open order'),
    ('mis_pedidos.volver',           'mis_pedidos', 'enlace',   'Volver a mis pedidos', 'Back to my orders'),
    ('mis_pedidos.elige',            'mis_pedidos', 'mensaje',  'Elige un pedido para ver el detalle.', 'Choose an order to see the details.'),
    ('mis_pedidos.pagar',            'mis_pedidos', 'boton',    'Pagar con tarjeta', 'Pay by card'),
    ('mis_pedidos.pagar_importe',    'mis_pedidos', 'boton',    'Pagar {importe} con tarjeta', 'Pay {importe} by card'),
    ('mis_pedidos.cancelar',         'mis_pedidos', 'boton',    'Cancelar el pedido', 'Cancel the order'),
    ('mis_pedidos.no_cancelar',      'mis_pedidos', 'boton',    'No cancelar', 'Keep the order'),
    ('mis_pedidos.cancelar.titulo',  'mis_pedidos', 'titulo',   '¿Cancelar el pedido n.º {n}?', 'Cancel order no. {n}?'),
    ('mis_pedidos.cancelar.mensaje', 'mis_pedidos', 'mensaje',  'El pedido no se enviará. No se puede deshacer.', 'The order will not be shipped. This cannot be undone.'),
    ('mis_pedidos.cancelar.devolucion','mis_pedidos','mensaje', 'El pedido no se enviará y te devolveremos lo pagado en la misma tarjeta. No se puede deshacer.', 'The order will not be shipped and we will refund what you paid to the same card. This cannot be undone.'),
    ('mis_pedidos.cancelado',        'mis_pedidos', 'mensaje',  'Pedido n.º {n} cancelado.', 'Order no. {n} cancelled.'),
    ('mis_pedidos.productos',        'mis_pedidos', 'titulo',   'Productos', 'Products'),
    ('mis_pedidos.importe',          'mis_pedidos', 'etiqueta', 'Importe', 'Amount'),
    ('mis_pedidos.envio',            'mis_pedidos', 'titulo',   'Envío', 'Delivery'),
    ('mis_pedidos.codigo',           'mis_pedidos', 'etiqueta', 'Código para recogerlo:', 'Collection code:'),
    ('mis_pedidos.pagos',            'mis_pedidos', 'titulo',   'Pagos', 'Payments'),
    ('mis_pedidos.metodo',           'mis_pedidos', 'etiqueta', 'Método', 'Method'),
    ('mis_pedidos.metodo.tarjeta',   'mis_pedidos', 'etiqueta', 'Tarjeta', 'Card'),
    ('mis_pedidos.metodo.efectivo',  'mis_pedidos', 'etiqueta', 'Efectivo', 'Cash'),
    ('mis_pedidos.metodo.transferencia','mis_pedidos','etiqueta','Transferencia', 'Bank transfer'),
    ('mis_pedidos.plazo',            'mis_pedidos', 'etiqueta', 'plazo {n}', 'instalment {n}'),
    ('mis_pedidos.devolver',         'mis_pedidos', 'boton',    'Devolver este paquete', 'Return this parcel'),
    ('mis_pedidos.devolver.texto',   'mis_pedidos', 'parrafo',  'Un repartidor pasará a recogerlo por {direccion}. Guarda el paquete con su etiqueta: se usa el mismo código QR.', 'A driver will collect it from {direccion}. Keep the parcel with its label: the same QR code is used.'),
    ('mis_pedidos.devolver.motivo',  'mis_pedidos', 'etiqueta', 'Motivo de la devolución', 'Reason for the return'),
    ('mis_pedidos.devolver.enviar',  'mis_pedidos', 'boton',    'Solicitar la devolución', 'Request the return'),
    ('mis_pedidos.devolver.no',      'mis_pedidos', 'boton',    'No devolver', 'Do not return'),
    ('mis_pedidos.devolver.falta',   'mis_pedidos', 'error',    'Escribe el motivo de la devolución.', 'Enter the reason for the return.'),
    ('mis_pedidos.devolver.hecha',   'mis_pedidos', 'mensaje',  'Devolución de {numero} solicitada.', 'Return of {numero} requested.'),
    ('mis_pedidos.devolver.punto',   'mis_pedidos', 'parrafo',  '¿Quieres devolverlo? Llévalo a cualquier punto de recogida y enseña su código QR.', 'Want to return it? Take it to any pickup point and show its QR code.'),
    ('mis_pedidos.devolver.ver_puntos','mis_pedidos','enlace',  'Ver los puntos de recogida', 'See the pickup points'),
    ('mis_pedidos.devolucion',       'mis_pedidos', 'etiqueta', 'Devolución', 'Return'),
    ('mis_pedidos.devolucion.pedida','mis_pedidos', 'etiqueta', 'Solicitada el {fecha}.', 'Requested on {fecha}.'),
    ('mis_pedidos.devolucion.motivo','mis_pedidos', 'etiqueta', 'Motivo', 'Reason'),
    ('mis_pedidos.devolucion.pendiente','mis_pedidos','parrafo','Un repartidor pasará a recogerlo. Enséñale el código QR del paquete.', 'A driver will come to collect it. Show them the parcel''s QR code.'),
    ('mis_pedidos.devolucion.en_punto','mis_pedidos','parrafo', 'Está en {punto}. Un repartidor lo recogerá allí.', 'It is at {punto}. A driver will collect it there.'),
    ('mis_pedidos.devolucion.qr',    'mis_pedidos', 'boton',    'Ver el código QR', 'Show the QR code'),
    ('mis_pedidos.qr.texto',         'mis_pedidos', 'ayuda',    'Este código acompaña a tu pedido hasta que lo recibes. Escanéalo en Seguimiento para ver dónde está.', 'This code stays with your order until you receive it. Scan it in Tracking to see where it is.');

-- Fase 6: administración (oficina)
INSERT IGNORE INTO pantalla (codigo, nombre, area, plataforma, ruta, orden) VALUES
    ('admin_panel',       'Panel del día, buscador y alertas', 'administracion', 'web', '/admin',           24),
    ('admin_pedidos',     'Pedidos (oficina)',          'administracion', 'web', '/admin/pedidos',   25),
    ('admin_facturacion', 'Albaranes, facturas y pagos', 'administracion', 'web', '/admin/facturas', 26),
    ('admin_fichas',      'Clientes, empresas, productos y proveedores', 'administracion', 'web', '/admin/clientes', 27),
    ('admin_compras',     'Compras a proveedores',      'administracion', 'web', '/admin/compras',   28);

INSERT INTO t_texto (clave, pantalla, tipo, es, en) VALUES
    ('estado.activo',        'comun', 'estado', 'Activo', 'Active'),
    ('estado.borrador',      'comun', 'estado', 'Borrador', 'Draft'),
    ('estado.cancelada',     'comun', 'estado', 'Cancelada', 'Cancelled'),
    ('estado.sin_entregar',  'comun', 'estado', 'Sin entregar', 'Not delivered'),


    ('titulo.reclamaciones',    'admin_panel', 'titulo',  'Reclamaciones', 'Complaints'),
    ('registro.empresa.aviso',  'registro', 'aviso',    'Si amaSón ya reparte los paquetes de tu empresa, la oficina comprobará tus datos y los verás en tu cuenta. Mientras tanto puedes entrar y comprar.', 'If amaSón already delivers your company''s parcels, the office will check your details and you will see them in your account. Meanwhile you can sign in and shop.'),
    ('cuenta.sin_envios.empresa','cuenta',  'mensaje',  'Aquí verás los paquetes que repartimos por tu empresa. Si ya trabajas con nosotros y no aparecen, escríbenos desde Contacto.', 'Here you will see the parcels we deliver for your company. If you already work with us and they do not appear, write to us from Contact.'),
    ('cuenta.filtro.buscar',    'cuenta',  'etiqueta', 'Número o destinatario', 'Number or recipient'),
    ('cuenta.filtro.todos',     'cuenta',  'etiqueta', 'Todos ({n})', 'All ({n})'),
    ('cuenta.filtro.resultado', 'cuenta',  'mensaje',  'Envíos que coinciden: {n}', 'Matching parcels: {n}'),
    ('cuenta.mas_envios',       'cuenta',  'boton',    'Mostrar más envíos', 'Show more parcels'),
    ('admin.error.cargar',      'admin_panel', 'error',    'No se han podido cargar los datos.', 'The data could not be loaded.'),
    ('admin.paginas',           'admin_panel', 'etiqueta', 'Páginas', 'Pages'),
    ('admin.anterior',          'admin_panel', 'boton',    'Anterior', 'Previous'),
    ('admin.siguiente',         'admin_panel', 'boton',    'Siguiente', 'Next'),
    ('admin.pagina_de',         'admin_panel', 'etiqueta', 'Página {n} de {total}', 'Page {n} of {total}'),
    ('admin.si',                'admin_panel', 'etiqueta', 'Sí', 'Yes'),
    ('admin.no',                'admin_panel', 'etiqueta', 'No', 'No'),
    ('admin.estado',            'admin_panel', 'etiqueta', 'Estado', 'Status'),
    ('admin.todos',             'admin_panel', 'etiqueta', 'Todos', 'All'),
    ('admin.todas',             'admin_panel', 'etiqueta', 'Todas', 'All'),
    ('admin.filtrar',           'admin_panel', 'boton',    'Filtrar', 'Filter'),
    ('admin.mostrar',           'admin_panel', 'etiqueta', 'Mostrar', 'Show'),
    ('admin.elige',             'admin_panel', 'etiqueta', 'Elige una opción', 'Choose an option'),
    ('admin.imprimir',          'admin_panel', 'boton',    'Imprimir', 'Print'),
    ('admin.nuevo',             'admin_fichas', 'boton',   'Añadir', 'Add'),
    ('admin.editar',            'admin_fichas', 'boton',   'Editar', 'Edit'),
    ('admin.editar_nombre',     'admin_fichas', 'titulo',  'Editar {nombre}', 'Edit {nombre}'),
    ('admin.guardar',           'admin_fichas', 'boton',   'Guardar', 'Save'),
    ('admin.cancelar_edicion',  'admin_fichas', 'boton',   'Cerrar sin guardar', 'Close without saving'),
    ('admin.guardado',          'admin_fichas', 'mensaje', 'Se han guardado los datos de {nombre}.', 'The details of {nombre} have been saved.'),
    ('admin.borrar',            'admin_fichas', 'boton',   'Borrar', 'Delete'),
    ('admin.borrar.titulo',     'admin_fichas', 'titulo',  '¿Borrar {nombre}?', 'Delete {nombre}?'),
    ('admin.borrar.mensaje',    'admin_fichas', 'mensaje', 'Se borrará para siempre. No se puede deshacer.', 'It will be deleted for good. This cannot be undone.'),
    ('admin.borrado',           'admin_fichas', 'mensaje', '{nombre} se ha borrado.', '{nombre} has been deleted.'),
    ('admin.dar_baja',          'admin_fichas', 'boton',   'Dar de baja', 'Deactivate'),
    ('admin.dar_baja.titulo',   'admin_fichas', 'titulo',  '¿Dar de baja a {nombre}?', 'Deactivate {nombre}?'),
    ('admin.dar_baja.mensaje',  'admin_fichas', 'mensaje', 'Dejará de salir en la tienda y en los formularios. Sus datos se guardan y se puede volver a dar de alta.', 'It will no longer appear in the shop or in forms. Its data is kept and it can be reactivated.'),
    ('admin.dado_baja',         'admin_fichas', 'mensaje', '{nombre} está de baja.', '{nombre} has been deactivated.'),
    ('admin.dar_alta',          'admin_fichas', 'boton',   'Dar de alta', 'Reactivate'),
    ('admin.dar_alta.titulo',   'admin_fichas', 'titulo',  '¿Dar de alta otra vez a {nombre}?', 'Reactivate {nombre}?'),
    ('admin.dar_alta.mensaje',  'admin_fichas', 'mensaje', 'Volverá a salir en la tienda y en los formularios.', 'It will appear again in the shop and in forms.'),
    ('admin.dado_alta',         'admin_fichas', 'mensaje', '{nombre} vuelve a estar de alta.', '{nombre} is active again.'),
    ('admin.fichas.vacio',      'admin_fichas', 'mensaje', 'No hay nada que coincida. Cambia el filtro o añade uno nuevo.', 'Nothing matches. Change the filter or add a new one.'),
    ('admin.sin_categoria',     'admin_fichas', 'etiqueta', 'Sin categoría', 'No category'),

    ('admin.col.acciones',      'admin_panel', 'etiqueta', 'Acciones', 'Actions'),
    ('admin.col.aviso_stock',   'admin_fichas', 'etiqueta', 'Aviso de stock', 'Stock warning'),
    ('admin.col.base',          'admin_facturacion', 'etiqueta', 'Base imponible', 'Taxable amount'),
    ('admin.col.cantidad',      'admin_panel', 'etiqueta', 'Cantidad', 'Quantity'),
    ('admin.col.cif',           'admin_fichas', 'etiqueta', 'CIF', 'Tax ID (CIF)'),
    ('admin.col.nif',           'admin_fichas', 'etiqueta', 'DNI, NIE o CIF', 'ID or tax number'),
    ('admin.col.cliente',       'admin_panel', 'etiqueta', 'Cliente', 'Customer'),
    ('admin.col.concepto',      'admin_facturacion', 'etiqueta', 'Concepto', 'Item'),
    ('admin.col.documentos',    'admin_pedidos', 'etiqueta', 'Albarán y factura', 'Delivery note and invoice'),
    ('admin.col.estado_pedido', 'admin_facturacion', 'etiqueta', 'Estado del pedido', 'Order status'),
    ('admin.col.fecha',         'admin_panel', 'etiqueta', 'Fecha', 'Date'),
    ('admin.col.forma_pago',    'admin_pedidos', 'etiqueta', 'Forma de pago', 'Payment method'),
    ('admin.col.iva',           'admin_facturacion', 'etiqueta', 'IVA', 'VAT'),
    ('admin.col.numero',        'admin_panel', 'etiqueta', 'Número', 'Number'),
    ('admin.col.pago',          'admin_pedidos', 'etiqueta', 'Pago', 'Payment'),
    ('admin.col.paquetes',      'admin_fichas', 'etiqueta', 'Paquetes', 'Parcels'),
    ('admin.col.pedido',        'admin_facturacion', 'etiqueta', 'Pedido', 'Order'),
    ('admin.col.precio',        'admin_facturacion', 'etiqueta', 'Precio', 'Price'),
    ('admin.col.precio_iva',    'admin_pedidos', 'etiqueta', 'Precio con IVA', 'Price incl. VAT'),
    ('admin.col.prevista',      'admin_facturacion', 'etiqueta', 'Fecha prevista', 'Due date'),
    ('admin.col.producto',      'admin_panel', 'etiqueta', 'Producto', 'Product'),
    ('admin.col.productos',     'admin_fichas', 'etiqueta', 'Productos', 'Products'),
    ('admin.col.referencia',    'admin_fichas', 'etiqueta', 'Referencia', 'SKU'),
    ('admin.col.stock',         'admin_fichas', 'etiqueta', 'Stock', 'Stock'),
    ('admin.col.total',         'admin_panel', 'etiqueta', 'Total', 'Total'),
    ('admin.col.usuario',       'admin_fichas', 'etiqueta', 'Quién', 'By'),
    ('admin.col.vence',         'admin_facturacion', 'etiqueta', 'Vence', 'Due'),

    ('admin.campo.alto',        'admin_fichas', 'etiqueta', 'Alto (cm)', 'Height (cm)'),
    ('admin.campo.ancho',       'admin_fichas', 'etiqueta', 'Ancho (cm)', 'Width (cm)'),
    ('admin.campo.largo',       'admin_fichas', 'etiqueta', 'Largo (cm)', 'Length (cm)'),
    ('admin.campo.peso',        'admin_fichas', 'etiqueta', 'Peso (kg)', 'Weight (kg)'),
    ('admin.campo.categoria',   'admin_fichas', 'etiqueta', 'Categoría', 'Category'),
    ('admin.campo.descripcion', 'admin_fichas', 'etiqueta', 'Descripción', 'Description'),
    ('admin.campo.dia_cobro',   'admin_fichas', 'etiqueta', 'Día de cobro (1 a 31)', 'Billing day (1 to 31)'),
    ('admin.campo.especial',    'admin_fichas', 'etiqueta', 'Cliente especial', 'Special customer'),
    ('admin.campo.formas',      'admin_fichas', 'etiqueta', 'Formas de pago especiales', 'Special payment methods'),
    ('admin.campo.fragil',      'admin_fichas', 'etiqueta', 'Frágil', 'Fragile'),
    ('admin.campo.imagen',      'admin_fichas', 'etiqueta', 'Dirección de la imagen', 'Image address'),
    ('admin.campo.iva',         'admin_fichas', 'etiqueta', 'IVA (%)', 'VAT (%)'),
    ('admin.campo.modalidad',   'admin_fichas', 'etiqueta', 'Cuándo se factura', 'When to invoice'),
    ('admin.campo.precio',      'admin_fichas', 'etiqueta', 'Precio sin IVA', 'Price excl. VAT'),
    ('admin.campo.proveedor',   'admin_fichas', 'etiqueta', 'Proveedor', 'Supplier'),
    ('admin.campo.stock_minimo','admin_fichas', 'etiqueta', 'Stock mínimo', 'Minimum stock'),
    ('admin.campo.tipo',        'admin_fichas', 'etiqueta', 'Tipo', 'Type'),
    ('admin.campo.tipo_cliente','admin_fichas', 'etiqueta', 'Tipo de cliente', 'Customer type'),
    ('admin.campo.telefono',    'admin_fichas', 'etiqueta', 'Teléfono', 'Phone'),
    ('admin.campo.direccion',   'admin_fichas', 'etiqueta', 'Dirección', 'Address'),
    ('admin.campo.ciudad',      'admin_fichas', 'etiqueta', 'Ciudad', 'City'),
    ('admin.campo.cp',          'admin_fichas', 'etiqueta', 'Código postal', 'Postcode'),
    ('admin.tipo_cliente.particular','admin_fichas','etiqueta','Particular', 'Individual'),
    ('admin.tipo_cliente.empresa','admin_fichas', 'etiqueta', 'Empresa', 'Business'),
    ('admin.tipo_empresa.propia','admin_fichas', 'etiqueta', 'Nuestra empresa', 'Our company'),
    ('admin.tipo_empresa.colaboradora','admin_fichas','etiqueta','Colaboradora', 'Partner'),
    ('admin.modalidad.inmediato','admin_fichas', 'etiqueta', 'Con cada pedido', 'With each order'),
    ('admin.modalidad.acumulado','admin_fichas', 'etiqueta', 'Una vez al mes', 'Once a month'),
    ('admin.filtro.activos',    'admin_fichas', 'etiqueta', 'De alta', 'Active'),
    ('admin.filtro.baja',       'admin_fichas', 'etiqueta', 'De baja', 'Inactive'),
    ('admin.filtro.especiales', 'admin_fichas', 'etiqueta', 'Clientes especiales', 'Special customers'),
    ('admin.filtro.stock_bajo', 'admin_fichas', 'etiqueta', 'Con poco stock', 'Low stock'),
    ('admin.forma.tarjeta',     'admin_pedidos', 'etiqueta', 'Tarjeta', 'Card'),
    ('admin.forma.efectivo',    'admin_pedidos', 'etiqueta', 'Efectivo', 'Cash'),
    ('admin.forma.transferencia','admin_pedidos','etiqueta', 'Transferencia', 'Bank transfer'),
    ('admin.forma.plazos',      'admin_pedidos', 'etiqueta', 'A plazos', 'In instalments'),
    ('admin.forma.fecha_indicada','admin_pedidos','etiqueta','En una fecha', 'On a set date'),
    ('admin.forma.fraccionado', 'admin_pedidos', 'etiqueta', 'Fraccionado', 'Split payment'),
    ('admin.canal.web',         'admin_pedidos', 'etiqueta', 'Web', 'Website'),
    ('admin.canal.telefono',    'admin_pedidos', 'etiqueta', 'Teléfono', 'Phone'),
    ('admin.entrega.domicilio', 'admin_pedidos', 'etiqueta', 'A domicilio', 'Home delivery'),
    ('admin.entrega.punto_recogida','admin_pedidos','etiqueta','En un punto de recogida', 'At a pickup point'),

    ('admin.clientes.titulo',   'admin_fichas', 'titulo',  'Clientes', 'Customers'),
    ('admin.clientes.entrada',  'admin_fichas', 'parrafo', 'Datos de los clientes, cómo se les factura y sus formas de pago especiales.', 'Customer details, how they are invoiced and their special payment methods.'),
    ('admin.empresas.titulo',   'admin_fichas', 'titulo',  'Empresas', 'Companies'),
    ('admin.empresas.entrada',  'admin_fichas', 'parrafo', 'Nuestra empresa y las colaboradoras que nos mandan paquetes.', 'Our company and the partners that send us parcels.'),
    ('admin.categorias.titulo', 'admin_fichas', 'titulo',  'Categorías', 'Categories'),
    ('admin.categorias.entrada','admin_fichas', 'parrafo', 'Las categorías de la tienda. Solo se puede borrar una categoría sin productos.', 'Shop categories. Only a category with no products can be deleted.'),
    ('admin.proveedores.titulo','admin_fichas', 'titulo',  'Proveedores', 'Suppliers'),
    ('admin.proveedores.entrada','admin_fichas','parrafo', 'A quién compramos los productos de la tienda.', 'Who we buy the shop products from.'),
    ('admin.productos.titulo',  'admin_fichas', 'titulo',  'Productos', 'Products'),
    ('admin.productos.entrada', 'admin_fichas', 'parrafo', 'Los productos nuevos empiezan sin stock: entra con una compra o con una entrada en su ficha.', 'New products start with no stock: it comes in with a purchase or an entry on the product page.'),
    ('admin.productos.volver',  'admin_fichas', 'enlace',  'Volver a productos', 'Back to products'),
    ('admin.stock.titulo',      'admin_fichas', 'titulo',  'Cambiar el stock', 'Change the stock'),
    ('admin.stock.tipo',        'admin_fichas', 'etiqueta', 'Movimiento', 'Movement'),
    ('admin.stock.tipo.entrada','admin_fichas', 'etiqueta', 'Entrada', 'In'),
    ('admin.stock.tipo.salida', 'admin_fichas', 'etiqueta', 'Salida', 'Out'),
    ('admin.stock.tipo.ajuste', 'admin_fichas', 'etiqueta', 'Ajuste', 'Adjustment'),
    ('admin.stock.entrada',     'admin_fichas', 'etiqueta', 'Llegan unidades', 'Units arrive'),
    ('admin.stock.ajuste',      'admin_fichas', 'etiqueta', 'Ajuste tras un recuento', 'Adjust after a count'),
    ('admin.stock.unidades',    'admin_fichas', 'etiqueta', 'Unidades que llegan', 'Units arriving'),
    ('admin.stock.real',        'admin_fichas', 'etiqueta', 'Stock real contado', 'Actual counted stock'),
    ('admin.stock.motivo',      'admin_fichas', 'etiqueta', 'Motivo', 'Reason'),
    ('admin.stock.guardar',     'admin_fichas', 'boton',   'Guardar el movimiento', 'Save the movement'),
    ('admin.stock.hecho',       'admin_fichas', 'mensaje', 'Stock actualizado.', 'Stock updated.'),
    ('admin.stock.falta_cantidad','admin_fichas','error',  'Escribe un número entero de 0 o más.', 'Enter a whole number of 0 or more.'),
    ('admin.stock.movimientos', 'admin_fichas', 'titulo',  'Últimos movimientos', 'Latest movements'),
    ('admin.stock.sin_movimientos','admin_fichas','mensaje','Este producto aún no tiene movimientos.', 'This product has no movements yet.'),

    ('admin.panel.titulo',      'admin_panel', 'titulo',  'Panel del día', 'Today''s overview'),
    ('admin.panel.entrada',     'admin_panel', 'parrafo', 'Lo que hay que mirar hoy en tus secciones.', 'What needs attention today in your sections.'),
    ('admin.panel.pedidos_revisar','admin_panel','etiqueta','Pedidos por revisar', 'Orders to review'),
    ('admin.panel.sin_albaran', 'admin_panel', 'etiqueta', 'Pedidos sin albarán', 'Orders without a delivery note'),
    ('admin.panel.por_facturar','admin_panel', 'etiqueta', 'Albaranes por facturar', 'Delivery notes to invoice'),
    ('admin.panel.facturas_sin_pagar','admin_panel','etiqueta','Facturas sin pagar', 'Unpaid invoices'),
    ('admin.panel.facturas_vencidas','admin_panel','etiqueta','Facturas vencidas', 'Overdue invoices'),
    ('admin.panel.correos',     'admin_panel', 'etiqueta', 'Correos sin leer', 'Unread emails'),
    ('admin.panel.contactos',   'admin_panel', 'etiqueta', 'Correos por revisar', 'Emails to review'),
    ('admin.panel.stock_bajo',  'admin_panel', 'etiqueta', 'Productos con poco stock', 'Low-stock products'),
    ('admin.panel.reclamaciones','admin_panel','etiqueta', 'Reclamaciones abiertas', 'Open complaints'),
    ('admin.panel.solicitudes', 'admin_panel', 'titulo',  'Solicitudes abiertas', 'Open requests'),
    ('admin.panel.sin_solicitudes','admin_panel','mensaje','No hay solicitudes abiertas.', 'There are no open requests.'),
    ('admin.panel.alertas',     'admin_panel', 'titulo',  'Alertas sin leer: {n}', 'Unread alerts: {n}'),
    ('admin.panel.ver_alertas', 'admin_panel', 'enlace',  'Ver todas las alertas', 'See all alerts'),
    ('admin.solicitud.presupuesto','admin_panel','etiqueta','presupuestos', 'quotes'),
    ('admin.solicitud.cambio_datos','admin_panel','etiqueta','cambios de datos', 'data changes'),
    ('admin.solicitud.incidencia','admin_panel','etiqueta','incidencias', 'incidents'),
    ('admin.solicitud.otro',    'admin_panel', 'etiqueta', 'otras', 'other'),
    ('admin.buscar',            'admin_panel', 'boton',   'Buscar', 'Search'),
    ('admin.buscar.etiqueta',   'admin_panel', 'etiqueta', 'Buscar en todo', 'Search everything'),
    ('admin.buscar.ejemplo',    'admin_panel', 'ayuda',   'Nombre, DNI, n.º de pedido o de seguimiento', 'Name, ID, order or tracking number'),
    ('admin.buscar.titulo',     'admin_panel', 'titulo',  'Resultados de la búsqueda', 'Search results'),
    ('admin.buscar.nada',       'admin_panel', 'mensaje', 'No hay nada que coincida con «{q}».', 'Nothing matches “{q}”.'),
    ('admin.buscar.cliente',    'admin_panel', 'titulo',  'Clientes', 'Customers'),
    ('admin.buscar.producto',   'admin_panel', 'titulo',  'Productos', 'Products'),
    ('admin.buscar.pedido',     'admin_panel', 'titulo',  'Pedidos', 'Orders'),
    ('admin.buscar.paquete',    'admin_panel', 'titulo',  'Paquetes', 'Parcels'),
    ('admin.alertas.titulo',    'admin_panel', 'titulo',  'Alertas', 'Alerts'),
    ('admin.alertas.entrada',   'admin_panel', 'parrafo', 'Avisos para ti y para tu departamento.', 'Notices for you and your department.'),
    ('admin.alertas.sin_leer',  'admin_panel', 'etiqueta', 'Solo sin leer', 'Unread only'),
    ('admin.alertas.todas',     'admin_panel', 'etiqueta', 'Las de todos los departamentos', 'From every department'),
    ('admin.alertas.vacia',     'admin_panel', 'mensaje', 'No hay alertas.', 'There are no alerts.'),
    ('admin.alertas.leida',     'admin_panel', 'estado',  'Leída', 'Read'),
    ('admin.alertas.no_leida',  'admin_panel', 'estado',  'Sin leer', 'Unread'),
    ('admin.alertas.marcar_leida','admin_panel','boton',  'Marcar como leída', 'Mark as read'),
    ('admin.alertas.marcar_no_leida','admin_panel','boton','Marcar como no leída', 'Mark as unread'),
    ('admin.alerta.tipo.stock_bajo','admin_panel','etiqueta','Stock bajo', 'Low stock'),
    ('admin.alerta.tipo.factura_pendiente','admin_panel','etiqueta','Factura pendiente', 'Pending invoice'),
    ('admin.alerta.tipo.cambio_datos','admin_panel','etiqueta','Cambio de datos', 'Data change'),
    ('admin.alerta.tipo.desvio_ruta','admin_panel','etiqueta','Desvío de ruta', 'Route deviation'),
    ('admin.alerta.tipo.cambio_estado_paquete','admin_panel','etiqueta','Cambio en un paquete', 'Parcel update'),
    ('admin.alerta.tipo.pedido_cancelado','admin_panel','etiqueta','Pedido cancelado', 'Cancelled order'),
    ('admin.alerta.tipo.respuesta_solicitud','admin_panel','etiqueta','Respuesta a una solicitud', 'Request answered'),
    ('admin.alerta.tipo.incidencia_paquete','admin_panel','etiqueta','Incidencia', 'Incident'),
    ('admin.alerta.tipo.paquete_sin_recoger','admin_panel','etiqueta','Paquete sin recoger', 'Uncollected parcel'),
    ('admin.alerta.tipo.contacto_pendiente','admin_panel','etiqueta','Correo por revisar', 'Email to review'),
    ('admin.alerta.tipo.reclamacion_nueva','admin_panel','etiqueta','Reclamación nueva', 'New complaint'),
    ('admin.alerta.tipo.reclamacion_vencida','admin_panel','etiqueta','Reclamación vencida', 'Overdue complaint'),

    ('admin.pedidos.titulo',    'admin_pedidos', 'titulo',  'Pedidos', 'Orders'),
    ('admin.pedidos.nuevo',     'admin_pedidos', 'boton',   'Pedido por teléfono', 'Phone order'),
    ('admin.pedidos.canal',     'admin_pedidos', 'etiqueta', 'Canal', 'Channel'),
    ('admin.pedidos.buscar',    'admin_pedidos', 'etiqueta', 'N.º de pedido o cliente', 'Order no. or customer'),
    ('admin.pedidos.vacio',     'admin_pedidos', 'mensaje', 'No hay pedidos con estos filtros.', 'There are no orders with these filters.'),
    ('admin.pedidos.volver',    'admin_pedidos', 'enlace',  'Volver a pedidos', 'Back to orders'),
    ('admin.pedidos.creado',    'admin_pedidos', 'mensaje', 'Pedido n.º {n} registrado. Revísalo y confírmalo cuando esté listo.', 'Order no. {n} saved. Review it and confirm it when ready.'),
    ('admin.pedido.titulo',     'admin_pedidos', 'titulo',  'Pedido n.º {n}', 'Order no. {n}'),
    ('admin.pedido.datos',      'admin_pedidos', 'titulo',  'Datos del pedido', 'Order details'),
    ('admin.pedido.cuenta',     'admin_pedidos', 'etiqueta', 'Tiene cuenta en la web', 'Has a website account'),
    ('admin.pedido.registrado', 'admin_pedidos', 'etiqueta', 'Registrado por', 'Entered by'),
    ('admin.pedido.revisado',   'admin_pedidos', 'etiqueta', 'Revisado por', 'Reviewed by'),
    ('admin.pedido.sin_revisar','admin_pedidos', 'etiqueta', 'Sin revisar', 'Not reviewed'),
    ('admin.pedido.documentos', 'admin_pedidos', 'titulo',  'Albarán y factura', 'Delivery note and invoice'),
    ('admin.pedido.sin_albaran','admin_pedidos', 'mensaje', 'El albarán se hace cuando el pedido está confirmado.', 'The delivery note is made once the order is confirmed.'),
    ('admin.pedido.sin_paquetes','admin_pedidos','mensaje', 'Este pedido aún no tiene paquete.', 'This order has no parcel yet.'),
    ('admin.pedido.sin_pagos',  'admin_pedidos', 'mensaje', 'Aún no hay pagos.', 'There are no payments yet.'),
    ('admin.pedido.confirmar',  'admin_pedidos', 'boton',   'Confirmar el pedido', 'Confirm the order'),
    ('admin.pedido.confirmar.titulo','admin_pedidos','titulo','¿Confirmar el pedido n.º {n}?', 'Confirm order no. {n}?'),
    ('admin.pedido.confirmar.mensaje','admin_pedidos','mensaje','Saldrá el stock de sus productos y pasará a preparación.', 'The stock of its products will go out and it will move to preparation.'),
    ('admin.pedido.confirmar.sin_cobrar','admin_pedidos','mensaje','Este pedido es con tarjeta y aún no está pagado. Si lo confirmas, saldrá el stock igualmente.', 'This is a card order and it is not paid yet. If you confirm it, the stock will go out anyway.'),
    ('admin.pedido.confirmado', 'admin_pedidos', 'mensaje', 'Pedido confirmado.', 'Order confirmed.'),
    ('admin.pedido.cancelar',   'admin_pedidos', 'boton',   'Cancelar el pedido', 'Cancel the order'),
    ('admin.pedido.cancelar.titulo','admin_pedidos','titulo','¿Cancelar el pedido n.º {n}?', 'Cancel order no. {n}?'),
    ('admin.pedido.cancelar.mensaje','admin_pedidos','mensaje','No se enviará y el stock vuelve al almacén. No se puede deshacer.', 'It will not be shipped and the stock goes back to the warehouse. This cannot be undone.'),
    ('admin.pedido.cancelar.devolucion','admin_pedidos','mensaje','No se enviará, el stock vuelve al almacén y se devolverá lo pagado con tarjeta. No se puede deshacer.', 'It will not be shipped, the stock goes back and the card payment will be refunded. This cannot be undone.'),
    ('admin.pedido.enlace_pago','admin_pedidos', 'boton',   'Enviar enlace de pago', 'Send payment link'),
    ('admin.pedido.enlace_pago.mensaje','admin_pedidos','mensaje','Se enviará un correo a {email} para que pague desde Mis pedidos.', 'An email will be sent to {email} so they can pay from My orders.'),
    ('admin.pedido.enlace_pago.enviar','admin_pedidos','boton','Enviar el correo', 'Send the email'),
    ('admin.pedido.enlace_pago.hecho','admin_pedidos','mensaje','Enlace de pago enviado a {email}.', 'Payment link sent to {email}.'),
    ('admin.nuevo.entrada',     'admin_pedidos', 'parrafo', 'Para los pedidos que llegan por teléfono. No se cobra nada ahora: los pagos con tarjeta se hacen después con el enlace de pago.', 'For orders taken by phone. Nothing is charged now: card payments are made later with the payment link.'),
    ('admin.nuevo.cliente',     'admin_pedidos', 'titulo',  'Cliente', 'Customer'),
    ('admin.nuevo.buscar_cliente','admin_pedidos','etiqueta','Nombre, DNI o correo del cliente', 'Customer name, ID or email'),
    ('admin.nuevo.alta_cliente','admin_pedidos', 'enlace',  'Dar de alta un cliente', 'Add a customer'),
    ('admin.nuevo.cambiar',     'admin_pedidos', 'boton',   'Cambiar', 'Change'),
    ('admin.nuevo.sin_clientes','admin_pedidos', 'mensaje', 'No hay clientes de alta que coincidan.', 'No active customers match.'),
    ('admin.nuevo.buscar_producto','admin_pedidos','etiqueta','Nombre o referencia del producto', 'Product name or SKU'),
    ('admin.nuevo.anadir',      'admin_pedidos', 'boton',   'Añadir {nombre} ({precio})', 'Add {nombre} ({precio})'),
    ('admin.nuevo.importe',     'admin_pedidos', 'mensaje', 'Productos: {importe} con IVA. El envío se calcula al guardar.', 'Products: {importe} incl. VAT. Delivery is worked out when saving.'),
    ('admin.nuevo.entrega',     'admin_pedidos', 'titulo',  'Entrega', 'Delivery'),
    ('admin.nuevo.punto',       'admin_pedidos', 'etiqueta', 'Punto de recogida', 'Pickup point'),
    ('admin.nuevo.tarjeta',     'admin_pedidos', 'ayuda',   'Para pagar con tarjeta, envía después el enlace de pago desde la ficha del pedido.', 'To pay by card, send the payment link afterwards from the order page.'),
    ('admin.nuevo.crear',       'admin_pedidos', 'boton',   'Guardar el pedido', 'Save the order'),
    ('admin.nuevo.falta_cliente','admin_pedidos','error',   'Elige el cliente.', 'Choose the customer.'),
    ('admin.nuevo.falta_productos','admin_pedidos','error', 'Añade al menos un producto.', 'Add at least one product.'),

    ('admin.albaran',           'admin_facturacion', 'etiqueta', 'Albarán', 'Delivery note'),
    ('admin.albaran.observaciones','admin_facturacion','etiqueta','Observaciones', 'Notes'),
    ('admin.albaran.hacer',     'admin_facturacion', 'boton',   'Hacer el albarán', 'Make the delivery note'),
    ('admin.albaran.hecho',     'admin_facturacion', 'mensaje', 'Albarán hecho.', 'Delivery note made.'),
    ('admin.albaran.sin_entregar','admin_facturacion','mensaje','La factura se podrá hacer cuando el pedido esté entregado.', 'The invoice can be made once the order is delivered.'),
    ('admin.albaranes.titulo',  'admin_facturacion', 'titulo',  'Albaranes', 'Delivery notes'),
    ('admin.albaranes.entrada', 'admin_facturacion', 'parrafo', 'Uno por pedido confirmado. Los de pedidos entregados se pueden facturar.', 'One per confirmed order. Those of delivered orders can be invoiced.'),
    ('admin.albaranes.buscar',  'admin_facturacion', 'etiqueta', 'Número, pedido o cliente', 'Number, order or customer'),
    ('admin.albaranes.por_facturar','admin_facturacion','etiqueta','Solo los que faltan por facturar', 'Only those not yet invoiced'),
    ('admin.albaranes.sin_factura','admin_facturacion','estado','Por facturar', 'To invoice'),
    ('admin.albaranes.vacio',   'admin_facturacion', 'mensaje', 'No hay albaranes con estos filtros.', 'There are no delivery notes with these filters.'),
    ('admin.albaranes.volver',  'admin_facturacion', 'enlace',  'Volver a albaranes', 'Back to delivery notes'),
    ('admin.factura',           'admin_facturacion', 'etiqueta', 'Factura', 'Invoice'),
    ('admin.factura.hacer',     'admin_facturacion', 'boton',   'Hacer la factura', 'Make the invoice'),
    ('admin.factura.hacer.mensaje','admin_facturacion','mensaje','Se hará la factura del albarán {numero}. Después solo se puede anular.', 'The invoice for delivery note {numero} will be made. Afterwards it can only be voided.'),
    ('admin.factura.anular',    'admin_facturacion', 'boton',   'Anular la factura', 'Void the invoice'),
    ('admin.factura.anular.titulo','admin_facturacion','titulo','¿Anular la factura {numero}?', 'Void invoice {numero}?'),
    ('admin.factura.anular.mensaje','admin_facturacion','mensaje','Quedará anulada para siempre. No se puede deshacer.', 'It will stay voided for good. This cannot be undone.'),
    ('admin.factura.anulada',   'admin_facturacion', 'mensaje', 'Factura {numero} anulada.', 'Invoice {numero} voided.'),
    ('admin.factura.cobrado',   'admin_facturacion', 'etiqueta', 'Cobrado', 'Collected'),
    ('admin.factura.pendiente', 'admin_facturacion', 'etiqueta', 'Falta por cobrar', 'Still to collect'),
    ('admin.facturas.titulo',   'admin_facturacion', 'titulo',  'Facturas', 'Invoices'),
    ('admin.facturas.sin_pagar','admin_facturacion', 'etiqueta', 'Sin pagar (pendientes y vencidas)', 'Unpaid (pending and overdue)'),
    ('admin.facturas.buscar',   'admin_facturacion', 'etiqueta', 'Número o cliente', 'Number or customer'),
    ('admin.facturas.vacio',    'admin_facturacion', 'mensaje', 'No hay facturas con estos filtros.', 'There are no invoices with these filters.'),
    ('admin.facturas.volver',   'admin_facturacion', 'enlace',  'Volver a facturas', 'Back to invoices'),
    ('admin.pagos.titulo',      'admin_facturacion', 'titulo',  'Pagos', 'Payments'),
    ('admin.pagos.entrada',     'admin_facturacion', 'parrafo', 'Todos los cobros. Los pagos con tarjeta solo se cobran por la pasarela; aquí se marca lo cobrado en mano o por transferencia.', 'All payments. Card payments are only charged through the gateway; here you mark what was paid in cash or by transfer.'),
    ('admin.pagos.vacio',       'admin_facturacion', 'mensaje', 'No hay pagos con estos filtros.', 'There are no payments with these filters.'),
    ('admin.pago.origen',       'admin_facturacion', 'etiqueta', 'De', 'From'),
    ('admin.pago.origen.pedido','admin_facturacion', 'etiqueta', 'Pedido', 'Order'),
    ('admin.pago.origen.factura','admin_facturacion','etiqueta', 'Factura', 'Invoice'),
    ('admin.pago.origen.devolucion','admin_facturacion','etiqueta','Devolución', 'Return'),
    ('admin.pago.marcar_cobrado','admin_facturacion','boton',   'Marcar como cobrado', 'Mark as collected'),
    ('admin.pago.marcar_cobrado.mensaje','admin_facturacion','mensaje','Se apuntará que se han cobrado {importe} €.', 'It will be recorded that {importe} € were collected.'),
    ('admin.recibos', 'admin_facturacion', 'titulo', 'Recibos al banco', 'Direct debits'),
    ('admin.recibos.texto', 'admin_facturacion', 'parrafo', 'Prepara el fichero con los envíos que las empresas tienen a cuenta y ya les toca pagar. Después súbelo a la web del banco.', 'Prepare the file with the shipments companies have on account and are due. Then upload it to the bank website.'),
    ('admin.recibos.fecha', 'admin_facturacion', 'etiqueta', 'Fecha de cobro', 'Collection date'),
    ('admin.recibos.sin_fecha', 'admin_facturacion', 'error', 'Elige la fecha de cobro.', 'Choose the collection date.'),
    ('admin.recibos.preparar', 'admin_facturacion', 'boton', 'Preparar recibos', 'Prepare direct debits'),
    ('admin.recibos.mensaje', 'admin_facturacion', 'mensaje', 'Total: {total} €. Empresas: {empresas}. Envíos: {envios}. Quedarán marcados como cobrados y se descargará el fichero para el banco.', 'Total: {total} €. Companies: {empresas}. Shipments: {envios}. They will be marked as collected and the bank file will be downloaded.'),
    ('admin.recibos.sin_cuenta', 'admin_facturacion', 'mensaje', 'No han dado su cuenta y no van en el fichero: {empresas}.', 'These have not given an account and are not in the file: {empresas}.'),
    ('admin.recibos.ninguno', 'admin_facturacion', 'mensaje', 'No hay ningún recibo que cobrar en esa fecha.', 'There is nothing to collect on that date.'),
    ('admin.recibos.hecho', 'admin_facturacion', 'mensaje', 'Fichero descargado. Súbelo a la web del banco para que se cobre.', 'File downloaded. Upload it to the bank website to collect it.'),
    ('admin.recibos.devuelto', 'admin_facturacion', 'boton', 'Recibo devuelto', 'Debit returned'),
    ('admin.recibos.devuelto.mensaje', 'admin_facturacion', 'mensaje', 'Todos los envíos del recibo de {cliente} volverán a estar pendientes y saldrán en el próximo fichero.', 'All the shipments in the debit for {cliente} will be pending again and included in the next file.'),
    ('admin.recibos.devuelto.hecho', 'admin_facturacion', 'mensaje', 'Los envíos del recibo vuelven a estar pendientes.', 'The shipments in the debit are pending again.'),
    ('admin.pago.cobrado',      'admin_facturacion', 'mensaje', 'Pago marcado como cobrado.', 'Payment marked as collected.'),
    ('admin.pago.registrar',    'admin_facturacion', 'boton',   'Registrar un pago', 'Record a payment'),
    ('admin.pago.registrar.mensaje','admin_facturacion','mensaje','Se apuntará un pago de {importe} € ({metodo}) en la factura {numero}.', 'A payment of {importe} € ({metodo}) will be recorded on invoice {numero}.'),
    ('admin.pago.registrado',   'admin_facturacion', 'mensaje', 'Pago registrado.', 'Payment recorded.'),
    ('admin.pago.falta_importe','admin_facturacion', 'error',   'Escribe un importe mayor que 0.', 'Enter an amount greater than 0.'),

    ('admin.compras.titulo',    'admin_compras', 'titulo',  'Compras', 'Purchases'),
    ('admin.compras.entrada',   'admin_compras', 'parrafo', 'Pedidos a proveedores. Al marcar una compra como recibida entra el stock.', 'Orders to suppliers. When a purchase is marked as received, the stock comes in.'),
    ('admin.compras.nueva',     'admin_compras', 'boton',   'Nueva compra', 'New purchase'),
    ('admin.compras.vacio',     'admin_compras', 'mensaje', 'No hay compras con estos filtros.', 'There are no purchases with these filters.'),
    ('admin.compras.volver',    'admin_compras', 'enlace',  'Volver a compras', 'Back to purchases'),
    ('admin.compras.prevista',  'admin_compras', 'etiqueta', 'Llegada prevista', 'Expected arrival'),
    ('admin.compras.recibida',  'admin_compras', 'etiqueta', 'Recibida el', 'Received on'),
    ('admin.compras.precio_coste','admin_compras','etiqueta','Precio de coste sin IVA', 'Cost price excl. VAT'),
    ('admin.compras.sin_productos','admin_compras','mensaje','Este proveedor no tiene productos de alta que coincidan.', 'This supplier has no matching active products.'),
    ('admin.compras.crear',     'admin_compras', 'boton',   'Guardar como borrador', 'Save as draft'),
    ('admin.compras.falta_proveedor','admin_compras','error','Elige el proveedor.', 'Choose the supplier.'),
    ('admin.compra',            'admin_compras', 'etiqueta', 'Compra', 'Purchase'),
    ('admin.compra.enviar',     'admin_compras', 'boton',   'Marcar como enviada', 'Mark as sent'),
    ('admin.compra.recibir',    'admin_compras', 'boton',   'Marcar como recibida', 'Mark as received'),
    ('admin.compra.cancelar',   'admin_compras', 'boton',   'Cancelar la compra', 'Cancel the purchase'),
    ('admin.compra.enviada.titulo','admin_compras','titulo','¿Marcar {numero} como enviada?', 'Mark {numero} as sent?'),
    ('admin.compra.enviada.mensaje','admin_compras','mensaje','Indica que el pedido ya se ha mandado al proveedor.', 'It means the order has been sent to the supplier.'),
    ('admin.compra.recibida.titulo','admin_compras','titulo','¿Marcar {numero} como recibida?', 'Mark {numero} as received?'),
    ('admin.compra.recibida.mensaje','admin_compras','mensaje','Entrará en el stock todo lo de la compra. No se puede deshacer.', 'Everything in the purchase will go into stock. This cannot be undone.'),
    ('admin.compra.cancelada.titulo','admin_compras','titulo','¿Cancelar la compra {numero}?', 'Cancel purchase {numero}?'),
    ('admin.compra.cancelada.mensaje','admin_compras','mensaje','La compra quedará cancelada. No se puede deshacer.', 'The purchase will stay cancelled. This cannot be undone.'),
    ('admin.compra.cambiada',   'admin_compras', 'mensaje', 'La compra está ahora: {estado}.', 'The purchase is now: {estado}.');

-- Fase 7: rutas del día, pruebas de entrega y aplicación del repartidor
INSERT IGNORE INTO pantalla (codigo, nombre, area, plataforma, ruta, orden) VALUES
    ('rutas_dia',       'Rutas del día',              'logistica',  'web', '/logistica/rutas',           29),
    ('pruebas_entrega', 'Pruebas de entrega',         'logistica',  'web', '/logistica/pruebas-entrega', 30),
    ('reparto',         'Mi ruta de hoy (repartidor)', 'repartidor', 'web', '/reparto',                   31);

INSERT INTO t_texto (clave, pantalla, tipo, es, en) VALUES
    ('rutas.titulo',            'rutas_dia', 'titulo',   'Rutas del día', 'Daily routes'),
    ('rutas.resumen',           'rutas_dia', 'parrafo',  'Rutas: {rutas}. Por revisar: {revisar}. Paquetes sin ruta: {sin}.', 'Routes: {rutas}. To review: {revisar}. Parcels without a route: {sin}.'),
    ('rutas.ver',               'rutas_dia', 'etiqueta', 'Qué ver', 'What to show'),
    ('rutas.pestana.rutas',     'rutas_dia', 'boton',    'Rutas ({n})', 'Routes ({n})'),
    ('rutas.pestana.sin_ruta',  'rutas_dia', 'boton',    'Sin ruta ({n})', 'Without a route ({n})'),
    ('rutas.pestana.flota',     'rutas_dia', 'boton',    'Repartidores y vehículos', 'Drivers and vehicles'),
    ('rutas.ver_paradas',       'rutas_dia', 'boton',    'Ver las paradas ({n})', 'Show the stops ({n})'),
    ('rutas.cambiar_quien',     'rutas_dia', 'boton',    'Cambiar repartidor o vehículo', 'Change driver or vehicle'),
    ('mapa_logistica.siguiente','mapa_logistica', 'etiqueta', 'Siguiente parada:', 'Next stop:'),
    ('rutas.entrada',           'rutas_dia', 'parrafo',  'Propón las rutas con los repartidores y vehículos libres, revísalas y cámbialas antes de que salgan.', 'Propose routes with the free drivers and vehicles, then review and adjust them before they leave.'),
    ('rutas.proponer',          'rutas_dia', 'boton',    'Proponer rutas', 'Propose routes'),
    ('rutas.proponer.titulo',   'rutas_dia', 'titulo',   '¿Proponer las rutas de este día?', 'Propose the routes for this day?'),
    ('rutas.proponer.mensaje',  'rutas_dia', 'mensaje',  'Se repartirán {n} paradas sin ruta entre los repartidores y vehículos libres. Las rutas quedarán sin revisar.', '{n} stops without a route will be shared among the free drivers and vehicles. The routes will be left unreviewed.'),
    ('rutas.propuestas',        'rutas_dia', 'mensaje',  '{rutas} rutas propuestas con {paradas} paradas', '{rutas} routes proposed with {paradas} stops'),
    ('rutas.propuestas.texto',  'rutas_dia', 'parrafo',  'Revísalas una a una: el repartidor no puede salir con una ruta sin revisar.', 'Review them one by one: drivers cannot leave with an unreviewed route.'),
    ('rutas.sin_mapa',          'rutas_dia', 'aviso',    'No se han encontrado en el mapa: {lista}. Revisa su dirección.', 'Not found on the map: {lista}. Check their address.'),
    ('rutas.sin_sitio',         'rutas_dia', 'aviso',    'No caben en ninguna ruta: {lista}.', 'Do not fit in any route: {lista}.'),
    ('rutas.mapa',              'rutas_dia', 'etiqueta', 'Mapa de las rutas del día', 'Map of the day''s routes'),
    ('rutas.almacen',           'rutas_dia', 'etiqueta', 'Almacén', 'Warehouse'),
    ('rutas.vacio',             'rutas_dia', 'mensaje',  'No hay rutas este día. Pulsa Proponer rutas para crearlas.', 'There are no routes on this day. Press Propose routes to create them.'),
    ('rutas.carga',             'rutas_dia', 'etiqueta', 'Carga {carga} de {capacidad} kg.', 'Load {carga} of {capacidad} kg.'),
    ('rutas.revisada_por',      'rutas_dia', 'etiqueta', 'Revisada por {nombre}', 'Reviewed by {nombre}'),
    ('rutas.sin_revisar',       'rutas_dia', 'etiqueta', 'Sin revisar', 'Not reviewed'),
    ('rutas.entregar',          'rutas_dia', 'etiqueta', 'Entregar', 'Deliver'),
    ('rutas.recoger',           'rutas_dia', 'etiqueta', 'Recoger devolución', 'Collect return'),
    ('rutas.quitar',            'rutas_dia', 'boton',    'Quitar', 'Remove'),
    ('rutas.cambiar',           'rutas_dia', 'etiqueta', 'Repartidor y vehículo de la ruta {id}', 'Driver and vehicle of route {id}'),
    ('rutas.repartidor',        'rutas_dia', 'etiqueta', 'Repartidor', 'Driver'),
    ('rutas.vehiculo',          'rutas_dia', 'etiqueta', 'Vehículo', 'Vehicle'),
    ('rutas.guardar',           'rutas_dia', 'boton',    'Guardar el cambio', 'Save the change'),
    ('rutas.guardada',          'rutas_dia', 'mensaje',  'Ruta {id} cambiada. Vuelve a revisarla.', 'Route {id} changed. Review it again.'),
    ('rutas.revisar',           'rutas_dia', 'boton',    'Dar por revisada', 'Mark as reviewed'),
    ('rutas.revisada',          'rutas_dia', 'mensaje',  'Ruta {id} revisada. El repartidor ya puede salir.', 'Route {id} reviewed. The driver can now leave.'),
    ('rutas.borrar',            'rutas_dia', 'boton',    'Borrar la ruta', 'Delete the route'),
    ('rutas.borrar.titulo',     'rutas_dia', 'titulo',   '¿Borrar la ruta {id}?', 'Delete route {id}?'),
    ('rutas.borrar.mensaje',    'rutas_dia', 'mensaje',  'Sus paquetes y devoluciones volverán a quedar sin ruta. No se puede deshacer.', 'Its parcels and returns will be left without a route again. This cannot be undone.'),
    ('rutas.borrada',           'rutas_dia', 'mensaje',  'Ruta {id} borrada.', 'Route {id} deleted.'),
    ('rutas.sin_ruta',          'rutas_dia', 'titulo',   'Sin ruta', 'Without a route'),
    ('rutas.sin_ruta.vacio',    'rutas_dia', 'mensaje',  'Todo lo que hay que repartir o recoger ya tiene ruta.', 'Everything to deliver or collect already has a route.'),
    ('rutas.col.numero',        'rutas_dia', 'etiqueta', 'Seguimiento', 'Tracking'),
    ('rutas.col.que',           'rutas_dia', 'etiqueta', 'Qué hay que hacer', 'What to do'),
    ('rutas.col.destino',       'rutas_dia', 'etiqueta', 'Destino', 'Destination'),
    ('rutas.col.peso',          'rutas_dia', 'etiqueta', 'Peso', 'Weight'),
    ('rutas.col.anadir',        'rutas_dia', 'etiqueta', 'Añadir a una ruta', 'Add to a route'),
    ('rutas.anadir_a',          'rutas_dia', 'etiqueta', 'Ruta para {numero}', 'Route for {numero}'),
    ('rutas.anadir',            'rutas_dia', 'boton',    'Añadir', 'Add'),
    ('rutas.criterio',        'rutas_dia', 'etiqueta', 'Cómo repartir', 'How to share out'),
    ('rutas.criterio.optimizar', 'rutas_dia', 'etiqueta', 'Menos vehículos y km', 'Fewest vehicles and km'),
    ('rutas.criterio.equilibrar', 'rutas_dia', 'etiqueta', 'Entre todos los repartidores', 'Among all drivers'),
    ('rutas.proponer.optimizar', 'rutas_dia', 'mensaje', 'Se usarán los menos vehículos posibles y el camino más corto, sin pasar de la capacidad de ningún vehículo ni de la jornada de {horas} h.', 'As few vehicles as possible and the shortest path will be used, without exceeding any vehicle''s capacity or the {horas} h working day.'),
    ('rutas.proponer.equilibrar', 'rutas_dia', 'mensaje', 'El trabajo se repartirá por igual entre todos los repartidores libres, sin pasar de la capacidad de ningún vehículo.', 'The work will be shared equally among all free drivers, without exceeding any vehicles capacity.'),
    ('rutas.propuestas.km',   'rutas_dia', 'parrafo', 'Recorrido de las rutas nuevas o cambiadas: {km} km. Repartidores libres con vehículo: {libres}.', 'Distance of the new or changed routes: {km} km. Free drivers with a vehicle: {libres}.'),
    ('rutas.no_asignadas',    'rutas_dia', 'aviso',   'Se quedan sin ruta:', 'Left without a route:'),
    ('rutas.motivo.sin_mapa', 'rutas_dia', 'aviso',   'no se ha encontrado su dirección en el mapa: revísala', 'its address was not found on the map: check it'),
    ('rutas.motivo.demasiado_pesado', 'rutas_dia', 'aviso',   'pesa más de lo que carga cualquier vehículo libre', 'it weighs more than any free vehicle can carry'),
    ('rutas.motivo.sin_sitio', 'rutas_dia', 'aviso',   'los vehículos libres ya van llenos: libera un vehículo o pásalo a otro día', 'the free vehicles are already full: free a vehicle or move it to another day'),
    ('rutas.motivo.sin_vehiculos', 'rutas_dia', 'aviso',   'no quedan repartidores con un vehículo libre ese día', 'there are no drivers with a free vehicle left that day'),
    ('rutas.carga.barra',     'rutas_dia', 'etiqueta', 'Carga del vehículo', 'Vehicle load'),
    ('rutas.carga.libre',     'rutas_dia', 'etiqueta', 'Quedan {kg} kg libres.', '{kg} kg free.'),
    ('rutas.vuelta',          'rutas_dia', 'etiqueta', 'Vuelta prevista a las {hora} ({duracion}).', 'Expected back at {hora} ({duracion}).'),
    ('rutas.duracion',        'rutas_dia', 'etiqueta', '{h} h {m} min', '{h} h {m} min'),
    ('rutas.jornada_superada', 'rutas_dia', 'aviso',   'Pasa de la jornada de {horas} h.', 'Exceeds the {horas} h working day.'),
    ('rutas.optimizar',       'rutas_dia', 'boton',   'Optimizar el orden', 'Optimise the order'),
    ('rutas.optimizada',      'rutas_dia', 'mensaje', 'Ruta {id} reordenada: de {antes} km a {despues} km. Vuelve a revisarla.', 'Route {id} reordered: from {antes} km to {despues} km. Review it again.'),
    ('rutas.ya_optimizada',   'rutas_dia', 'mensaje', 'La ruta {id} ya va por el camino más corto.', 'Route {id} already follows the shortest path.'),
    ('rutas.mover_a',         'rutas_dia', 'etiqueta', 'Pasar {numero} a otra ruta', 'Move {numero} to another route'),
    ('rutas.mover',           'rutas_dia', 'boton',   'Pasar', 'Move'),
    ('rutas.movida',          'rutas_dia', 'mensaje', '{numero} pasa a la ruta {id}.', '{numero} moves to route {id}.'),
    ('rutas.libre_kg',        'rutas_dia', 'etiqueta', 'quedan {kg} kg', '{kg} kg free'),
    ('rutas.no_cabe',         'rutas_dia', 'etiqueta', 'no cabe', 'does not fit'),
    ('rutas.aviso.demasiado_pesado', 'rutas_dia', 'aviso',   'Pesa más de lo que carga cualquier vehículo.', 'It weighs more than any vehicle can carry.'),
    ('rutas.anadida',           'rutas_dia', 'mensaje',  '{numero} añadido a la ruta {id}.', '{numero} added to route {id}.'),
    ('rutas.repartidores',      'rutas_dia', 'titulo',   'Repartidores', 'Drivers'),
    ('rutas.col.nombre',        'rutas_dia', 'etiqueta', 'Nombre', 'Name'),
    ('rutas.col.disponibilidad','rutas_dia', 'etiqueta', 'Disponibilidad', 'Availability'),
    ('rutas.col.ruta',          'rutas_dia', 'etiqueta', 'Ruta del día', 'Route of the day'),
    ('rutas.disponibilidad_de', 'rutas_dia', 'etiqueta', 'Disponibilidad de {nombre}', 'Availability of {nombre}'),
    ('rutas.ausente',           'rutas_dia', 'etiqueta', 'Ausente ese día', 'Absent that day'),
    ('rutas.libre',             'rutas_dia', 'etiqueta', 'Sin ruta', 'No route'),
    ('rutas.col.taller',        'rutas_dia', 'etiqueta', 'Taller', 'Workshop'),
    ('rutas.taller.motivo',     'rutas_dia', 'etiqueta', 'Motivo para llevar {matricula} al taller', 'Reason to take {matricula} to the workshop'),
    ('rutas.taller.motivo.ayuda','rutas_dia','etiqueta', 'Motivo', 'Reason'),
    ('rutas.taller.entrada',    'rutas_dia', 'boton',    'Llevar al taller', 'Take to the workshop'),
    ('rutas.taller.salida',     'rutas_dia', 'boton',    'Sale del taller', 'Back from the workshop'),
    ('rutas.taller.titulo',     'rutas_dia', 'titulo',   '¿Llevar {matricula} al taller?', 'Take {matricula} to the workshop?'),
    ('rutas.taller.mensaje',    'rutas_dia', 'mensaje',  'No se le podrán asignar rutas hasta que salga del taller.', 'It cannot be given routes until it is back from the workshop.'),
    ('rutas.taller.falta_motivo','rutas_dia','error',    'Escribe el motivo para llevarlo al taller.', 'Enter the reason for taking it to the workshop.'),

    ('pruebas.titulo',          'pruebas_entrega', 'titulo',   'Pruebas de entrega', 'Proof of delivery'),
    ('pruebas.entrada',         'pruebas_entrega', 'parrafo',  'Quién recogió un paquete, con qué DNI, cuándo y su firma. Cada consulta queda registrada.', 'Who collected a parcel, with which ID, when, and their signature. Every lookup is logged.'),
    ('pruebas.numero',          'pruebas_entrega', 'etiqueta', 'Número de seguimiento', 'Tracking number'),
    ('pruebas.buscar',          'pruebas_entrega', 'boton',    'Buscar', 'Search'),
    ('pruebas.destinatario',    'pruebas_entrega', 'etiqueta', 'Destinatario', 'Recipient'),
    ('pruebas.entregado',       'pruebas_entrega', 'etiqueta', 'Entregado', 'Delivered'),
    ('pruebas.sin_entregar',    'pruebas_entrega', 'etiqueta', 'Todavía no se ha entregado', 'Not delivered yet'),
    ('pruebas.donde',           'pruebas_entrega', 'etiqueta', 'Dónde', 'Where'),
    ('pruebas.dni',             'pruebas_entrega', 'etiqueta', 'DNI de quien lo recogió', 'ID of who collected it'),
    ('pruebas.repartidor',      'pruebas_entrega', 'etiqueta', 'Repartidor', 'Driver'),
    ('pruebas.firma',           'pruebas_entrega', 'etiqueta', 'Firma de quien lo recogió', 'Signature of who collected it'),
    ('pruebas.firma.alt',       'pruebas_entrega', 'etiqueta', 'Firma de la entrega de {numero}', 'Delivery signature for {numero}'),
    ('pruebas.sin_firma',       'pruebas_entrega', 'mensaje',  'Esta entrega no tiene una firma guardada.', 'This delivery has no saved signature.'),
    ('pruebas.historial',       'pruebas_entrega', 'titulo',   'Historial', 'History'),

    ('reparto.cancelado.titulo','reparto', 'titulo',   'Paquete cancelado: no lo entregues', 'Parcel cancelled: do not deliver it'),
    ('reparto.cancelado',       'reparto', 'aviso',    'Se ha cancelado el pedido del paquete {numero}. Sepáralo y devuélvelo al almacén.', 'The order for parcel {numero} has been cancelled. Set it aside and bring it back to the warehouse.'),
    ('reparto.cancelado.entendido','reparto','boton',  'Entendido', 'Understood'),
    ('reparto.parada_cancelada','reparto', 'aviso',    'CANCELADO. No lo entregues: devuélvelo al almacén.', 'CANCELLED. Do not deliver it: bring it back to the warehouse.'),
    ('reparto.vehiculo',        'reparto', 'etiqueta', 'Vehículo {matricula}.', 'Vehicle {matricula}.'),
    ('reparto.progreso',        'reparto', 'etiqueta', '{hechas} de {total} paradas hechas', '{hechas} of {total} stops done'),
    ('reparto.sin_revisar',     'reparto', 'aviso',    'Logística todavía no ha revisado tu ruta. Podrás salir cuando la revise.', 'Logistics has not reviewed your route yet. You can leave once it is reviewed.'),
    ('reparto.cargar',          'reparto', 'parrafo',  'Escanea cada paquete al cargarlo en la furgoneta. Al empezar, los cargados pasan a reparto.', 'Scan each parcel as you load it into the van. When you start, the loaded ones go out for delivery.'),
    ('reparto.empezar',         'reparto', 'boton',    'Empezar la ruta', 'Start the route'),
    ('reparto.empezar.titulo',  'reparto', 'titulo',   '¿Empezar la ruta?', 'Start the route?'),
    ('reparto.empezar.mensaje', 'reparto', 'mensaje',  'Los paquetes que hayas escaneado saldrán a reparto y logística te verá en el mapa.', 'The parcels you have scanned will go out for delivery and logistics will see you on the map.'),
    ('reparto.empezada',        'reparto', 'mensaje',  'Ruta en marcha. Buen reparto.', 'Route started. Have a good round.'),
    ('reparto.empezada.sin_cargar','reparto','aviso',  'Ruta en marcha. No se han cargado: {lista}. Escanéalos si los llevas.', 'Route started. Not loaded: {lista}. Scan them if you have them.'),
    ('reparto.terminar',        'reparto', 'boton',    'Terminar la ruta', 'Finish the route'),
    ('reparto.terminar.titulo', 'reparto', 'titulo',   '¿Terminar la ruta?', 'Finish the route?'),
    ('reparto.terminar.mensaje','reparto', 'mensaje',  'Has hecho todas las paradas. El vehículo quedará libre en el almacén.', 'You have done every stop. The vehicle will be left free at the warehouse.'),
    ('reparto.terminar.quedan', 'reparto', 'mensaje',  'Quedan {n} paradas sin hacer. Volverán al almacén y logística las repartirá otro día.', '{n} stops are not done. They will go back to the warehouse and logistics will deliver them another day.'),
    ('reparto.terminada',       'reparto', 'mensaje',  'Ruta terminada. Sin entregar: {sin}. Devoluciones recibidas: {devoluciones}.', 'Route finished. Not delivered: {sin}. Returns received: {devoluciones}.'),
    ('reparto.escanear',        'reparto', 'titulo',   'Escanear un paquete', 'Scan a parcel'),
    ('reparto.escanear.cargar', 'reparto', 'parrafo',  'Escanea el QR de cada paquete al cargarlo.', 'Scan the QR code of each parcel as you load it.'),
    ('reparto.escanear.texto',  'reparto', 'parrafo',  'Escanea el QR al dejar un paquete en su punto de recogida.', 'Scan the QR code when you leave a parcel at its pickup point.'),
    ('reparto.camara',          'reparto', 'etiqueta', 'Imagen de la cámara', 'Camera view'),
    ('reparto.camara.abrir',    'reparto', 'boton',    'Escanear con la cámara', 'Scan with the camera'),
    ('reparto.camara.cerrar',   'reparto', 'boton',    'Cerrar la cámara', 'Close the camera'),
    ('reparto.camara.sin_permiso','reparto','error',   'No se puede usar la cámara. Escribe el número de seguimiento.', 'The camera cannot be used. Type the tracking number.'),
    ('reparto.codigo_manual',   'reparto', 'etiqueta', 'O escribe el número de seguimiento', 'Or type the tracking number'),
    ('reparto.registrar',       'reparto', 'boton',    'Registrar', 'Record'),
    ('reparto.escaneado',       'reparto', 'mensaje',  '{numero}: {estado}.', '{numero}: {estado}.'),
    ('reparto.mapa',            'reparto', 'etiqueta', 'Mapa de tu ruta', 'Map of your route'),
    ('reparto.paradas',         'reparto', 'titulo',   'Paradas', 'Stops'),
    ('reparto.ver_mapa',        'reparto', 'boton',    'Ver el mapa de la ruta', 'Show the route map'),
    ('reparto.hechas',          'reparto', 'boton',    'Paradas hechas ({n})', 'Stops done ({n})'),
    ('reparto.sin_paradas',     'reparto', 'mensaje',  'Tu ruta no tiene paradas.', 'Your route has no stops.'),
    ('reparto.sin_ruta',        'reparto', 'mensaje',  'Hoy no tienes ninguna ruta asignada.', 'You have no route assigned today.'),
    ('reparto.en_punto',        'reparto', 'etiqueta', 'en el punto {punto}', 'at pickup point {punto}'),
    ('reparto.llamar',          'reparto', 'enlace',   'Llamar al {telefono}', 'Call {telefono}'),
    ('reparto.entregar',        'reparto', 'boton',    'Entregar', 'Deliver'),
    ('reparto.dejar_en_punto',  'reparto', 'boton',    'Dejar en el punto', 'Leave at the point'),
    ('reparto.no_entregado',    'reparto', 'boton',    'No se ha podido entregar', 'Could not deliver'),
    ('reparto.recoger',         'reparto', 'boton',    'Recogida', 'Collected'),
    ('reparto.recogida',        'reparto', 'mensaje',  'Devolución de {numero} recogida.', 'Return of {numero} collected.'),
    ('reparto.cerrar',          'reparto', 'boton',    'Cerrar', 'Close'),
    ('reparto.entrega.titulo',  'reparto', 'titulo',   'Entrega de {numero}', 'Delivery of {numero}'),
    ('reparto.entrega.codigo',  'reparto', 'etiqueta', 'Código de entrega', 'Delivery code'),
    ('reparto.entrega.codigo.ayuda','reparto','ayuda', 'Las 4 cifras que tiene el destinatario en su seguimiento.', 'The 4 digits the recipient has in their tracking.'),
    ('reparto.entrega.dni',     'reparto', 'etiqueta', 'DNI o NIE de quien lo recoge', 'ID (DNI or NIE) of who collects it'),
    ('reparto.entrega.firma',   'reparto', 'etiqueta', 'Firma de quien lo recoge', 'Signature of who collects it'),
    ('reparto.entrega.borrar_firma','reparto','boton', 'Borrar la firma', 'Clear the signature'),
    ('reparto.entrega.confirmar','reparto','boton',    'Confirmar la entrega', 'Confirm delivery'),
    ('reparto.entrega.falta_codigo','reparto','error', 'Escribe las 4 cifras del código de entrega.', 'Enter the 4 digits of the delivery code.'),
    ('reparto.entrega.falta_dni','reparto','error',    'Escribe el DNI o NIE de quien lo recoge.', 'Enter the ID of who collects it.'),
    ('reparto.entrega.falta_firma','reparto','error',  'Falta la firma de quien lo recoge.', 'The signature of who collects it is missing.'),
    ('reparto.entregado',       'reparto', 'mensaje',  '{numero} entregado.', '{numero} delivered.'),
    ('reparto.incidencia.titulo','reparto','titulo',   'No se ha podido entregar {numero}', 'Could not deliver {numero}'),
    ('reparto.incidencia.que',  'reparto', 'etiqueta', 'Qué ha pasado', 'What happened'),
    ('reparto.incidencia.ausente','reparto','etiqueta','No había nadie', 'Nobody was there'),
    ('reparto.incidencia.direccion_incorrecta','reparto','etiqueta','La dirección está mal', 'The address is wrong'),
    ('reparto.incidencia.rechazado','reparto','etiqueta','No lo quieren', 'They refused it'),
    ('reparto.incidencia.danado','reparto','etiqueta', 'Está dañado', 'It is damaged'),
    ('reparto.incidencia.perdido','reparto','etiqueta','No lo encuentro', 'I cannot find it'),
    ('reparto.incidencia.otro', 'reparto', 'etiqueta', 'Otra cosa', 'Something else'),
    ('reparto.incidencia.nota', 'reparto', 'etiqueta', 'Nota para logística (opcional)', 'Note for logistics (optional)'),
    ('reparto.incidencia.enviar','reparto','boton',    'Avisar a logística', 'Tell logistics'),
    ('reparto.incidencia.enviada','reparto','mensaje', 'Logística ya lo sabe. El paquete sigue en tu ruta.', 'Logistics has been told. The parcel stays on your route.'),
    ('reparto.solicitudes',     'reparto', 'titulo',   'Escribir a la oficina', 'Write to the office'),
    ('reparto.solicitudes.texto','reparto','parrafo',  'Para pedir un cambio de datos, contar un problema o cualquier otra cosa. Aquí verás la respuesta.', 'To ask for a change of details, report a problem or anything else. You will see the answer here.'),
    ('reparto.solicitudes.vacio','reparto','mensaje',  'Todavía no has escrito a la oficina.', 'You have not written to the office yet.'),
    ('reparto.solicitud.tipo',  'reparto', 'etiqueta', 'De qué trata', 'What it is about'),
    ('reparto.solicitud.incidencia','reparto','etiqueta','Un problema', 'A problem'),
    ('reparto.solicitud.cambio_datos','reparto','etiqueta','Cambiar mis datos', 'Change my details'),
    ('reparto.solicitud.otro',  'reparto', 'etiqueta', 'Otra cosa', 'Something else'),
    ('reparto.solicitud.asunto','reparto', 'etiqueta', 'Asunto', 'Subject'),
    ('reparto.solicitud.mensaje','reparto','etiqueta', 'Mensaje', 'Message'),
    ('reparto.solicitud.enviar','reparto', 'boton',    'Enviar', 'Send'),
    ('reparto.solicitud.enviada','reparto','mensaje',  'Enviado. Te responderán aquí.', 'Sent. They will answer here.'),
    ('reparto.solicitud.falta', 'reparto', 'error',    'Escribe el asunto y el mensaje.', 'Enter the subject and the message.');

-- Fase 8: punto de recogida, empresa colaboradora y altas de puntos
INSERT IGNORE INTO pantalla (codigo, nombre, area, plataforma, ruta, orden) VALUES
    ('punto',         'Mi punto de recogida',            'punto',     'web', '/punto',            32),
    ('empresa',       'Facturas y solicitudes (empresa)', 'empresa',   'web', '/cuenta/empresa',   33),
    ('altas_puntos',  'Altas de puntos de recogida',     'logistica', 'web', '/logistica/puntos', 34);

INSERT INTO t_texto (clave, pantalla, tipo, es, en) VALUES
    ('punto.titulo',            'punto', 'titulo',   'Mi punto de recogida', 'My pickup point'),
    ('punto.abrir',             'punto', 'boton',    'Abrir mi punto de recogida', 'Open my pickup point'),
    ('punto.entregar',          'punto', 'titulo',   'Entregar un paquete', 'Hand over a parcel'),
    ('punto.entregar.texto',    'punto', 'parrafo',  'Escanea el QR del paquete o escribe su número. Después pide el código de recogida, el DNI y la firma.', 'Scan the parcel QR code or type its number. Then ask for the pickup code, the ID and the signature.'),
    ('punto.continuar',         'punto', 'boton',    'Continuar', 'Continue'),
    ('punto.entregar.paquete',  'punto', 'parrafo',  'Paquete {numero}', 'Parcel {numero}'),
    ('punto.devolucion',        'punto', 'titulo',   'Recibir una devolución', 'Receive a return'),
    ('punto.devolucion.texto',  'punto', 'parrafo',  'El cliente te deja un paquete que ya recibió. Un repartidor pasará a recogerlo.', 'The customer leaves you a parcel they already received. A driver will come to collect it.'),
    ('punto.devolucion.motivo', 'punto', 'etiqueta', 'Motivo de la devolución', 'Reason for the return'),
    ('punto.devolucion.recibir','punto', 'boton',    'Recibir la devolución', 'Receive the return'),
    ('punto.devolucion.recibida','punto','mensaje',  'Devolución de {numero} recibida. Imprime su etiqueta y pégala en el paquete.', 'Return of {numero} received. Print its label and stick it on the parcel.'),
    ('punto.devolucion.falta',  'punto', 'error',    'Escribe el número de seguimiento y el motivo.', 'Enter the tracking number and the reason.'),
    ('punto.espera',            'punto', 'titulo',   'Paquetes en espera ({n})', 'Parcels waiting ({n})'),
    ('punto.espera.vacio',      'punto', 'mensaje',  'No hay paquetes esperando en tu punto.', 'No parcels are waiting at your point.'),
    ('punto.espera.dias',       'punto', 'etiqueta', 'Lleva {dias} días en tu punto.', 'It has been at your point for {dias} days.'),
    ('punto.espera.fuera',      'punto', 'aviso',    'Lleva {dias} días: ha pasado el plazo de {plazo} días.', 'It has been {dias} days: the {plazo}-day limit has passed.'),
    ('punto.de',                'punto', 'etiqueta', 'Envío de {empresa}', 'Shipped by {empresa}'),
    ('punto.devoluciones',      'punto', 'titulo',   'Devoluciones recibidas', 'Returns received'),
    ('punto.devoluciones.vacio','punto', 'mensaje',  'Todavía no has recibido devoluciones.', 'You have not received any returns yet.'),
    ('punto.devolver_a',        'punto', 'etiqueta', 'Devolver a {empresa}', 'Return to {empresa}'),
    ('punto.etiqueta',          'punto', 'boton',    'Imprimir etiqueta', 'Print label'),
    ('punto.etiqueta.titulo',   'punto', 'titulo',   'Etiqueta de {numero}', 'Label for {numero}'),
    ('punto.etiqueta.qr',       'punto', 'etiqueta', 'Código QR del paquete {numero}', 'QR code of parcel {numero}'),
    ('punto.etiqueta.imprimir', 'punto', 'boton',    'Imprimir', 'Print'),
    ('punto.etiqueta.recoger',  'punto', 'etiqueta', 'Para recoger en este punto', 'To collect at this point'),
    ('punto.etiqueta.devolucion','punto','etiqueta', 'Devolución: entregar al repartidor', 'Return: hand over to the driver'),
    ('punto.comisiones',        'punto', 'titulo',   'Comisiones', 'Commissions'),
    ('punto.comisiones.resumen','punto', 'parrafo',  'Pendiente de cobro: {pendiente}. Cobrado: {pagada}.', 'Pending: {pendiente}. Paid: {pagada}.'),
    ('punto.comisiones.porcentaje','punto','parrafo','Cobras el {n} % de la tarifa por cada entrega y cada devolución.', 'You earn {n} % of the rate for each handover and each return.'),
    ('punto.comisiones.vacio',  'punto', 'mensaje',  'Todavía no tienes comisiones.', 'You have no commissions yet.'),
    ('punto.col.fecha',         'punto', 'etiqueta', 'Fecha', 'Date'),
    ('punto.col.importe',       'punto', 'etiqueta', 'Importe', 'Amount'),

    ('empresa.titulo',          'empresa', 'titulo',   'Facturas y solicitudes', 'Invoices and requests'),
    ('empresa.volver',          'empresa', 'enlace',   'Volver a mi cuenta', 'Back to my account'),
    ('empresa.cobro',           'empresa', 'titulo',   'Pendiente de pago', 'Pending payment'),
    ('empresa.cobro.acumulado', 'empresa', 'parrafo',  'Tienes cobro acumulado: lo pendiente se cobra junto el día {dia} de cada mes. Próximo cobro: {fecha}.', 'You have accumulated billing: everything pending is charged together on day {dia} of each month. Next charge: {fecha}.'),
    ('empresa.cobro.inmediato', 'empresa', 'parrafo',  'Cada factura se paga por separado según su forma de pago.', 'Each invoice is paid separately according to its payment method.'),
    ('validar.iban', 'validar', 'error', 'Revisa el IBAN: alguna cifra no cuadra.', 'Check the IBAN: some of the digits are wrong.'),
    ('empresa.banco', 'empresa', 'titulo', 'Cobro en tu cuenta bancaria', 'Payment from your bank account'),
    ('empresa.banco.texto', 'empresa', 'parrafo', 'Danos una cuenta y el día de cobro te cargaremos los envíos que no hayas pagado con tarjeta.', 'Give us an account and on your billing day we will charge the shipments you have not paid by card.'),
    ('empresa.banco.iban', 'empresa', 'etiqueta', 'IBAN', 'IBAN'),
    ('empresa.banco.autorizo', 'empresa', 'etiqueta', 'Autorizo a amaSón a enviar recibos a mi banco y a mi banco a cargarlos en esta cuenta. Puedo pedir a mi banco la devolución de un recibo en las 8 semanas siguientes al cargo.', 'I authorise amaSón to send direct debits to my bank and my bank to debit this account. I can ask my bank for a refund within 8 weeks of the debit.'),
    ('empresa.banco.autorizo.falta', 'empresa', 'error', 'Marca la casilla para autorizar el cobro.', 'Tick the box to authorise the payment.'),
    ('empresa.banco.guardar', 'empresa', 'boton', 'Autorizar el cobro', 'Authorise payment'),
    ('empresa.banco.guardada', 'empresa', 'mensaje', 'Cuenta guardada. Ahí te cobraremos los envíos en tu día de cobro.', 'Account saved. We will charge your shipments there on your billing day.'),
    ('empresa.banco.activa', 'empresa', 'parrafo', 'Te cobramos en la cuenta {iban}, autorizada el {fecha}.', 'We charge the account {iban}, authorised on {fecha}.'),
    ('empresa.banco.quitar', 'empresa', 'boton', 'Quitar la cuenta', 'Remove account'),
    ('empresa.banco.quitar.mensaje', 'empresa', 'mensaje', 'Dejaremos de cobrarte en esta cuenta. Los envíos pendientes los tendrás que pagar con tarjeta.', 'We will stop charging this account. You will have to pay pending shipments by card.'),
    ('empresa.banco.quitada', 'empresa', 'mensaje', 'Cuenta quitada.', 'Account removed.'),
    ('empresa.facturas',        'empresa', 'titulo',   'Facturas', 'Invoices'),
    ('empresa.facturas.vacio',  'empresa', 'mensaje',  'Todavía no tienes facturas.', 'You have no invoices yet.'),
    ('empresa.col.numero',      'empresa', 'etiqueta', 'Factura', 'Invoice'),
    ('empresa.col.total',       'empresa', 'etiqueta', 'Total', 'Total'),
    ('empresa.col.pagado',      'empresa', 'etiqueta', 'Pagado', 'Paid'),
    ('empresa.col.vence',       'empresa', 'etiqueta', 'Vence', 'Due'),
    ('reparto.solicitud.presupuesto','empresa','etiqueta','Pedir un presupuesto', 'Ask for a quote'),

    ('altas.titulo',            'altas_puntos', 'titulo',   'Altas de puntos de recogida', 'Pickup point sign-ups'),
    ('altas.entrada',           'altas_puntos', 'parrafo',  'Al aprobar un punto, su cuenta queda activa y se propone para la lista de confianza del correo.', 'When a point is approved, its account becomes active and it is proposed for the email trust list.'),
    ('altas.todos',             'altas_puntos', 'etiqueta', 'Todos', 'All'),
    ('altas.vacio',             'altas_puntos', 'mensaje',  'No hay puntos de recogida en este estado.', 'There are no pickup points in this status.'),
    ('altas.cif',               'altas_puntos', 'etiqueta', 'CIF', 'Tax ID'),
    ('altas.direccion',         'altas_puntos', 'etiqueta', 'Dirección', 'Address'),
    ('altas.contacto',          'altas_puntos', 'etiqueta', 'Contacto', 'Contact'),
    ('altas.horario',           'altas_puntos', 'etiqueta', 'Horario', 'Opening hours'),
    ('altas.solicitud',         'altas_puntos', 'etiqueta', 'Solicitado el', 'Requested on'),
    ('altas.aprobado_por',      'altas_puntos', 'etiqueta', 'Aprobado por', 'Approved by'),
    ('altas.comision',          'altas_puntos', 'etiqueta', 'Comisión', 'Commission'),
    ('altas.propio',            'altas_puntos', 'etiqueta', 'Punto propio, sin comisión', 'Own point, no commission'),
    ('altas.mapa',              'altas_puntos', 'etiqueta', 'En el mapa', 'On the map'),
    ('altas.mapa.si',           'altas_puntos', 'etiqueta', 'Sí', 'Yes'),
    ('altas.mapa.no',           'altas_puntos', 'etiqueta', 'No: revisa su dirección', 'No: check its address'),
    ('altas.aprobar',           'altas_puntos', 'boton',    'Aprobar', 'Approve'),
    ('altas.aprobar.titulo',    'altas_puntos', 'titulo',   '¿Aprobar {nombre}?', 'Approve {nombre}?'),
    ('altas.aprobar.mensaje',   'altas_puntos', 'mensaje',  'Podrá entrar en amaSón, recibir paquetes y cobrar comisiones. Se propondrá su correo para la lista de confianza.', 'It will be able to sign in, receive parcels and earn commissions. Its email will be proposed for the trust list.'),
    ('altas.aprobado',          'altas_puntos', 'mensaje',  '{nombre} aprobado.', '{nombre} approved.'),
    ('altas.rechazar',          'altas_puntos', 'boton',    'Rechazar', 'Reject'),
    ('altas.rechazar.titulo',   'altas_puntos', 'titulo',   '¿Rechazar {nombre}?', 'Reject {nombre}?'),
    ('altas.rechazar.mensaje',  'altas_puntos', 'mensaje',  'No podrá entrar en amaSón. Se puede aprobar más adelante.', 'It will not be able to sign in. It can be approved later.'),
    ('altas.rechazado',         'altas_puntos', 'mensaje',  '{nombre} rechazado.', '{nombre} rejected.'),
    ('altas.falta_comision',    'altas_puntos', 'error',    'Escribe la comisión, entre 0 y 100 %.', 'Enter the commission, between 0 and 100 %.');

-- Fase 9: documentos, informes, solicitudes, caja negra, empleados y ajustes
INSERT IGNORE INTO pantalla (codigo, nombre, area, plataforma, ruta, orden) VALUES
    ('oficina_documentos',  'Documentos por departamento', 'administracion', 'web', '/admin/documentos',  35),
    ('oficina_informes',    'Informes',                    'administracion', 'web', '/admin/informes',    36),
    ('oficina_solicitudes', 'Bandeja de solicitudes',      'administracion', 'web', '/admin/solicitudes', 37),
    ('oficina_caja',        'Caja negra',                  'administracion', 'web', '/admin/caja-negra',  38),
    ('oficina_empleados',   'Trabajadores y permisos',     'administracion', 'web', '/admin/empleados',   39),
    ('oficina_ajustes',     'Ajustes y tarifas',           'administracion', 'web', '/admin/ajustes',     40);

INSERT INTO t_texto (clave, pantalla, tipo, es, en) VALUES
    ('oficina.acciones',        'comun', 'etiqueta', 'Acciones', 'Actions'),
    ('oficina.buscar',          'comun', 'boton',    'Buscar', 'Search'),
    ('oficina.todos',           'comun', 'etiqueta', 'Todos', 'All'),
    ('oficina.desde',           'comun', 'etiqueta', 'Desde', 'From'),
    ('oficina.hasta',           'comun', 'etiqueta', 'Hasta', 'To'),
    ('oficina.ver',             'comun', 'boton',    'Ver', 'View'),
    ('oficina.guardar',         'comun', 'boton',    'Guardar', 'Save'),
    ('oficina.descargar',       'comun', 'boton',    'Descargar', 'Download'),
    ('oficina.sistema',         'comun', 'etiqueta', 'Sistema', 'System'),
    ('estado.correcto',         'comun', 'estado',   'Correcto', 'Success'),
    ('estado.error',            'comun', 'estado',   'Error', 'Error'),
    ('estado.eliminado',        'comun', 'estado',   'Eliminado', 'Deleted'),
    ('estado.inactivo',         'comun', 'estado',   'Desactivada', 'Deactivated'),
    ('estado.bloqueado',        'comun', 'estado',   'Bloqueada', 'Locked'),
    ('estado.provisional',      'comun', 'estado',   'Contraseña provisional', 'Temporary password'),
    ('restablecer.provisional', 'recuperar', 'aviso', 'Entras con una contraseña provisional. Elige una propia para seguir.', 'You signed in with a temporary password. Choose your own to continue.'),

    ('oficina.documentos.titulo',       'oficina_documentos', 'titulo',   'Documentos', 'Documents'),
    ('oficina.documentos.intro',        'oficina_documentos', 'parrafo',  'Los documentos de tu departamento. Cada vez que se abre uno queda en la caja negra.', 'Your department''s documents. Every time one is opened it is recorded in the activity log.'),
    ('oficina.documentos.intro_todos',  'oficina_documentos', 'parrafo',  'Los documentos de todos los departamentos. Cada vez que se abre uno queda en la caja negra.', 'Documents from every department. Every time one is opened it is recorded in the activity log.'),
    ('oficina.documentos.subir',        'oficina_documentos', 'boton',    'Subir documento', 'Upload document'),
    ('oficina.documentos.nombre',       'oficina_documentos', 'etiqueta', 'Nombre', 'Name'),
    ('oficina.documentos.tipo',         'oficina_documentos', 'etiqueta', 'Tipo', 'Type'),
    ('oficina.documentos.tipo.otro',    'oficina_documentos', 'etiqueta', 'Otro', 'Other'),
    ('oficina.documentos.tipo.factura', 'oficina_documentos', 'etiqueta', 'Factura', 'Invoice'),
    ('oficina.documentos.tipo.albaran', 'oficina_documentos', 'etiqueta', 'Albarán', 'Delivery note'),
    ('oficina.documentos.tipo.reclamacion','oficina_documentos','etiqueta','Reclamación', 'Complaint'),
    ('oficina.documentos.departamento', 'oficina_documentos', 'etiqueta', 'Departamento', 'Department'),
    ('oficina.documentos.fichero',      'oficina_documentos', 'etiqueta', 'Fichero (hasta 10 MB)', 'File (up to 10 MB)'),
    ('oficina.documentos.falta',        'oficina_documentos', 'error',    'Escribe el nombre y elige el fichero.', 'Enter the name and choose the file.'),
    ('oficina.documentos.subido_ok',    'oficina_documentos', 'mensaje',  'Documento «{nombre}» subido.', 'Document "{nombre}" uploaded.'),
    ('oficina.documentos.ver_eliminados','oficina_documentos','etiqueta', 'Ver los eliminados', 'Show deleted ones'),
    ('oficina.documentos.vacio',        'oficina_documentos', 'mensaje',  'No hay documentos con estos filtros.', 'There are no documents with these filters.'),
    ('oficina.documentos.version',      'oficina_documentos', 'etiqueta', 'Versión', 'Version'),
    ('oficina.documentos.version_n',    'oficina_documentos', 'boton',    'Versión {n}', 'Version {n}'),
    ('oficina.documentos.subido',       'oficina_documentos', 'etiqueta', 'Subido por', 'Uploaded by'),
    ('oficina.documentos.historial',    'oficina_documentos', 'boton',    'Versiones y accesos', 'Versions and access'),
    ('oficina.documentos.versiones',    'oficina_documentos', 'titulo',   'Versiones', 'Versions'),
    ('oficina.documentos.accesos',      'oficina_documentos', 'titulo',   'Registro de accesos', 'Access log'),
    ('oficina.documentos.sin_accesos',  'oficina_documentos', 'mensaje',  'Nadie lo ha abierto todavía.', 'Nobody has opened it yet.'),
    ('oficina.documentos.nueva_version','oficina_documentos', 'boton',    'Subir versión nueva', 'Upload new version'),
    ('oficina.documentos.version_ok',   'oficina_documentos', 'mensaje',  'Versión nueva de «{nombre}» guardada. La anterior sigue en el historial.', 'New version of "{nombre}" saved. The previous one stays in the history.'),
    ('oficina.documentos.eliminar',     'oficina_documentos', 'boton',    'Eliminar', 'Delete'),
    ('oficina.documentos.eliminar.titulo','oficina_documentos','titulo',  '¿Eliminar «{nombre}»?', 'Delete "{nombre}"?'),
    ('oficina.documentos.eliminar.mensaje','oficina_documentos','mensaje','Dejará de salir en la lista. El fichero y su historial se guardan, y se puede recuperar.', 'It will no longer appear in the list. The file and its history are kept, and it can be restored.'),
    ('oficina.documentos.eliminado_ok', 'oficina_documentos', 'mensaje',  '«{nombre}» eliminado.', '"{nombre}" deleted.'),
    ('oficina.documentos.recuperar',    'oficina_documentos', 'boton',    'Recuperar', 'Restore'),
    ('oficina.documentos.recuperado_ok','oficina_documentos', 'mensaje',  '«{nombre}» recuperado.', '"{nombre}" restored.'),
    ('oficina.documentos.buscar',       'oficina_documentos', 'etiqueta', 'Buscar en todas las carpetas', 'Search all folders'),
    ('oficina.documentos.orden',        'oficina_documentos', 'etiqueta', 'Ordenar por', 'Sort by'),
    ('oficina.documentos.orden.fecha',  'oficina_documentos', 'etiqueta', 'Lo más reciente', 'Most recent'),
    ('oficina.documentos.orden.nombre', 'oficina_documentos', 'etiqueta', 'Nombre', 'Name'),
    ('oficina.documentos.orden.tipo',   'oficina_documentos', 'etiqueta', 'Tipo', 'Type'),
    ('oficina.documentos.resultados',   'oficina_documentos', 'mensaje',  'Resultados de «{texto}» en todas las carpetas.', 'Results for "{texto}" in all folders.'),
    ('oficina.documentos.quitar_busqueda','oficina_documentos','boton',   'Volver a la carpeta', 'Back to the folder'),
    ('oficina.documentos.ruta',         'oficina_documentos', 'etiqueta', 'Carpeta abierta', 'Open folder'),
    ('oficina.documentos.subir_en',     'oficina_documentos', 'titulo',   'Subir un archivo a {carpeta}', 'Upload a file to {carpeta}'),
    ('oficina.documentos.fichero.ayuda','oficina_documentos', 'parrafo',  'PDF, Office u OpenOffice, texto, CSV, imágenes o ZIP. Si no escribes un nombre, se usa el del archivo.', 'PDF, Office or OpenOffice, text, CSV, images or ZIP. If you do not enter a name, the file name is used.'),
    ('oficina.documentos.falta_fichero','oficina_documentos', 'error',    'Elige el archivo que quieres subir.', 'Choose the file you want to upload.'),
    ('oficina.documentos.fichero_vacio','oficina_documentos', 'error',    'Ese archivo está vacío.', 'That file is empty.'),
    ('oficina.documentos.fichero_grande','oficina_documentos','error',    'El archivo pesa más de 10 MB.', 'The file is larger than 10 MB.'),
    ('oficina.documentos.fichero_tipo', 'oficina_documentos', 'error',    'Ese tipo de archivo no se puede subir. Valen PDF, Office u OpenOffice, texto, CSV, imágenes y ZIP.', 'That type of file cannot be uploaded. PDF, Office or OpenOffice, text, CSV, images and ZIP are allowed.'),
    ('oficina.documentos.carpeta',      'oficina_documentos', 'etiqueta', 'Carpeta', 'Folder'),
    ('oficina.documentos.carpeta_vacia','oficina_documentos', 'mensaje',  'Esta carpeta está vacía.', 'This folder is empty.'),
    ('oficina.documentos.carpeta.nueva','oficina_documentos', 'boton',    'Nueva carpeta', 'New folder'),
    ('oficina.documentos.carpeta.nueva_en','oficina_documentos','titulo', 'Nueva carpeta en {carpeta}', 'New folder in {carpeta}'),
    ('oficina.documentos.carpeta.nombre','oficina_documentos','etiqueta', 'Nombre de la carpeta', 'Folder name'),
    ('oficina.documentos.carpeta.crear','oficina_documentos', 'boton',    'Crear carpeta', 'Create folder'),
    ('oficina.documentos.carpeta.guardar','oficina_documentos','boton',   'Guardar nombre', 'Save name'),
    ('oficina.documentos.carpeta.renombrar','oficina_documentos','boton', 'Cambiar nombre', 'Rename'),
    ('oficina.documentos.carpeta.borrar','oficina_documentos','boton',    'Borrar carpeta', 'Delete folder'),
    ('oficina.documentos.carpeta.borrar.titulo','oficina_documentos','titulo','¿Borrar la carpeta «{nombre}»?', 'Delete the folder "{nombre}"?'),
    ('oficina.documentos.carpeta.borrar.mensaje','oficina_documentos','mensaje','Solo se borra si está vacía. No se puede deshacer.', 'It is only deleted if it is empty. This cannot be undone.'),
    ('oficina.documentos.carpeta.creada','oficina_documentos','mensaje',  'Carpeta «{nombre}» creada.', 'Folder "{nombre}" created.'),
    ('oficina.documentos.carpeta.renombrada','oficina_documentos','mensaje','La carpeta ahora se llama «{nombre}».', 'The folder is now called "{nombre}".'),
    ('oficina.documentos.carpeta.borrada','oficina_documentos','mensaje', 'Carpeta «{nombre}» borrada.', 'Folder "{nombre}" deleted.'),
    ('oficina.documentos.carpeta.falta','oficina_documentos', 'error',    'Escribe el nombre de la carpeta.', 'Enter the folder name.'),
    ('oficina.documentos.carpeta.no_valida','oficina_documentos','error', 'Usa hasta 60 letras, números, espacios y los signos - _ ( ) . ,', 'Use up to 60 letters, numbers, spaces and the signs - _ ( ) . ,'),
    ('oficina.documentos.donde',        'oficina_documentos', 'etiqueta', 'Dónde está', 'Location'),
    ('oficina.documentos.mover',        'oficina_documentos', 'boton',    'Mover', 'Move'),
    ('oficina.documentos.mover_a',      'oficina_documentos', 'etiqueta', 'Mover a', 'Move to'),
    ('oficina.documentos.movido_ok',    'oficina_documentos', 'mensaje',  '«{nombre}» movido a {carpeta}.', '"{nombre}" moved to {carpeta}.'),
    ('oficina.documentos.cancelar',     'oficina_documentos', 'boton',    'Cancelar', 'Cancel'),
    ('oficina.documentos.soltar',       'oficina_documentos', 'parrafo',  'Arrastra los archivos aquí o a cualquier parte de esta pantalla.', 'Drag the files here or anywhere on this screen.'),
    ('oficina.documentos.elegir',       'oficina_documentos', 'boton',    'Elegir archivos', 'Choose files'),
    ('oficina.documentos.fichero.ayuda_varios','oficina_documentos','parrafo','Puedes subir varios a la vez y cambiar el nombre y el tipo de cada uno. PDF, Office u OpenOffice, texto, CSV, imágenes o ZIP, de hasta 10 MB cada uno.', 'You can upload several at once and change the name and type of each one. PDF, Office or OpenOffice, text, CSV, images or ZIP, up to 10 MB each.'),
    ('oficina.documentos.elegidos',     'oficina_documentos', 'etiqueta', 'Archivos para subir: {n}', 'Files to upload: {n}'),
    ('oficina.documentos.quitar',       'oficina_documentos', 'boton',    'Quitar', 'Remove'),
    ('oficina.documentos.quitar_de',    'oficina_documentos', 'boton',    'Quitar {nombre}', 'Remove {nombre}'),
    ('oficina.documentos.quitar_todos', 'oficina_documentos', 'boton',    'Quitar todos', 'Remove all'),
    ('oficina.documentos.cerrar_panel', 'oficina_documentos', 'boton',    'Cerrar', 'Close'),
    ('oficina.documentos.subir_n',      'oficina_documentos', 'boton',    'Subir {n} archivos', 'Upload {n} files'),
    ('oficina.documentos.subidos_ok',   'oficina_documentos', 'mensaje',  'Se han subido {n} archivos.', '{n} files uploaded.'),
    ('oficina.documentos.no_subidos',   'oficina_documentos', 'error',    'No se han podido subir {n}. El motivo está debajo de cada uno.', '{n} could not be uploaded. The reason is shown under each one.'),
    ('oficina.documentos.revisa_archivos','oficina_documentos','error',   'Hay archivos que no se pueden subir. Quítalos de la lista y vuelve a intentarlo.', 'Some files cannot be uploaded. Remove them from the list and try again.'),

    ('oficina.informes.titulo',         'oficina_informes', 'titulo',   'Informes', 'Reports'),
    ('oficina.informes.intro',          'oficina_informes', 'parrafo',  'Cada informe se guarda y se puede descargar en CSV. El historial de pedidos cuenta todos; el de ventas, los que no se han cancelado.', 'Every report is saved and can be downloaded as CSV. Order history counts all orders; sales history counts those not cancelled.'),
    ('oficina.informes.nuevo',          'oficina_informes', 'titulo',   'Informe nuevo', 'New report'),
    ('oficina.informes.tipo',           'oficina_informes', 'etiqueta', 'Tipo', 'Type'),
    ('oficina.informes.tipo.historial_pedidos','oficina_informes','etiqueta','Historial de pedidos', 'Order history'),
    ('oficina.informes.tipo.historial_ventas', 'oficina_informes','etiqueta','Historial de ventas', 'Sales history'),
    ('oficina.informes.generar',        'oficina_informes', 'boton',    'Generar y guardar', 'Generate and save'),
    ('oficina.informes.falta',          'oficina_informes', 'error',    'Elige las dos fechas.', 'Choose both dates.'),
    ('oficina.informes.generado_ok',    'oficina_informes', 'mensaje',  'Informe guardado.', 'Report saved.'),
    ('oficina.informes.guardados',      'oficina_informes', 'titulo',   'Informes guardados', 'Saved reports'),
    ('oficina.informes.vacio',          'oficina_informes', 'mensaje',  'Todavía no hay informes guardados.', 'There are no saved reports yet.'),
    ('oficina.informes.periodo',        'oficina_informes', 'etiqueta', 'Periodo', 'Period'),
    ('oficina.informes.pedidos',        'oficina_informes', 'etiqueta', 'Pedidos', 'Orders'),
    ('oficina.informes.generado',       'oficina_informes', 'etiqueta', 'Generado por', 'Generated by'),
    ('oficina.informes.csv',            'oficina_informes', 'boton',    'Descargar CSV', 'Download CSV'),
    ('oficina.informes.resumen',        'oficina_informes', 'parrafo',  '{n} pedidos, {total} en total.', '{n} orders, {total} in total.'),
    ('oficina.informes.sin_filas',      'oficina_informes', 'mensaje',  'No hay pedidos en esas fechas.', 'There are no orders in those dates.'),
    ('oficina.informes.pedido',         'oficina_informes', 'etiqueta', 'Pedido', 'Order'),
    ('oficina.informes.cliente',        'oficina_informes', 'etiqueta', 'Cliente', 'Customer'),
    ('oficina.informes.producto',       'oficina_informes', 'etiqueta', 'Producto (SKU)', 'Product (SKU)'),

    ('oficina.solicitudes.titulo',      'oficina_solicitudes', 'titulo',   'Solicitudes', 'Requests'),
    ('oficina.solicitudes.intro',       'oficina_solicitudes', 'parrafo',  'Lo que escriben repartidores, puntos y empresas. Al responder, les llega un aviso.', 'Messages from drivers, pickup points and companies. When you reply, they get a notice.'),
    ('oficina.solicitudes.vacio',       'oficina_solicitudes', 'mensaje',  'No hay solicitudes con estos filtros.', 'There are no requests with these filters.'),
    ('oficina.solicitudes.de',          'oficina_solicitudes', 'etiqueta', 'De {de} ({rol})', 'From {de} ({rol})'),
    ('oficina.solicitudes.respuesta',   'oficina_solicitudes', 'etiqueta', 'Respuesta', 'Reply'),
    ('oficina.solicitudes.responder',   'oficina_solicitudes', 'boton',    'Responder', 'Reply'),
    ('oficina.solicitudes.en_curso',    'oficina_solicitudes', 'boton',    'Marcar en curso', 'Mark in progress'),
    ('oficina.solicitudes.en_curso_ok', 'oficina_solicitudes', 'mensaje',  '«{asunto}» en curso.', '"{asunto}" in progress.'),
    ('oficina.solicitudes.falta',       'oficina_solicitudes', 'error',    'Escribe la respuesta.', 'Write the reply.'),
    ('oficina.solicitudes.respondida_ok','oficina_solicitudes','mensaje',  'Respuesta a «{asunto}» enviada.', 'Reply to "{asunto}" sent.'),
    ('oficina.solicitudes.respondida_por','oficina_solicitudes','etiqueta','Respondida por {quien} el {fecha}', 'Answered by {quien} on {fecha}'),

    ('oficina.caja.titulo',     'oficina_caja', 'titulo',   'Caja negra', 'Activity log'),
    ('oficina.caja.intro',      'oficina_caja', 'parrafo',  'Cada acción de cada usuario, con su resultado. Solo se puede consultar: nadie puede cambiarla ni borrarla.', 'Every action of every user, with its result. It is read-only: nobody can change or delete it.'),
    ('oficina.caja.resultado',  'oficina_caja', 'etiqueta', 'Resultado', 'Result'),
    ('oficina.caja.tabla',      'oficina_caja', 'etiqueta', 'Sobre qué', 'Affected table'),
    ('oficina.caja.usuario',    'oficina_caja', 'etiqueta', 'Usuario', 'User'),
    ('oficina.caja.accion',     'oficina_caja', 'etiqueta', 'Acción', 'Action'),
    ('oficina.caja.detalle',    'oficina_caja', 'etiqueta', 'Detalle', 'Detail'),
    ('oficina.caja.total',      'oficina_caja', 'parrafo',  '{n} registros', '{n} records'),
    ('oficina.caja.vacio',      'oficina_caja', 'mensaje',  'No hay registros con estos filtros.', 'There are no records with these filters.'),

    ('oficina.empleados.titulo',        'oficina_empleados', 'titulo',   'Trabajadores', 'Staff'),
    ('oficina.empleados.intro',         'oficina_empleados', 'parrafo',  'Cuentas de los trabajadores, su estado y sus permisos. El rol trae una plantilla de permisos que se puede copiar.', 'Staff accounts, their status and permissions. Each role has a permission template you can copy.'),
    ('oficina.empleados.alta',          'oficina_empleados', 'titulo',   'Dar de alta a un trabajador', 'Add a staff member'),
    ('oficina.empleados.nombre',        'oficina_empleados', 'etiqueta', 'Nombre', 'Name'),
    ('oficina.empleados.apellidos',     'oficina_empleados', 'etiqueta', 'Apellidos', 'Surnames'),
    ('oficina.empleados.dni',           'oficina_empleados', 'etiqueta', 'DNI o NIE', 'ID number'),
    ('oficina.empleados.telefono',      'oficina_empleados', 'etiqueta', 'Teléfono', 'Phone'),
    ('oficina.empleados.cuenta',        'oficina_empleados', 'etiqueta', 'Cuenta amaSón', 'amaSón account'),
    ('oficina.empleados.cuenta.ayuda',  'oficina_empleados', 'ayuda',    'No se puede cambiar después ni volver a usar.', 'It cannot be changed later or reused.'),
    ('oficina.empleados.usuario',       'oficina_empleados', 'etiqueta', 'Nombre de usuario (opcional)', 'Username (optional)'),
    ('oficina.empleados.rol',           'oficina_empleados', 'etiqueta', 'Rol', 'Role'),
    ('oficina.empleados.puesto',        'oficina_empleados', 'etiqueta', 'Puesto', 'Job title'),
    ('oficina.empleados.password',      'oficina_empleados', 'etiqueta', 'Contraseña provisional', 'Temporary password'),
    ('oficina.empleados.password.ayuda','oficina_empleados', 'ayuda',    'Al menos 8 caracteres, con letras y números. Tendrá que cambiarla al entrar.', 'At least 8 characters, with letters and numbers. They will have to change it when signing in.'),
    ('oficina.empleados.copiar',        'oficina_empleados', 'etiqueta', 'Darle los permisos de la plantilla de su rol', 'Give them the permissions of their role template'),
    ('oficina.empleados.crear',         'oficina_empleados', 'boton',    'Dar de alta', 'Add staff member'),
    ('oficina.empleados.falta',         'oficina_empleados', 'error',    'Escribe el nombre, la cuenta, el rol y la contraseña provisional.', 'Enter the name, account, role and temporary password.'),
    ('oficina.empleados.creado_ok',     'oficina_empleados', 'mensaje',  '{nombre} dado de alta. Dale su contraseña provisional en persona.', '{nombre} added. Give them their temporary password in person.'),
    ('oficina.empleados.vacio',         'oficina_empleados', 'mensaje',  'No hay trabajadores con esa búsqueda.', 'No staff match that search.'),
    ('oficina.empleados.estado',        'oficina_empleados', 'etiqueta', 'Estado de la cuenta', 'Account status'),
    ('oficina.empleados.ultimo_acceso', 'oficina_empleados', 'etiqueta', 'Último acceso', 'Last sign-in'),
    ('oficina.empleados.nunca',         'oficina_empleados', 'etiqueta', 'Nunca', 'Never'),
    ('oficina.empleados.volver',        'oficina_empleados', 'enlace',   'Volver a los trabajadores', 'Back to staff'),
    ('oficina.empleados.cuenta_titulo', 'oficina_empleados', 'titulo',   'Cuenta', 'Account'),
    ('oficina.empleados.tu_cuenta',     'oficina_empleados', 'parrafo',  'Es tu cuenta: otra persona con este permiso tiene que cambiarla.', 'This is your account: someone else with this permission has to change it.'),
    ('oficina.empleados.activar',       'oficina_empleados', 'boton',    'Activar la cuenta', 'Activate account'),
    ('oficina.empleados.activado_ok',   'oficina_empleados', 'mensaje',  'Cuenta de {nombre} activada.', '{nombre}''s account activated.'),
    ('oficina.empleados.desactivar',    'oficina_empleados', 'boton',    'Desactivar la cuenta', 'Deactivate account'),
    ('oficina.empleados.desactivar.titulo','oficina_empleados','titulo', '¿Desactivar la cuenta de {nombre}?', 'Deactivate {nombre}''s account?'),
    ('oficina.empleados.desactivar.mensaje','oficina_empleados','mensaje','No podrá entrar y se cierran sus sesiones. La cuenta no se borra y se puede activar otra vez.', 'They will not be able to sign in and their sessions are closed. The account is not deleted and can be activated again.'),
    ('oficina.empleados.desactivado_ok','oficina_empleados', 'mensaje',  'Cuenta de {nombre} desactivada.', '{nombre}''s account deactivated.'),
    ('oficina.empleados.desbloquear',   'oficina_empleados', 'boton',    'Desbloquear', 'Unlock'),
    ('oficina.empleados.desbloqueado_ok','oficina_empleados','mensaje',  'Cuenta desbloqueada.', 'Account unlocked.'),
    ('oficina.empleados.password_nueva','oficina_empleados', 'etiqueta', 'Contraseña provisional nueva', 'New temporary password'),
    ('oficina.empleados.poner_password','oficina_empleados', 'boton',    'Poner contraseña provisional', 'Set temporary password'),
    ('oficina.empleados.password.titulo','oficina_empleados','titulo',   '¿Poner una contraseña provisional?', 'Set a temporary password?'),
    ('oficina.empleados.password.mensaje','oficina_empleados','mensaje', 'Se cierran sus sesiones y tendrá que elegir una contraseña propia al entrar.', 'Their sessions are closed and they will have to choose their own password when signing in.'),
    ('oficina.empleados.falta_password','oficina_empleados', 'error',    'Escribe la contraseña provisional.', 'Enter the temporary password.'),
    ('oficina.empleados.password_ok',   'oficina_empleados', 'mensaje',  'Contraseña provisional puesta.', 'Temporary password set.'),
    ('oficina.empleados.permisos',      'oficina_empleados', 'titulo',   'Permisos', 'Permissions'),
    ('oficina.empleados.permisos.intro','oficina_empleados', 'parrafo',  'Leer solo consulta, editar crea y cambia, y total también da de baja.', 'Read only views, edit creates and changes, and full can also remove.'),
    ('oficina.empleados.permiso',       'oficina_empleados', 'etiqueta', 'Permiso', 'Permission'),
    ('oficina.empleados.modulo',        'oficina_empleados', 'etiqueta', 'Módulo', 'Module'),
    ('oficina.empleados.nivel',         'oficina_empleados', 'etiqueta', 'Nivel', 'Level'),
    ('oficina.empleados.nivel_de',      'oficina_empleados', 'etiqueta', 'Nivel de {permiso}', 'Level for {permiso}'),
    ('oficina.empleados.nivel.leer',    'oficina_empleados', 'etiqueta', 'Leer', 'Read'),
    ('oficina.empleados.nivel.editar',  'oficina_empleados', 'etiqueta', 'Editar', 'Edit'),
    ('oficina.empleados.nivel.total',   'oficina_empleados', 'etiqueta', 'Total', 'Full'),
    ('oficina.empleados.sin_permiso',   'oficina_empleados', 'etiqueta', 'Sin permiso', 'No permission'),
    ('oficina.empleados.plantilla',     'oficina_empleados', 'etiqueta', 'Plantilla del rol', 'Role template'),
    ('oficina.empleados.guardar_permisos','oficina_empleados','boton',   'Guardar permisos', 'Save permissions'),
    ('oficina.empleados.copiar_plantilla','oficina_empleados','boton',   'Copiar la plantilla del rol', 'Copy role template'),
    ('oficina.empleados.copiar_plantilla.mensaje','oficina_empleados','mensaje','Sus permisos pasarán a ser los de la plantilla de {rol}.', 'Their permissions will become those of the {rol} template.'),
    ('oficina.empleados.permisos_ok',   'oficina_empleados', 'mensaje',  'Permisos guardados.', 'Permissions saved.'),

    ('oficina.ajustes.titulo',      'oficina_ajustes', 'titulo',   'Ajustes', 'Settings'),
    ('oficina.ajustes.intro',       'oficina_ajustes', 'parrafo',  'Valores generales de la aplicación y tarifas de envío. Cada valor mantiene su tipo: número, sí o no, hora o departamento.', 'General values and shipping rates. Each value keeps its type: number, yes or no, time or department.'),
    ('oficina.ajustes.tarifas',     'oficina_ajustes', 'titulo',   'Tarifas de envío', 'Shipping rates'),
    ('oficina.ajustes.envio',       'oficina_ajustes', 'etiqueta', 'Envío', 'Shipment'),
    ('oficina.ajustes.envio.carta', 'oficina_ajustes', 'etiqueta', 'Carta', 'Letter'),
    ('oficina.ajustes.envio.paquete','oficina_ajustes','etiqueta', 'Paquete', 'Parcel'),
    ('oficina.ajustes.peso',        'oficina_ajustes', 'etiqueta', 'Peso máximo (kg)', 'Maximum weight (kg)'),
    ('oficina.ajustes.precio',      'oficina_ajustes', 'etiqueta', 'Precio (EUR)', 'Price (EUR)'),
    ('oficina.ajustes.activa',      'oficina_ajustes', 'etiqueta', 'Activa', 'Active'),
    ('oficina.ajustes.si',          'oficina_ajustes', 'etiqueta', 'Sí', 'Yes'),
    ('oficina.ajustes.no',          'oficina_ajustes', 'etiqueta', 'No', 'No'),
    ('oficina.ajustes.tarifa_ok',   'oficina_ajustes', 'mensaje',  'Tarifa {tarifa} guardada.', 'Rate {tarifa} saved.'),
    ('oficina.ajustes.generales',   'oficina_ajustes', 'titulo',   'Ajustes generales', 'General settings'),
    ('oficina.ajustes.modificado',  'oficina_ajustes', 'etiqueta', 'Cambiado por {quien} el {fecha}', 'Changed by {quien} on {fecha}'),
    ('oficina.ajustes.guardado_ok', 'oficina_ajustes', 'mensaje',  '«{ajuste}» guardado.', '"{ajuste}" saved.');

-- Factura manual y PDF de las facturas
INSERT INTO t_texto VALUES
    ('factura.pdf',                    'admin_facturacion', 'boton',    'Descargar PDF', 'Download PDF'),
    ('factura.pdf_ok',                 'admin_facturacion', 'mensaje',  'Factura {numero} descargada.', 'Invoice {numero} downloaded.'),
    ('factura_manual.titulo',          'admin_facturacion', 'titulo',   'Nueva factura manual', 'New manual invoice'),
    ('factura_manual.intro',           'admin_facturacion', 'parrafo',  'Para cobrar algo que no se ha pedido en la tienda. Se guarda con su albarán y un pedido ya entregado, y sale en facturación y en los informes.', 'To charge for something not ordered in the shop. It is saved with its delivery note and an order already delivered, and it shows in billing and reports.'),
    ('factura_manual.cliente',         'admin_facturacion', 'titulo',   'Cliente', 'Customer'),
    ('factura_manual.buscar',          'admin_facturacion', 'etiqueta', 'Nombre, NIF o CIF, correo o teléfono', 'Name, tax ID, email or phone'),
    ('factura_manual.minimo',          'admin_facturacion', 'mensaje',  'Escribe al menos 3 letras o números.', 'Type at least 3 letters or numbers.'),
    ('factura_manual.encontrados',     'admin_facturacion', 'mensaje',  'Clientes encontrados: {n}.', 'Customers found: {n}.'),
    ('factura_manual.ninguno',         'admin_facturacion', 'mensaje',  'No hay ningún cliente con esos datos. Dalo de alta en Clientes.', 'No customer matches. Add them in Customers.'),
    ('factura_manual.elegir',          'admin_facturacion', 'boton',    'Elegir', 'Choose'),
    ('factura_manual.elegir_a',        'admin_facturacion', 'boton',    'Elegir a {nombre}', 'Choose {nombre}'),
    ('factura_manual.cambiar_cliente', 'admin_facturacion', 'boton',    'Cambiar de cliente', 'Change customer'),
    ('factura_manual.lineas',          'admin_facturacion', 'titulo',   'Conceptos', 'Items'),
    ('factura_manual.linea_n',         'admin_facturacion', 'etiqueta', 'Concepto {n}', 'Item {n}'),
    ('factura_manual.concepto',        'admin_facturacion', 'etiqueta', 'Concepto', 'Description'),
    ('factura_manual.concepto.ayuda', 'admin_facturacion', 'parrafo', 'Escribe dos letras y elige un producto, un envío o un concepto que ya se haya facturado. Rellena el precio y el IVA, que puedes cambiar. También puedes escribir otro concepto.', 'Type two letters and choose a product, a shipping rate or a concept already invoiced. It fills in the price and VAT, which you can change. You can also type another concept.'),
    ('factura_manual.sugerencias',     'admin_facturacion', 'etiqueta', 'Conceptos encontrados', 'Concepts found'),
    ('factura_manual.sugerencia.producto','admin_facturacion','etiqueta','Producto', 'Product'),
    ('factura_manual.sugerencia.envio', 'admin_facturacion', 'etiqueta', 'Envío', 'Shipping'),
    ('factura_manual.sugerencia.anterior','admin_facturacion','etiqueta','Ya facturado', 'Invoiced before'),
    ('factura_manual.cantidad',        'admin_facturacion', 'etiqueta', 'Cantidad', 'Quantity'),
    ('factura_manual.precio',          'admin_facturacion', 'etiqueta', 'Precio sin IVA (€)', 'Price before VAT (€)'),
    ('factura_manual.iva',             'admin_facturacion', 'etiqueta', 'IVA (%)', 'VAT (%)'),
    ('factura_manual.quitar',          'admin_facturacion', 'boton',    'Quitar', 'Remove'),
    ('factura_manual.quitar_n',        'admin_facturacion', 'boton',    'Quitar el concepto {n}', 'Remove item {n}'),
    ('factura_manual.anadir',          'admin_facturacion', 'boton',    'Añadir otro concepto', 'Add another item'),
    ('factura_manual.forma_pago',      'admin_facturacion', 'etiqueta', 'Forma de pago', 'Payment method'),
    ('factura_manual.observaciones',   'admin_facturacion', 'etiqueta', 'Observaciones del albarán (opcional)', 'Delivery note remarks (optional)'),
    ('factura_manual.total',           'admin_facturacion', 'parrafo',  'Base {base}, total con IVA {total}', 'Net {base}, total with VAT {total}'),
    ('factura_manual.crear',           'admin_facturacion', 'boton',    'Crear la factura', 'Create invoice'),
    ('factura_manual.falta_cliente',   'admin_facturacion', 'error',    'Elige el cliente.', 'Choose the customer.'),
    ('factura_manual.falta_linea',     'admin_facturacion', 'error',    'Cada concepto necesita su texto, una cantidad mayor que cero y su precio.', 'Each item needs a description, a quantity above zero and a price.');

INSERT INTO t_texto VALUES
    ('correo.hilo',                'correo', 'titulo',   'Conversación', 'Conversation'),
    ('correo.hilo.texto',          'correo', 'titulo',   'Conversación: {n} correos', 'Conversation: {n} emails'),
    ('correo.hilo.este',           'correo', 'etiqueta', 'el que estás leyendo', 'the one you are reading');

INSERT INTO t_texto VALUES
    ('correo.marcar_no_leido',     'correo', 'boton',    'Marcar como no leído', 'Mark as unread'),
    ('correo.marcado_no_leido',    'correo', 'mensaje',  'Marcado como no leído.', 'Marked as unread.'),
    ('correo.a_enviados',          'correo', 'boton',    'Volver a Enviados', 'Back to Sent'),
    ('contactos.titulo',           'correo', 'titulo',   'Pedir un contacto', 'Request a contact'),
    ('contactos.intro',            'correo', 'texto',    'Para escribir a alguien de fuera tiene que estar en la lista de confianza. Pide que lo añadan y explica por qué: lo decide administración.', 'To write to someone outside, they must be on the trusted list. Ask for them to be added and say why: administration decides.'),
    ('contactos.pedir',            'correo', 'titulo',   'Nueva petición', 'New request'),
    ('contactos.motivo',           'correo', 'etiqueta', 'Por qué necesitas escribirle', 'Why you need to write to them'),
    ('contactos.enviar',           'correo', 'boton',    'Pedir que lo añadan', 'Ask to add them'),
    ('contactos.sin_permiso',      'correo', 'aviso',    'No tienes permiso para escribir fuera de la empresa, así que no puedes pedir contactos.', 'You are not allowed to write outside the company, so you cannot request contacts.'),
    ('contactos.mias',             'correo', 'titulo',   'Lo que has pedido', 'Your requests'),
    ('contactos.vacio',            'correo', 'texto',    'Todavía no has pedido ningún contacto.', 'You have not requested any contacts yet.'),
    ('contactos.motivo_dado',      'correo', 'etiqueta', 'Motivo: {motivo}', 'Reason: {motivo}'),
    ('contactos.pedido_el',        'correo', 'etiqueta', 'Pedido el {fecha}.', 'Requested on {fecha}.'),
    ('contactos.pedido',           'correo', 'mensaje',  'Has pedido añadir {email}. Te avisaremos cuando administración lo decida.', 'You asked to add {email}. Administration will decide.'),
    ('contactos.error.cargar',     'correo', 'error',    'No se han podido cargar tus peticiones.', 'Your requests could not be loaded.'),
    ('contactos.error.faltan',     'correo', 'error',    'Escribe el correo y por qué necesitas escribirle.', 'Enter the email and why you need to write to them.'),
    ('lista_confianza.origen.solicitud_empleado','lista_confianza','etiqueta','Lo pidió un trabajador', 'Requested by an employee'),
    ('lista_confianza.solicitado', 'lista_confianza', 'etiqueta', 'Lo pidió {quien}: {motivo}', '{quien} asked for it: {motivo}'),
    ('lista_confianza.descartar',  'lista_confianza', 'boton', 'Descartar este correo', 'Discard this email'),
    ('lista_confianza.descartar.titulo', 'lista_confianza', 'titulo', 'Descartar el correo', 'Discard the email'),
    ('lista_confianza.descartar.mensaje', 'lista_confianza', 'texto', 'El correo «{asunto}» no se entregará a nadie. El contacto sigue como está. No se puede deshacer.', 'The email "{asunto}" will not be delivered to anyone. The contact stays as it is. This cannot be undone.'),
    ('lista_confianza.descartado', 'lista_confianza', 'mensaje', 'Correo descartado.', 'Email discarded.');

-- Navegación del área de empleado por categorías (barra superior, menú lateral, resumen de cada categoría e inicio)
INSERT IGNORE INTO pantalla (codigo, nombre, area, plataforma, ruta, orden) VALUES
    ('area',              'Resumen de cada categoría', 'comun', 'web', '/area/:categoria', 41);

INSERT INTO t_texto VALUES
    ('categoria.ventas',                 'area', 'menu',     'Ventas', 'Sales'),
    ('categoria.ventas.texto',           'area', 'parrafo',  'Pedidos de los clientes, sus fichas y las reclamaciones.', 'Customer orders, customer records and complaints.'),
    ('categoria.compras',                'area', 'menu',     'Compras', 'Purchasing'),
    ('categoria.compras.texto',          'area', 'parrafo',  'Catálogo de la tienda y lo que se compra a los proveedores.', 'The shop catalogue and what is bought from suppliers.'),
    ('categoria.contabilidad',           'area', 'menu',     'Contabilidad', 'Accounting'),
    ('categoria.contabilidad.texto',     'area', 'parrafo',  'Del albarán a la factura y el cobro, con sus informes.', 'From delivery note to invoice and payment, with reports.'),
    ('categoria.logistica',              'area', 'menu',     'Logística', 'Logistics'),
    ('categoria.logistica.texto',        'area', 'parrafo',  'Rutas, furgonetas, entregas y puntos de recogida.', 'Routes, vans, deliveries and pickup points.'),
    ('categoria.administracion',         'area', 'menu',     'Administración', 'Administration'),
    ('categoria.administracion.texto',   'area', 'parrafo',  'Trabajadores, peticiones, contactos externos, ajustes y registro de actividad.', 'Staff, requests, external contacts, settings and activity log.'),
    ('seccion.pedidos.texto',            'area', 'parrafo',  'Pedidos de la tienda y por teléfono.', 'Shop and phone orders.'),
    ('seccion.clientes.texto',           'area', 'parrafo',  'Fichas de clientes y formas de pago especiales.', 'Customer records and special payment methods.'),
    ('seccion.empresas.texto',           'area', 'parrafo',  'Fichas de las empresas colaboradoras.', 'Partner company records.'),
    ('seccion.reclamaciones.texto',      'area', 'parrafo',  'Reclamaciones de los clientes y su documento.', 'Customer complaints and their document.'),
    ('seccion.productos.texto',          'area', 'parrafo',  'Catálogo, precios y stock.', 'Catalogue, prices and stock.'),
    ('seccion.categorias.texto',         'area', 'parrafo',  'Categorías de la tienda.', 'Shop categories.'),
    ('seccion.proveedores.texto',        'area', 'parrafo',  'Fichas de los proveedores.', 'Supplier records.'),
    ('seccion.compras',                  'area', 'menu',     'Pedidos a proveedores', 'Supplier orders'),
    ('seccion.compras.texto',            'area', 'parrafo',  'Compras hechas a los proveedores y su estado.', 'Purchases from suppliers and their status.'),
    ('seccion.albaranes.texto',          'area', 'parrafo',  'Albaranes de los pedidos enviados.', 'Delivery notes for shipped orders.'),
    ('seccion.facturas.texto',           'area', 'parrafo',  'Facturas, anulaciones y facturas a mano.', 'Invoices, cancellations and manual invoices.'),
    ('seccion.pagos.texto',              'area', 'parrafo',  'Cobros, enlaces de pago y reembolsos.', 'Payments, payment links and refunds.'),
    ('seccion.informes.texto',           'area', 'parrafo',  'Historial de pedidos y ventas, en CSV.', 'Order and sales history, as CSV.'),
    ('seccion.mapa.texto',               'area', 'parrafo',  'Furgonetas en directo y simulador.', 'Live vans and simulator.'),
    ('seccion.rutas.texto',              'area', 'parrafo',  'Proponer y revisar rutas, vehículos y repartidores.', 'Plan and review routes, vehicles and drivers.'),
    ('seccion.pruebas.texto',            'area', 'parrafo',  'DNI, hora, firma e historial de cada paquete.', 'ID, time, signature and history of each parcel.'),
    ('seccion.puntos.texto',             'area', 'parrafo',  'Aprobar o rechazar puntos de recogida.', 'Approve or reject pickup points.'),
    ('seccion.empleados.texto',          'area', 'parrafo',  'Altas, cuentas y permisos.', 'New staff, accounts and permissions.'),
    ('seccion.solicitudes.texto',        'area', 'parrafo',  'Peticiones de repartidores, puntos y empresas.', 'Requests from drivers, pickup points and companies.'),
    ('seccion.lista_confianza.texto',    'area', 'parrafo',  'Contactos externos del correo.', 'External email contacts.'),
    ('seccion.ajustes.texto',            'area', 'parrafo',  'Valores generales y tarifas.', 'General values and rates.'),
    ('seccion.caja_negra.texto',         'area', 'parrafo',  'Registro de todas las acciones.', 'Log of every action.'),
    ('empleado.inicio',                  'empleado', 'menu',     'Inicio', 'Home'),
    ('empleado.categorias',              'empleado', 'etiqueta', 'Categorías', 'Categories'),
    ('empleado.secciones_de',            'empleado', 'etiqueta', 'Secciones de {categoria}', '{categoria} sections'),
    ('empleado.resumen',                 'empleado', 'menu',     'Resumen', 'Overview'),
    ('empleado.alertas_sin_leer',        'empleado', 'etiqueta', 'Alertas: {n} sin leer', 'Alerts: {n} unread'),
    ('empleado.correos_sin_leer',        'empleado', 'etiqueta', 'Correo: {n} sin leer', 'Email: {n} unread'),
    ('panel.saludo.manana',              'admin_panel', 'titulo',  'Buenos días, {nombre}', 'Good morning, {nombre}'),
    ('panel.saludo.tarde',               'admin_panel', 'titulo',  'Buenas tardes, {nombre}', 'Good afternoon, {nombre}'),
    ('panel.saludo.noche',               'admin_panel', 'titulo',  'Buenas noches, {nombre}', 'Good evening, {nombre}'),
    ('panel.tareas',                     'admin_panel', 'titulo',  'Tareas del día', 'Today''s tasks'),
    ('panel.sin_tareas',                 'admin_panel', 'mensaje', 'No tienes nada pendiente hoy.', 'You have nothing pending today.'),
    ('panel.areas',                      'admin_panel', 'titulo',  'Tus áreas', 'Your areas'),
    ('panel.archivos',                   'admin_panel', 'boton',   'Abrir los archivos', 'Open the files'),
    ('archivos.destino.titulo',          'admin_facturacion', 'titulo',  'Guardar en Archivos', 'Save to Files'),
    ('archivos.destino.carpeta',         'admin_facturacion', 'etiqueta','Carpeta', 'Folder'),
    ('archivos.destino.principal',       'admin_facturacion', 'etiqueta','Carpeta principal', 'Main folder'),
    ('archivos.destino.guardar',         'admin_facturacion', 'boton',   'Guardar el PDF aquí', 'Save the PDF here'),
    ('archivos.destino.ir',              'admin_facturacion', 'boton',   'Abrir Archivos', 'Open Files'),
    ('archivos.destino.guardada',        'admin_facturacion', 'mensaje', 'PDF guardado en Archivos, en la carpeta «{carpeta}».', 'PDF saved to Files, in the «{carpeta}» folder.'),
    ('archivos.destino.guardada_principal','admin_facturacion','mensaje','PDF guardado en Archivos, en la carpeta principal.', 'PDF saved to Files, in the main folder.'),
    ('archivos.destino.error',           'admin_facturacion', 'error',   'No se han podido cargar las carpetas.', 'The folders could not be loaded.'),
    ('panel.abrir',                      'area',        'enlace',  'Abrir', 'Open');

-- Comisiones de los puntos de recogida (contabilidad)
INSERT INTO t_texto VALUES
    ('seccion.comisiones.texto',         'area', 'parrafo', 'Lo que se debe a cada punto de recogida y su pago.', 'What each pick-up point is owed, and paying it.'),
    ('comisiones.titulo',                'admin_facturacion', 'titulo',   'Comisiones de los puntos', 'Pick-up point commissions'),
    ('comisiones.entrada',               'admin_facturacion', 'parrafo',  'Cada punto de recogida colaborador cobra un porcentaje de la tarifa por cada entrega y cada devolución que pasa por él. Aquí ves lo que se le debe a cada uno y lo marcas como pagado.', 'Each partner pick-up point earns a percentage of the rate for every handover and every return that goes through it. Here you see what each one is owed and mark it as paid.'),
    ('comisiones.por_punto',             'admin_facturacion', 'titulo',   'Por punto', 'By point'),
    ('comisiones.total_pendiente',       'admin_facturacion', 'parrafo',  'Pendiente de pagar en total: {importe}.', 'Total still to pay: {importe}.'),
    ('comisiones.sin_puntos',            'admin_facturacion', 'mensaje',  'Ningún punto tiene comisiones todavía.', 'No point has any commissions yet.'),
    ('comisiones.detalle',               'admin_facturacion', 'titulo',   'Una a una', 'One by one'),
    ('comisiones.col.punto',             'admin_facturacion', 'etiqueta', 'Punto', 'Point'),
    ('comisiones.col.porcentaje',        'admin_facturacion', 'etiqueta', 'Comisión', 'Rate'),
    ('comisiones.col.pendientes',        'admin_facturacion', 'etiqueta', 'Pendientes', 'Pending'),
    ('comisiones.col.por_pagar',         'admin_facturacion', 'etiqueta', 'Por pagar', 'To pay'),
    ('comisiones.col.pagado',            'admin_facturacion', 'etiqueta', 'Pagado', 'Paid'),
    ('comisiones.col.paquete',           'admin_facturacion', 'etiqueta', 'Paquete', 'Parcel'),
    ('comisiones.porcentaje',            'admin_facturacion', 'etiqueta', '{n} %', '{n} %'),
    ('comisiones.ver',                   'admin_facturacion', 'boton',    'Ver las suyas', 'Show theirs'),
    ('comisiones.pagar_punto',           'admin_facturacion', 'boton',    'Pagar lo pendiente', 'Pay what is owed'),
    ('comisiones.pagar_punto.mensaje',   'admin_facturacion', 'mensaje',  'Se marcarán como pagadas las {n} comisiones pendientes de {punto}: {importe} en total.', 'The {n} pending commissions of {punto} will be marked as paid: {importe} in total.'),
    ('comisiones.pagadas',               'admin_facturacion', 'mensaje',  'Pagadas las {n} comisiones de {punto}: {importe}.', 'Paid the {n} commissions of {punto}: {importe}.'),
    ('comisiones.marcar_pagada',         'admin_facturacion', 'boton',    'Marcar como pagada', 'Mark as paid'),
    ('comisiones.marcar_pagada.mensaje', 'admin_facturacion', 'mensaje',  'La comisión del paquete {paquete} para {punto} ({importe}) se marcará como pagada.', 'The commission for parcel {paquete} to {punto} ({importe}) will be marked as paid.'),
    ('comisiones.pagada',                'admin_facturacion', 'mensaje',  'Comisión marcada como pagada.', 'Commission marked as paid.'),
    ('comisiones.vacio',                 'admin_facturacion', 'mensaje',  'No hay comisiones con estos filtros.', 'There are no commissions with these filters.');

-- Validaciones de los formularios (frontend/src/app/core/validar.ts)
INSERT INTO t_texto VALUES
    ('validar.telefono', 'comun', 'error', 'Escribe un teléfono válido: de 9 a 15 cifras, con el prefijo si hace falta.', 'Enter a valid phone number: 9 to 15 digits, with the country code if needed.'),
    ('validar.codigo_postal', 'comun', 'error', 'Escribe un código postal válido: 5 cifras, por ejemplo 28013.', 'Enter a valid postcode: 5 digits, for example 28013.'),
    ('validar.dni', 'comun', 'error', 'El DNI o NIE no es válido. Revisa los números y la letra.', 'The DNI or NIE is not valid. Check the numbers and the letter.'),
    ('validar.cif', 'comun', 'error', 'El CIF no es válido: una letra, 7 números y un carácter de control.', 'The CIF is not valid: a letter, 7 digits and a check character.'),
    ('validar.numero', 'comun', 'error', 'Escribe un número.', 'Enter a number.'),
    ('validar.entero', 'comun', 'error', 'Tiene que ser un número sin decimales.', 'It must be a whole number.'),
    ('validar.decimales', 'comun', 'error', 'Puede tener como mucho {n} decimales.', 'It can have at most {n} decimal places.'),
    ('validar.entre', 'comun', 'error', 'Tiene que estar entre {min} y {max}.', 'It must be between {min} and {max}.'),
    ('validar.min', 'comun', 'error', 'Tiene que ser {n} o más.', 'It must be {n} or more.'),
    ('validar.max', 'comun', 'error', 'Tiene que ser {n} o menos.', 'It must be {n} or less.'),
    ('validar.fecha', 'comun', 'error', 'Escribe una fecha completa.', 'Enter a full date.'),
    ('validar.fecha_desde', 'comun', 'error', 'La fecha no puede ser anterior al {fecha}.', 'The date cannot be before {fecha}.'),
    ('validar.fecha_hasta', 'comun', 'error', 'La fecha no puede ser posterior al {fecha}.', 'The date cannot be after {fecha}.'),
    ('validar.periodo_orden', 'comun', 'error', 'La fecha final no puede ser anterior a la inicial.', 'The end date cannot be before the start date.'),
    ('validar.periodo_largo', 'comun', 'error', 'Un informe puede abarcar como mucho un año.', 'A report can cover one year at most.'),
    ('validar.imagen', 'comun', 'error', 'Escribe una dirección que empiece por https:// o por /.', 'Enter an address starting with https:// or /.'),
    ('validar.si_no', 'comun', 'error', 'Escribe true (sí) o false (no).', 'Enter true or false.'),
    ('validar.hora', 'comun', 'error', 'Escribe la hora como 08:00.', 'Enter the time like 08:00.'),
    ('validar.total_cero', 'comun', 'error', 'El total de la factura tiene que ser mayor que 0.', 'The invoice total must be more than 0.'),
    ('validar.precio_orden', 'comun', 'error', 'El precio máximo no puede ser menor que el mínimo.', 'The maximum price cannot be lower than the minimum.'),
    ('validar.adjunto_vacio', 'comun', 'error', '{nombres}: el fichero está vacío.', '{nombres}: the file is empty.'),
    ('validar.adjunto_programa', 'comun', 'error', '{nombres}: los programas no se pueden mandar por correo.', '{nombres}: programs cannot be sent by email.'),
    ('validar.adjuntos_total', 'comun', 'error', 'Los adjuntos de un correo pueden ocupar como mucho 20 MB en total.', 'The attachments of an email can take up 20 MB in total at most.');

-- Marketplace: empresas que venden en la tienda
INSERT IGNORE INTO pantalla (codigo, nombre, area, plataforma, ruta, orden) VALUES
    ('vender',            'Vender en amaSón (empresa)', 'empresa',        'web', '/cuenta/vender',    42),
    ('admin_vendedores',  'Empresas vendedoras',        'administracion', 'web', '/admin/vendedores', 43);

INSERT INTO t_texto VALUES
    ('vender.titulo', 'vender', 'titulo', 'Vender en amaSón', 'Sell on amaSón'),
    ('vender.volver', 'vender', 'enlace', 'Volver a mi cuenta', 'Back to my account'),
    ('vender.ver', 'vender', 'etiqueta', 'Qué ver', 'What to show'),
    ('vender.entrada', 'vender', 'parrafo', 'Pon tus productos en la tienda de amaSón: nosotros cobramos y los repartimos. Cuéntanos qué quieres vender y la oficina revisará tu solicitud.', 'Put your products in the amaSón shop: we take the payment and deliver them. Tell us what you want to sell and our office will review your application.'),
    ('vender.solicitud', 'vender', 'titulo', 'Solicitud para vender', 'Application to sell'),
    ('vender.que', 'vender', 'etiqueta', 'Qué quieres vender', 'What you want to sell'),
    ('vender.que.ayuda', 'vender', 'ayuda', 'Tipo de productos y cuántos, más o menos.', 'Kind of products and roughly how many.'),
    ('vender.almacen', 'vender', 'etiqueta', 'Dirección de tu almacén', 'Address of your warehouse'),
    ('vender.almacen.ayuda', 'vender', 'ayuda', 'Aquí recogeremos los productos que no guardes en amaSón.', 'We will collect here the products you do not store with amaSón.'),
    ('vender.enviar', 'vender', 'boton', 'Enviar la solicitud', 'Send the application'),
    ('vender.enviada', 'vender', 'mensaje', 'Solicitud enviada.', 'Application sent.'),
    ('vender.pendiente', 'vender', 'aviso', 'Estamos revisando tu solicitud', 'We are reviewing your application'),
    ('vender.pendiente.texto', 'vender', 'parrafo', 'La enviaste el {fecha}. Cuando la oficina la apruebe, aquí podrás publicar tus productos.', 'You sent it on {fecha}. Once our office approves it, you can publish your products here.'),
    ('vender.rechazada', 'vender', 'aviso', 'No hemos aprobado tu solicitud', 'We have not approved your application'),
    ('vender.rechazada.texto', 'vender', 'parrafo', 'Puedes corregirla y enviarla otra vez.', 'You can correct it and send it again.'),
    ('vender.de_baja', 'vender', 'aviso', 'Tu empresa no puede vender ahora', 'Your company cannot sell at the moment'),
    ('vender.de_baja.texto', 'vender', 'parrafo', 'La oficina la ha dado de baja y tus productos no salen en la tienda. Si crees que es un error, escríbenos desde', 'Our office has deactivated it and your products are not shown in the shop. If you think this is a mistake, write to us from'),
    ('vender.contacto', 'vender', 'enlace', 'Contacto', 'Contact'),
    ('vender.productos', 'vender', 'boton', 'Mis productos ({n})', 'My products ({n})'),
    ('vender.pedidos', 'vender', 'boton', 'Pedidos ({n})', 'Orders ({n})'),
    ('vender.nuevo', 'vender', 'boton', 'Publicar un producto', 'Publish a product'),
    ('vender.productos.vacio', 'vender', 'mensaje', 'Todavía no has publicado ningún producto.', 'You have not published any products yet.'),
    ('vender.resumen', 'vender', 'parrafo', '{precio} sin IVA, {stock} unidades', '{precio} excl. VAT, {stock} units'),
    ('vender.editar', 'vender', 'boton', 'Editar', 'Edit'),
    ('vender.editar_nombre', 'vender', 'titulo', 'Editar {nombre}', 'Edit {nombre}'),
    ('vender.retirar', 'vender', 'boton', 'Retirar de la tienda', 'Take off the shop'),
    ('vender.retirar.titulo', 'vender', 'titulo', '¿Retirar {nombre} de la tienda?', 'Take {nombre} off the shop?'),
    ('vender.retirar.mensaje', 'vender', 'mensaje', 'Nadie podrá comprarlo. Los pedidos ya hechos siguen adelante y puedes volver a publicarlo cuando quieras.', 'Nobody will be able to buy it. Orders already placed go ahead and you can publish it again whenever you like.'),
    ('vender.retirado', 'vender', 'mensaje', '{nombre} ya no está en la tienda.', '{nombre} is no longer in the shop.'),
    ('vender.publicar', 'vender', 'boton', 'Publicar', 'Publish'),
    ('vender.publicado', 'vender', 'mensaje', '{nombre} vuelve a estar en la tienda.', '{nombre} is back in the shop.'),
    ('vender.guardar', 'vender', 'boton', 'Guardar los cambios', 'Save changes'),
    ('vender.guardado', 'vender', 'mensaje', '{nombre} guardado.', '{nombre} saved.'),
    ('vender.cerrar', 'vender', 'boton', 'Cerrar sin guardar', 'Close without saving'),
    ('vender.con_iva', 'vender', 'ayuda', 'El cliente pagará {precio} con IVA.', 'The customer will pay {precio} with VAT.'),
    ('vender.stock', 'vender', 'etiqueta', 'Unidades que tienes', 'Units you have'),
    ('vender.origen', 'vender', 'etiqueta', 'Dónde está el producto', 'Where the product is'),
    ('vender.origen.amason', 'vender', 'etiqueta', 'En un almacén de amaSón', 'In an amaSón warehouse'),
    ('vender.origen.amason.texto', 'vender', 'ayuda', 'Nos lo traes y sale de nuestro almacén con el resto del pedido.', 'You bring it to us and it leaves our warehouse with the rest of the order.'),
    ('vender.origen.vendedor', 'vender', 'etiqueta', 'En mi almacén', 'In my warehouse'),
    ('vender.origen.vendedor.texto', 'vender', 'ayuda', 'Un repartidor pasa a recogerlo a {direccion}.', 'A driver collects it from {direccion}.'),
    ('vender.origen.falta', 'vender', 'error', 'Elige dónde está el producto.', 'Choose where the product is.'),
    ('vender.fotos', 'vender', 'etiqueta', 'Más fotos', 'More photos'),
    ('vender.vistas', 'vender', 'etiqueta', 'Fotos de cada lado', 'Photos of each side'),
    ('vender.vistas.consejo', 'vender', 'ayuda', 'La de delante es obligatoria y es la que sale en la tienda; las demás ayudan a ver cómo es. Haz cada foto con el producto entero sobre un fondo liso.', 'The front photo is required and is the one shown in the shop; the others help customers see what it is like. Take each photo with the whole product on a plain background.'),
    ('vender.vista.delante', 'vender', 'etiqueta', 'Delante', 'Front'),
    ('vender.vista.detras', 'vender', 'etiqueta', 'Detrás', 'Back'),
    ('vender.vista.arriba', 'vender', 'etiqueta', 'Arriba', 'Top'),
    ('vender.vista.abajo', 'vender', 'etiqueta', 'Abajo', 'Bottom'),
    ('vender.vista.falta', 'vender', 'error', 'Falta la foto de este lado.', 'The photo of this side is missing.'),
    ('vender.medida.alto', 'vender', 'etiqueta', 'Alto (cm)', 'Height (cm)'),
    ('vender.medida.ancho', 'vender', 'etiqueta', 'Ancho (cm)', 'Width (cm)'),
    ('vender.medida.largo', 'vender', 'etiqueta', 'Largo (cm)', 'Depth (cm)'),
    ('vender.fotos.ayuda', 'vender', 'ayuda', 'Hasta 6 fotos JPG, PNG o WebP de 5 MB como mucho. La primera es la que sale en la tienda.', 'Up to 6 JPG, PNG or WebP photos of 5 MB at most. The first one is shown in the shop.'),
    ('vender.fotos.muchas', 'vender', 'error', 'Cada producto puede tener como mucho {n} fotos.', 'Each product can have at most {n} photos.'),
    ('vender.fotos.no_vale', 'vender', 'error', '«{nombre}» no vale: tiene que ser JPG, PNG o WebP y ocupar como mucho 5 MB.', '“{nombre}” is not valid: it must be JPG, PNG or WebP and 5 MB at most.'),
    ('vender.fotos.borrar', 'vender', 'boton', 'Borrar foto', 'Delete photo'),
    ('vender.fotos.borrar.titulo', 'vender', 'titulo', '¿Borrar esta foto?', 'Delete this photo?'),
    ('vender.fotos.borrar.mensaje', 'vender', 'mensaje', 'Dejará de verse en la tienda. Para ponerla otra vez tendrás que subirla de nuevo.', 'It will no longer be shown in the shop. To use it again you will have to upload it.'),
    ('vender.fotos.borrada', 'vender', 'mensaje', 'Foto borrada.', 'Photo deleted.'),
    ('vender.pedidos.vacio', 'vender', 'mensaje', 'Todavía no se ha vendido ningún producto tuyo.', 'None of your products have been sold yet.'),
    ('vender.pedidos.tabla', 'vender', 'etiqueta', 'Pedidos de tus productos', 'Orders for your products'),
    ('vender.pedidos.estado', 'vender', 'etiqueta', 'Estado del envío', 'Shipping status'),
    ('vender.col.pedido', 'vender', 'etiqueta', 'Pedido', 'Order'),
    ('vender.col.producto', 'vender', 'etiqueta', 'Producto', 'Product'),
    ('vender.col.importe', 'vender', 'etiqueta', 'Importe sin IVA', 'Amount excl. VAT'),
    ('vender.col.sale', 'vender', 'etiqueta', 'Sale de', 'Ships from'),
    ('vendedores.titulo', 'admin_vendedores', 'titulo', 'Empresas vendedoras', 'Sellers'),
    ('vendedores.entrada', 'admin_vendedores', 'parrafo', 'Empresas que piden vender en la tienda. Solo las aprobadas pueden publicar productos.', 'Companies applying to sell in the shop. Only approved ones can publish products.'),
    ('vendedores.vacio', 'admin_vendedores', 'mensaje', 'No hay solicitudes en este estado.', 'There are no applications in this status.'),
    ('vendedores.revisado', 'admin_vendedores', 'etiqueta', 'Revisada por', 'Reviewed by'),
    ('vendedores.almacen', 'admin_vendedores', 'etiqueta', 'Dirección de su almacén', 'Address of its warehouse'),
    ('vendedores.productos', 'admin_vendedores', 'etiqueta', 'Productos en la tienda', 'Products in the shop'),
    ('vendedores.motivo', 'admin_vendedores', 'etiqueta', 'Motivo del rechazo', 'Reason for rejection'),
    ('vendedores.motivo.ayuda', 'admin_vendedores', 'ayuda', 'La empresa lo verá en su cuenta.', 'The company will see it in its account.'),
    ('vendedores.vinculada', 'admin_vendedores', 'aviso', 'Ya repartimos paquetes de {empresa} con este CIF. Al aprobarla, esta cuenta verá todos sus envíos: comprueba antes que es suya.', 'We already deliver parcels for {empresa} with this tax ID. Once approved, this account will see all its parcels: check first that it belongs to them.'),
    ('vendedores.aprobar.mensaje', 'admin_vendedores', 'mensaje', 'Podrá publicar productos en la tienda en cuanto la apruebes.', 'It will be able to publish products in the shop as soon as you approve it.'),
    ('vendedores.aprobada', 'admin_vendedores', 'mensaje', '{nombre} ya puede vender.', '{nombre} can now sell.'),
    ('vendedores.rechazada', 'admin_vendedores', 'mensaje', 'Solicitud de {nombre} rechazada.', 'Application from {nombre} rejected.'),
    ('vendedores.entrada_todas', 'admin_vendedores', 'parrafo', 'Empresas recién registradas y empresas que piden vender en la tienda. Solo las aprobadas ven sus paquetes o publican productos.', 'Newly registered companies and companies applying to sell in the shop. Only approved ones see their parcels or publish products.'),
    ('vendedores.solo_cuenta', 'admin_vendedores', 'parrafo', 'Cuenta de empresa. No ha pedido vender en la tienda.', 'Company account. It has not applied to sell in the shop.'),
    ('vendedores.aprobar_cuenta.mensaje', 'admin_vendedores', 'mensaje', 'Verá los paquetes que repartimos para ella. Si quiere vender en la tienda, tendrá que pedirlo.', 'It will see the parcels we deliver for it. If it wants to sell in the shop, it will have to apply.'),
    ('vendedores.cuenta_aprobada', 'admin_vendedores', 'mensaje', 'La cuenta de {nombre} está aprobada.', 'The account of {nombre} is approved.'),
    ('admin.panel.empresas', 'admin_panel', 'etiqueta', 'Empresas por aprobar', 'Companies to approve'),
    ('alerta.empresa_nueva', 'admin_panel', 'mensaje', '{empresa} se ha registrado como empresa y espera tu aprobación.', '{empresa} has registered as a company and is waiting for your approval.'),
    ('alerta.punto_nuevo', 'admin_panel', 'mensaje', '{punto} pide ser punto de recogida y espera tu aprobación.', '{punto} is applying to be a pickup point and is waiting for your approval.'),
    ('alerta.empresa_vender', 'admin_panel', 'mensaje', '{empresa} pide vender en la tienda y espera tu aprobación.', '{empresa} is applying to sell in the shop and is waiting for your approval.'),
    ('seccion.vendedores.texto', 'area', 'parrafo', 'Solicitudes para vender en la tienda.', 'Applications to sell in the shop.'),
    ('producto.proveedor', 'producto', 'etiqueta', 'Proveedor', 'Supplier'),
    ('productos.de_proveedor', 'productos', 'titulo', 'Productos de {proveedor}', 'Products from {proveedor}'),
    ('productos.todos_proveedores', 'productos', 'enlace', 'Ver los productos de todos los proveedores', 'See products from all suppliers'),
    ('rutas.recoger_paquete', 'rutas_dia', 'etiqueta', 'Recoger un paquete', 'Collect a parcel'),
    ('rutas.sale_de', 'rutas_dia', 'etiqueta', 'Hay que recogerlo en {origen}', 'To be collected from {origen}');

-- Envíos que contrata un cliente y su recogida a domicilio
INSERT IGNORE INTO pantalla (codigo, nombre, area, plataforma, ruta, orden) VALUES
    ('enviar',            'Contratar un envío', 'cliente', 'web', '/enviar', 44);

INSERT INTO t_texto VALUES
    ('enviar.titulo', 'enviar', 'titulo', 'Enviar un paquete', 'Send a parcel'),
    ('enviar.entrada', 'enviar', 'parrafo', 'Cartas, regalos o lo que necesites. Lo recogemos en tu casa o lo llevas a nuestro almacén, y sigues el envío hasta que llega.', 'Letters, gifts or whatever you need. We collect it from your home or you bring it to our warehouse, and you can track it until it arrives.'),
    ('enviar.que', 'enviar', 'titulo', '1. Qué envías', '1. What you are sending'),
    ('enviar.contenido.carta', 'enviar', 'etiqueta', 'Carta', 'Letter'),
    ('enviar.contenido.regalo', 'enviar', 'etiqueta', 'Regalo', 'Gift'),
    ('enviar.contenido.otro', 'enviar', 'etiqueta', 'Otro', 'Other'),
    ('enviar.tamano', 'enviar', 'etiqueta', 'Tamaño', 'Size'),
    ('enviar.tamano.falta', 'enviar', 'error', 'Elige el tamaño.', 'Choose the size.'),
    ('enviar.tarifa', 'enviar', 'etiqueta', '{tamano}, hasta {peso} kg: {precio} sin IVA', '{tamano}, up to {peso} kg: {precio} excl. VAT'),
    ('enviar.elige', 'enviar', 'etiqueta', 'Elige', 'Choose'),
    ('enviar.peso', 'enviar', 'etiqueta', 'Peso (kg)', 'Weight (kg)'),
    ('enviar.origen', 'enviar', 'titulo', '2. Quién lo envía', '2. Sender'),
    ('enviar.guardada', 'enviar', 'etiqueta', 'Usar una de mis direcciones', 'Use one of my addresses'),
    ('enviar.destino', 'enviar', 'titulo', '3. Quién lo recibe', '3. Recipient'),
    ('enviar.email.ayuda', 'enviar', 'ayuda', 'Si lo escribes, le avisaremos de los cambios del envío.', 'If you enter it, we will notify them of shipping updates.'),
    ('enviar.como', 'enviar', 'titulo', '4. Cómo nos lo das', '4. How you give it to us'),
    ('enviar.como.falta', 'enviar', 'error', 'Elige si pasamos a recogerlo o lo traes tú.', 'Choose whether we collect it or you bring it.'),
    ('enviar.recoger', 'enviar', 'etiqueta', 'Pasad a recogerlo', 'Collect it from me'),
    ('enviar.recoger.gratis', 'enviar', 'ayuda', 'Un repartidor pasa por la dirección de quien lo envía, sin coste.', 'A driver comes to the sender''s address, free of charge.'),
    ('enviar.recoger.coste', 'enviar', 'ayuda', 'Un repartidor pasa por la dirección de quien lo envía. Cuesta {precio} sin IVA.', 'A driver comes to the sender''s address. It costs {precio} excl. VAT.'),
    ('enviar.llevar', 'enviar', 'etiqueta', 'Lo llevo yo', 'I will bring it'),
    ('enviar.llevar.texto', 'enviar', 'ayuda', 'Tráelo a {direccion}.', 'Bring it to {direccion}.'),
    ('enviar.dia', 'enviar', 'etiqueta', 'Día de la recogida', 'Collection day'),
    ('enviar.franja', 'enviar', 'etiqueta', 'Franja', 'Time slot'),
    ('enviar.franja.manana', 'enviar', 'etiqueta', 'Por la mañana, de 9:00 a 14:00', 'Morning, 9:00 to 14:00'),
    ('enviar.franja.tarde', 'enviar', 'etiqueta', 'Por la tarde, de 15:00 a 20:00', 'Afternoon, 15:00 to 20:00'),
    ('enviar.recogida', 'enviar', 'etiqueta', 'Recogida', 'Collection'),
    ('enviar.resumen', 'enviar', 'titulo', 'Resumen', 'Summary'),
    ('enviar.resumen.vacio', 'enviar', 'mensaje', 'Elige el tamaño para ver el precio.', 'Choose the size to see the price.'),
    ('enviar.pago', 'enviar', 'titulo', 'Cómo lo pagas', 'How you pay'),
    ('enviar.pago.tarjeta', 'enviar', 'etiqueta', 'Ahora, con tarjeta', 'Now, by card'),
    ('enviar.pago.cuenta', 'enviar', 'etiqueta', 'A la cuenta de la empresa', 'On the company account'),
    ('enviar.pago.cuenta.texto', 'enviar', 'ayuda', 'Se cobra el {fecha}, tu día de cobro. Hasta entonces puedes pagarlo con tarjeta en Mis pedidos.', 'It is charged on {fecha}, your billing day. Until then you can pay it by card in My orders.'),
    ('enviar.contratar', 'enviar', 'boton', 'Contratar envío', 'Book shipment'),
    ('enviar.pagar', 'enviar', 'boton', 'Pagar y contratar', 'Pay and book'),
    ('enviar.pagar.texto', 'enviar', 'ayuda', 'Pagas con tarjeta en la página segura del banco. Al volver tendrás tu número de seguimiento.', 'You pay by card on the bank''s secure page. When you return you will have your tracking number.'),
    ('enviar.acepto', 'enviar', 'parrafo', 'Al contratarlo aceptas los', 'By booking you accept the'),
    ('mis_pedidos.es_envio', 'mis_pedidos', 'etiqueta', 'Envío', 'Shipment'),
    ('mis_pedidos.envio.desde', 'mis_pedidos', 'etiqueta', 'desde {direccion}', 'from {direccion}'),
    ('mis_pedidos.envio.recogida', 'mis_pedidos', 'parrafo', 'Pasaremos a recogerlo el {fecha}. {franja}.', 'We will collect it on {fecha}. {franja}.'),
    ('mis_pedidos.envio.llevar', 'mis_pedidos', 'parrafo', 'Tráelo a nuestro almacén para que salga de viaje.', 'Bring it to our warehouse so it can set off.'),
    ('mis_pedidos.envio.etiqueta', 'mis_pedidos', 'parrafo', 'Imprime la etiqueta con su QR y pégala en el paquete.', 'Print the label with its QR code and stick it on the parcel.'),
    ('mis_pedidos.envio.codigo', 'mis_pedidos', 'etiqueta', 'Código de entrega (dáselo a quien lo recibe, se lo pedirá el repartidor):', 'Delivery code (give it to the recipient, the driver will ask for it):'),
    ('mis_pedidos.envio.sin_pagar', 'mis_pedidos', 'aviso', 'El envío no se pondrá en marcha hasta que esté pagado.', 'The shipment will not start until it is paid.'),
    ('pedido_resultado.envio', 'pedido_resultado', 'parrafo', 'Tu envío está contratado. Su número de seguimiento es', 'Your shipment is booked. Its tracking number is'),
    ('rutas.lo_trae', 'rutas_dia', 'etiqueta', 'Lo trae el cliente al almacén', 'The customer brings it to the warehouse'),
    -- Logística con varias empresas cliente (PB-73) y su aviso al comprar (PB-72)
    ('rutas.pestana.empresas', 'rutas_dia', 'boton', 'Empresas cliente ({n})', 'Client companies ({n})'),
    ('rutas.de_empresa', 'rutas_dia', 'etiqueta', 'De {empresa}', 'From {empresa}'),
    ('rutas.filtro.empresa', 'rutas_dia', 'etiqueta', 'Empresa cliente', 'Client company'),
    ('rutas.filtro.todas', 'rutas_dia', 'etiqueta', 'Todas ({n})', 'All ({n})'),
    ('rutas.col.empresa', 'rutas_dia', 'etiqueta', 'Empresa', 'Company'),
    ('rutas.empresas', 'rutas_dia', 'titulo', 'Empresas cliente', 'Client companies'),
    ('rutas.empresas.texto', 'rutas_dia', 'parrafo', 'Logística reparte para amaSón y para otras empresas. Aquí ves cuánto hay de cada una; todo se planifica junto, en las mismas rutas.', 'Logistics delivers for amaSón and for other companies. Here you can see how much there is from each one; everything is planned together, on the same routes.'),
    ('rutas.empresas.vacio', 'rutas_dia', 'mensaje', 'Todavía no hay empresas cliente.', 'There are no client companies yet.'),
    ('rutas.empresas.por_preparar', 'rutas_dia', 'etiqueta', 'Por preparar', 'To prepare'),
    ('rutas.empresas.en_camino', 'rutas_dia', 'etiqueta', 'En camino', 'On the way'),
    ('rutas.empresas.en_punto', 'rutas_dia', 'etiqueta', 'En punto de recogida', 'At a pick-up point'),
    ('rutas.empresas.entregados', 'rutas_dia', 'etiqueta', 'Entregados (30 días)', 'Delivered (30 days)'),
    ('rutas.empresas.incidencias', 'rutas_dia', 'etiqueta', 'Incidencias abiertas', 'Open incidents'),
    ('rutas.empresas.acciones', 'rutas_dia', 'etiqueta', 'Acciones', 'Actions'),
    ('rutas.empresas.propia', 'rutas_dia', 'etiqueta', 'Tienda de amaSón', 'amaSón store'),
    ('rutas.empresas.de_baja', 'rutas_dia', 'etiqueta', 'Dada de baja', 'Deregistered'),
    ('rutas.empresas.ver', 'rutas_dia', 'boton', 'Ver paquetes', 'See parcels'),
    ('rutas.empresas.ocultar', 'rutas_dia', 'boton', 'Ocultar paquetes', 'Hide parcels'),
    ('rutas.empresas.ver_sin_ruta', 'rutas_dia', 'boton', 'Ver sin ruta ({n})', 'See without a route ({n})'),
    ('rutas.empresas.estimada', 'rutas_dia', 'etiqueta', 'Llegada prevista: {fecha}', 'Expected: {fecha}'),
    ('alerta.logistica.preparar', 'comun', 'aviso', 'Pedido {pedido} ({empresa}): el paquete {numero} está listo para preparar en el almacén.', 'Order {pedido} ({empresa}): parcel {numero} is ready to be prepared at the warehouse.'),
    ('alerta.logistica.recoger', 'comun', 'aviso', 'Pedido {pedido} ({empresa}): hay que recoger el paquete {numero} en {origen}.', 'Order {pedido} ({empresa}): parcel {numero} must be collected at {origen}.'),
    -- Avisos de la cuenta de clientes y empresas
    ('avisos.titulo', 'cuenta', 'titulo', 'Avisos', 'Notifications'),
    ('avisos.entrada', 'cuenta', 'parrafo', 'Lo que ha pasado con tus envíos, tus productos y tu solicitud para vender.', 'What has happened with your shipments, your products and your application to sell.'),
    ('avisos.solo_sin_leer', 'cuenta', 'etiqueta', 'Solo los no leídos', 'Unread only'),
    ('avisos.marcar_todas', 'cuenta', 'boton', 'Marcar todos como leídos', 'Mark all as read'),
    ('avisos.vacio', 'cuenta', 'mensaje', 'Todavía no tienes avisos.', 'You have no notifications yet.'),
    ('avisos.vacio_sin_leer', 'cuenta', 'mensaje', 'No tienes avisos sin leer.', 'You have no unread notifications.'),
    ('avisos.sin_leer_menu', 'comun', 'etiqueta', 'avisos sin leer', 'unread notifications'),
    ('alerta.empresa.stock_bajo', 'cuenta', 'aviso', 'Quedan {stock} de {producto}.', 'Only {stock} of {producto} left.'),
    ('alerta.empresa.agotado', 'cuenta', 'aviso', '{producto} se ha agotado: ya no se puede comprar en la tienda hasta que repongas stock.', '{producto} is out of stock: it cannot be bought in the shop until you restock it.'),
    ('alerta.empresa.vender_aprobada', 'cuenta', 'aviso', 'Tu solicitud para vender en amaSón está aprobada: ya puedes publicar productos.', 'Your application to sell on amaSón has been approved: you can now publish products.'),
    ('alerta.paquete_cancelado_recogida', 'cuenta', 'aviso', 'Envío {numero} cancelado: si no lo has recogido, ya no pases a por él.', 'Shipment {numero} cancelled: if you have not collected it yet, do not go and pick it up.'),
    ('alerta.empresa.venta', 'cuenta', 'aviso', 'Nueva venta (pedido {pedido}): {productos}', 'New sale (order {pedido}): {productos}'),
    ('alerta.empresa.vender_rechazada', 'cuenta', 'aviso', 'Tu solicitud para vender en amaSón no se ha aprobado. Motivo: {motivo}', 'Your application to sell on amaSón has not been approved. Reason: {motivo}');

-- Archivos: carpetas automáticas, compartir con otros departamentos y adjuntos del correo
INSERT INTO t_texto (clave, pantalla, tipo, es, en) VALUES
    ('archivos.destino.nueva_en', 'admin_facturacion', 'etiqueta', 'Carpeta nueva dentro de «{carpeta}»', 'New folder inside "{carpeta}"'),
    ('archivos.factura.guardada', 'admin_facturacion', 'mensaje', 'PDF guardado en Archivos: {donde} (versión {version})', 'PDF saved to Files: {donde} (version {version})'),
    ('archivos.factura.sin_guardar', 'admin_facturacion', 'aviso', 'El PDF no está en Archivos', 'The PDF is not in Files'),
    ('archivos.factura.texto', 'admin_facturacion', 'parrafo', 'Puedes guardar otra copia en la carpeta que elijas. Si ya estaba ahí, se guarda como versión nueva.', 'You can save another copy in the folder you choose. If it was already there, it is saved as a new version.'),
    ('archivos.factura.sola', 'admin_facturacion', 'parrafo', 'El PDF se guarda solo en Archivos, en la carpeta de las facturas.', 'The PDF is saved to Files automatically, in the invoices folder.'),
    ('archivos.factura.otra', 'admin_facturacion', 'etiqueta', 'Guardar esta en otra carpeta', 'Save this one in another folder'),
    ('archivos.auto.titulo', 'oficina_documentos', 'titulo', 'Carpetas automáticas', 'Automatic folders'),
    ('archivos.auto.texto', 'oficina_documentos', 'parrafo', 'Lo que genera la aplicación se guarda solo en estas carpetas. Si cambias una, vale para lo que se genere a partir de ahora.', 'Whatever the application generates is saved in these folders automatically. A change applies to files generated from now on.'),
    ('archivos.auto.factura', 'oficina_documentos', 'etiqueta', 'Facturas', 'Invoices'),
    ('archivos.auto.informe', 'oficina_documentos', 'etiqueta', 'Informes', 'Reports'),
    ('archivos.auto.recibos', 'oficina_documentos', 'etiqueta', 'Recibos para el banco', 'Direct debits for the bank'),
    ('archivos.auto.reclamacion', 'oficina_documentos', 'etiqueta', 'Reclamaciones', 'Complaints'),
    ('archivos.auto.su_departamento', 'oficina_documentos', 'mensaje', 'En el departamento que la resuelve / {carpeta}', 'In the department that handles it / {carpeta}'),
    ('archivos.auto.cambiar', 'oficina_documentos', 'boton', 'Cambiar carpeta', 'Change folder'),
    ('archivos.auto.cambiar_de', 'oficina_documentos', 'boton', 'Cambiar carpeta: {clase}', 'Change folder: {clase}'),
    ('archivos.auto.guardado', 'oficina_documentos', 'mensaje', 'Carpeta cambiada.', 'Folder changed.'),
    ('oficina.documentos.compartidos', 'oficina_documentos', 'etiqueta', 'Solo los compartidos conmigo', 'Only shared with me'),
    ('oficina.documentos.compartidos_texto', 'oficina_documentos', 'mensaje', 'Lo que otros departamentos han compartido contigo.', 'What other departments have shared with you.'),
    ('oficina.documentos.compartido_por', 'oficina_documentos', 'mensaje', 'Compartido por {departamento}', 'Shared by {departamento}'),
    ('oficina.documentos.compartir', 'oficina_documentos', 'boton', 'Compartir', 'Share'),
    ('oficina.documentos.compartir.titulo', 'oficina_documentos', 'titulo', 'Con quién se comparte «{nombre}»', 'Who "{nombre}" is shared with'),
    ('oficina.documentos.compartir.nadie', 'oficina_documentos', 'mensaje', 'Solo lo ve su departamento.', 'Only its own department can see it.'),
    ('oficina.documentos.compartir.quitar', 'oficina_documentos', 'boton', 'Dejar de compartir', 'Stop sharing'),
    ('oficina.documentos.compartir.quitar_de', 'oficina_documentos', 'boton', 'Dejar de compartir con {con}', 'Stop sharing with {con}'),
    ('oficina.documentos.compartir.hecho', 'oficina_documentos', 'mensaje', '«{nombre}» compartido.', '"{nombre}" shared.'),
    ('oficina.documentos.compartir.quitado', 'oficina_documentos', 'mensaje', '«{nombre}» ha dejado de compartirse.', '"{nombre}" is no longer shared.'),
    ('oficina.documentos.nivel', 'oficina_documentos', 'etiqueta', 'Qué puede hacer', 'What they can do'),
    ('oficina.documentos.nivel.leer', 'oficina_documentos', 'etiqueta', 'Verlo y descargarlo', 'View and download it'),
    ('oficina.documentos.nivel.editar', 'oficina_documentos', 'etiqueta', 'También subir versiones', 'Also upload versions'),
    ('oficina.documentos.nivel.total', 'oficina_documentos', 'etiqueta', 'También eliminarlo', 'Also delete it'),
    ('oficina.documentos.version_bajar', 'oficina_documentos', 'boton', 'Descargar la versión {n} ({extension})', 'Download version {n} ({extension})'),
    ('correo.adjunto.guardar', 'correo', 'boton', 'Guardar en Archivos', 'Save to Files'),
    ('correo.adjunto.guardar_de', 'correo', 'boton', 'Guardar {nombre} en Archivos', 'Save {nombre} to Files'),
    ('correo.adjunto.guardar_aqui', 'correo', 'boton', 'Guardar aquí', 'Save here'),
    ('correo.adjunto.guardado', 'correo', 'mensaje', '«{nombre}» guardado en Archivos, en «{carpeta}».', '"{nombre}" saved to Files, in "{carpeta}".');

-- Devoluciones de clientes, y ver y guardar lo que se descarga
INSERT INTO t_texto (clave, pantalla, tipo, es, en) VALUES
    ('archivos.ver_de', 'oficina_documentos', 'boton', 'Ver {nombre}', 'View {nombre}'),
    ('historico.buscar', 'historicos', 'boton', 'Buscar', 'Search'),
    ('historico.vacio', 'historicos', 'mensaje', 'No hay nada guardado con esos datos.', 'Nothing saved matches that.'),
    ('historico.remesas', 'historicos', 'titulo', 'Ficheros ya preparados', 'Files already prepared'),
    ('historico.remesas.texto', 'historicos', 'parrafo', 'Los ficheros que has preparado para el banco. Si pierdes uno, descárgalo otra vez: no se cobra de nuevo.', 'The files you have prepared for the bank. If you lose one, download it again: nothing is charged twice.'),
    ('historico.remesas.buscar', 'historicos', 'etiqueta', 'Empresa, pedido o cuenta', 'Company, order or account'),
    ('historico.remesas.cobro', 'historicos', 'etiqueta', 'Cobro del {fecha}', 'Collection on {fecha}'),
    ('historico.remesas.creada', 'historicos', 'etiqueta', 'Preparado el {fecha}', 'Prepared on {fecha}'),
    ('historico.remesas.recibos', 'historicos', 'etiqueta', 'Recibos: {n}', 'Debits: {n}'),
    ('historico.remesas.bajar', 'historicos', 'boton', 'Descargar otra vez', 'Download again'),
    ('historico.remesas.bajar_id', 'historicos', 'boton', 'Descargar otra vez el fichero {id}', 'Download file {id} again'),
    ('historico.rutas', 'historicos', 'titulo', 'Rutas terminadas', 'Finished routes'),
    ('historico.rutas.texto', 'historicos', 'parrafo', 'Cómo quedó cada ruta al terminar, aunque después un paquete haya pasado a otra.', 'How each route ended, even if a parcel was later moved to another one.'),
    ('historico.rutas.buscar', 'historicos', 'etiqueta', 'Rutas en las que estuvo un paquete', 'Routes a parcel was on'),
    ('historico.rutas.paradas', 'historicos', 'etiqueta', 'Paradas: {n}, todas hechas', 'Stops: {n}, all done'),
    ('historico.rutas.paradas_sin', 'historicos', 'etiqueta', 'Paradas: {n}, sin hacer: {sin}', 'Stops: {n}, not done: {sin}'),
    ('archivos.ayuda.titulo', 'oficina_documentos', 'titulo', '¿Cómo funciona Archivos?', 'How does Files work?'),
    ('archivos.ayuda.editar', 'oficina_documentos', 'parrafo', 'Para cambiar un Excel o un Word: descárgalo, cámbialo en tu ordenador y guárdalo. Después pulsa «Subir versión nueva».', 'To change an Excel or Word file: download it, edit it on your computer and save it. Then press "Upload new version".'),
    ('archivos.ayuda.version', 'oficina_documentos', 'parrafo', 'También puedes arrastrarlo a esta pantalla. Si ya hay uno con ese nombre, se guarda como versión nueva y no se duplica.', 'You can also drag it onto this screen. If there is already one with that name, it is saved as a new version, not duplicated.'),
    ('archivos.ayuda.anterior', 'oficina_documentos', 'parrafo', 'No se pierde nada: en «Más», «Versiones y accesos», puedes descargar o recuperar una versión anterior.', 'Nothing is lost: under "More", "Versions and access", you can download or restore an earlier version.'),
    ('archivos.ayuda.buscar', 'oficina_documentos', 'parrafo', 'El buscador mira en todas las carpetas que puedes ver, aunque no sepas dónde está.', 'The search looks in every folder you can see, even if you do not know where the file is.'),
    ('archivos.ayuda.automatico', 'oficina_documentos', 'parrafo', 'Las facturas, los informes y los recibos del banco se guardan solos en su carpeta.', 'Invoices, reports and bank receipts are saved to their folder automatically.'),
    ('archivos.repetido', 'oficina_documentos', 'etiqueta', 'Ya hay un archivo «{nombre}» en esta carpeta. ¿Qué hacemos?', 'There is already a file "{nombre}" in this folder. What should we do?'),
    ('archivos.repetido.version', 'oficina_documentos', 'opcion', 'Guardarlo como versión nueva', 'Save it as a new version'),
    ('archivos.repetido.aparte', 'oficina_documentos', 'opcion', 'Guardar los dos por separado', 'Keep both as separate files'),
    ('archivos.mas', 'oficina_documentos', 'boton', 'Más', 'More'),
    ('archivos.menos', 'oficina_documentos', 'boton', 'Menos', 'Less'),
    ('archivos.mas_de', 'oficina_documentos', 'boton', 'Más acciones de {nombre}', 'More actions for {nombre}'),
    ('archivos.nombre_ok', 'oficina_documentos', 'mensaje', 'Ahora se llama «{nombre}».', 'It is now called "{nombre}".'),
    ('archivos.version_actual', 'oficina_documentos', 'etiqueta', 'la actual', 'current'),
    ('archivos.recuperar_version', 'oficina_documentos', 'boton', 'Recuperar esta versión', 'Restore this version'),
    ('archivos.recuperar_version_n', 'oficina_documentos', 'boton', 'Recuperar la versión {n}', 'Restore version {n}'),
    ('archivos.recuperar_version.titulo', 'oficina_documentos', 'titulo', '¿Recuperar la versión {n} de «{nombre}»?', 'Restore version {n} of "{nombre}"?'),
    ('archivos.recuperar_version.mensaje', 'oficina_documentos', 'parrafo', 'Se guarda como la más reciente. La que hay ahora sigue en el historial.', 'It is saved as the latest one. The current one stays in the history.'),
    ('archivos.recuperar_version.hecho', 'oficina_documentos', 'mensaje', 'Recuperada la versión {n} de «{nombre}».', 'Version {n} of "{nombre}" restored.'),
    ('archivos.hay_mas', 'oficina_documentos', 'parrafo', 'Se ven los 500 primeros. Para encontrar los demás, busca por su nombre.', 'Showing the first 500. To find the rest, search by name.'),
    ('archivos.abrir_carpeta', 'admin_facturacion', 'boton', 'Abrir su carpeta', 'Open its folder'),
    ('archivos.solo', 'admin_facturacion', 'boton', 'Guardar solo en Archivos', 'Save to Files only'),
    ('archivos.solo_hecho', 'admin_facturacion', 'mensaje', 'Guardado en Archivos. No se ha descargado nada en este dispositivo.', 'Saved to Files. Nothing was downloaded to this device.'),
    ('archivos.descargado_y_guardado', 'admin_facturacion', 'mensaje', 'Descargado y guardado también en Archivos.', 'Downloaded and also saved to Files.'),
    ('archivos.descargado_sin_guardar', 'admin_facturacion', 'error', 'Se ha descargado, pero no se ha podido guardar en Archivos: el servidor de ficheros no responde.', 'It was downloaded, but it could not be saved to Files: the file server is not responding.'),
    ('oficina.documentos.orden.modificado', 'oficina_documentos', 'etiqueta', 'Última modificación', 'Last modified'),
    ('oficina.documentos.modificado', 'oficina_documentos', 'etiqueta', 'Modificado', 'Modified'),
    ('devoluciones.titulo', 'area', 'titulo', 'Devoluciones', 'Returns'),
    ('seccion.devoluciones.texto', 'area', 'parrafo', 'Comprobar lo que devuelven los clientes y reembolsarlo.', 'Check what customers return and refund it.'),
    ('devoluciones.texto', 'area', 'parrafo', 'Cuando un paquete vuelve al almacén, compruébalo aquí y se reembolsa al cliente. Si algo no está bien, no lo confirmes y escríbele.', 'When a parcel is back at the warehouse, check it here and the customer is refunded. If something is wrong, do not confirm it and contact them.'),
    ('devoluciones.vacio', 'area', 'mensaje', 'No hay devoluciones.', 'There are no returns.'),
    ('devoluciones.paquete', 'area', 'etiqueta', 'Paquete', 'Parcel'),
    ('devoluciones.vuelta', 'area', 'etiqueta', 'Cómo vuelve', 'How it comes back'),
    ('devoluciones.vuelta.punto', 'area', 'mensaje', 'Entregado en {punto}', 'Handed in at {punto}'),
    ('devoluciones.vuelta.la_trae', 'area', 'mensaje', 'El cliente la llevará a un punto', 'The customer will take it to a pickup point'),
    ('devoluciones.vuelta.casa', 'area', 'mensaje', 'Recoger en su casa el {fecha}, {franja}', 'Collect from their home on {fecha}, {franja}'),
    ('devoluciones.reembolso', 'area', 'etiqueta', 'Reembolso', 'Refund'),
    ('devoluciones.verificar', 'area', 'boton', 'Verificar y reembolsar', 'Check and refund'),
    ('devoluciones.verificar_de', 'area', 'boton', 'Verificar y reembolsar {numero}', 'Check and refund {numero}'),
    ('devoluciones.sin_verificar', 'area', 'mensaje', 'Falta verificarla', 'Not checked yet'),
    ('devoluciones.aun_no', 'area', 'mensaje', 'Cuando llegue al almacén', 'When it reaches the warehouse'),
    ('devoluciones.por_recoger', 'area', 'mensaje', '{importe} por recoger en un punto', '{importe} to collect at a pickup point'),
    ('devoluciones.confirmar.titulo', 'area', 'titulo', '¿El paquete {numero} ha llegado bien?', 'Has parcel {numero} arrived in good condition?'),
    ('devoluciones.confirmar.tarjeta', 'area', 'mensaje', 'Se devuelven {importe} a la tarjeta con la que pagó.', '{importe} goes back to the card used to pay.'),
    ('devoluciones.confirmar.efectivo', 'area', 'mensaje', 'El cliente recogerá {importe} en efectivo en un punto de recogida.', 'The customer will collect {importe} in cash at a pickup point.'),
    ('devoluciones.confirmar.deuda', 'area', 'mensaje', 'Dejan de cobrarse {importe} que tenía pendientes.', '{importe} still owed will no longer be charged.'),
    ('devoluciones.confirmar.nada', 'area', 'mensaje', 'No hay nada que reembolsar.', 'There is nothing to refund.'),
    ('devoluciones.confirmar.mensaje', 'area', 'parrafo', 'No se puede deshacer.', 'This cannot be undone.'),
    ('devoluciones.confirmar', 'area', 'boton', 'Está bien, reembolsar', 'It is fine, refund'),
    ('devoluciones.hecha', 'area', 'mensaje', 'Devolución de {numero} verificada. Hemos avisado al cliente.', 'Return of {numero} checked. The customer has been notified.'),
    ('estado.solicitada', 'comun', 'estado', 'Solicitada', 'Requested'),
    ('estado.en_punto', 'comun', 'estado', 'Entregada en un punto', 'Handed in at a pickup point'),
    ('mis_pedidos.devolver.como', 'mis_pedidos', 'titulo', '¿Cómo quieres devolverlo?', 'How do you want to return it?'),
    ('mis_pedidos.devolver.casa', 'mis_pedidos', 'etiqueta', 'Que lo recoja un repartidor en {direccion}', 'Have a driver collect it from {direccion}'),
    ('mis_pedidos.devolver.llevar', 'mis_pedidos', 'etiqueta', 'Lo llevo yo a un punto de recogida', 'I will take it to a pickup point'),
    ('mis_pedidos.devolver.solo_punto', 'mis_pedidos', 'parrafo', 'Como lo recogiste en un punto, se devuelve en cualquier punto de recogida.', 'As you collected it at a pickup point, you can return it at any pickup point.'),
    ('mis_pedidos.devolver.despues', 'mis_pedidos', 'parrafo', 'Se devuelve el paquete entero. Después podrás descargar la etiqueta para pegarla en él.', 'The whole parcel is returned. You can then download the label to stick on it.'),
    ('mis_pedidos.devolver.pedida', 'mis_pedidos', 'mensaje', 'Devolución de {numero} solicitada. Descarga la etiqueta y pégala en el paquete.', 'Return of {numero} requested. Download the label and stick it on the parcel.'),
    ('mis_pedidos.devolucion.etiqueta', 'mis_pedidos', 'boton', 'Descargar la etiqueta (PDF)', 'Download the label (PDF)'),
    ('mis_pedidos.devolucion.recogida', 'mis_pedidos', 'parrafo', 'Pasaremos a recogerlo el {fecha}, {franja}. Pega la etiqueta en el paquete.', 'We will collect it on {fecha}, {franja}. Stick the label on the parcel.'),
    ('mis_pedidos.devolucion.llevar', 'mis_pedidos', 'parrafo', 'Pega la etiqueta y lleva el paquete a cualquier punto de recogida.', 'Stick the label on and take the parcel to any pickup point.'),
    ('mis_pedidos.devolucion.de_camino', 'mis_pedidos', 'parrafo', 'Va de camino a nuestro almacén.', 'It is on its way to our warehouse.'),
    ('mis_pedidos.devolucion.comprobando', 'mis_pedidos', 'parrafo', 'Ha llegado al almacén. Lo comprobamos y te devolvemos el dinero.', 'It has reached the warehouse. We are checking it and will then refund you.'),
    ('mis_pedidos.devolucion.reembolsada', 'mis_pedidos', 'parrafo', 'Reembolso: {importe}.', 'Refund: {importe}.'),
    ('mis_pedidos.devolucion.efectivo', 'mis_pedidos', 'mensaje', 'Tienes {importe} en efectivo por recoger.', 'You have {importe} in cash to collect.'),
    ('mis_pedidos.devolucion.efectivo.punto', 'mis_pedidos', 'parrafo', 'El punto más cercano es {punto}, pero vale cualquiera.', 'The nearest pickup point is {punto}, but any of them will do.'),
    ('mis_pedidos.devolucion.efectivo.codigo', 'mis_pedidos', 'parrafo', 'Di el número {numero} y este código:', 'Give the number {numero} and this code:'),
    ('punto.devolucion.motivo.ayuda', 'punto', 'parrafo', 'Solo hace falta si el cliente no la ha solicitado por la web.', 'Only needed if the customer did not request it on the website.'),
    ('punto.reembolso', 'punto', 'titulo', 'Entregar el dinero de una devolución', 'Pay out a return'),
    ('punto.reembolso.texto', 'punto', 'parrafo', 'El cliente te enseña el número y el código de 4 cifras que tiene en Mis pedidos.', 'The customer shows you the number and the 4-digit code from My orders.'),
    ('punto.reembolso.codigo', 'punto', 'etiqueta', 'Código del cliente', 'Customer code'),
    ('punto.reembolso.ver', 'punto', 'boton', 'Ver cuánto es', 'See the amount'),
    ('punto.reembolso.titulo', 'punto', 'titulo', 'Entregar {importe}', 'Pay out {importe}'),
    ('punto.reembolso.mensaje', 'punto', 'parrafo', 'Entrega {importe} en efectivo a {cliente}. No se puede deshacer.', 'Give {importe} in cash to {cliente}. This cannot be undone.'),
    ('punto.reembolso.entregado', 'punto', 'boton', 'Dinero entregado', 'Money handed over'),
    ('punto.reembolso.hecho', 'punto', 'mensaje', 'Entregados {importe} a {cliente}.', '{importe} paid out to {cliente}.'),
    ('alerta.devolucion_efectivo', 'cuenta', 'aviso', 'Tu devolución {numero} está comprobada. Recoge {importe} € en efectivo en {punto}. El código está en Mis pedidos.', 'Your return {numero} has been checked. Collect €{importe} in cash at {punto}. The code is in My orders.'),
    ('alerta.devolucion_reembolsada', 'cuenta', 'aviso', 'Tu devolución {numero} está comprobada. Reembolso: {importe} €.', 'Your return {numero} has been checked. Refund: €{importe}.');

-- Flota, servicios de los puntos, envíos entre puntos, incidencias con foto, roles y caja negra
INSERT IGNORE INTO pantalla (codigo, nombre, area, plataforma, ruta, orden) VALUES
    ('flota',             'Bases y vehículos', 'empleado', 'web', '/logistica/flota', 45);

INSERT INTO t_texto (clave, pantalla, tipo, es, en) VALUES
    ('flota.titulo', 'flota', 'titulo', 'Flota', 'Fleet'),
    ('seccion.flota.texto', 'area', 'parrafo', 'Bases y vehículos de reparto.', 'Depots and delivery vehicles.'),
    ('flota.intro', 'flota', 'parrafo', 'Las bases de las que salen las rutas y los vehículos de cada una. El vehículo de una ruta se elige en Rutas del día.', 'The depots routes start from and the vehicles in each one. A route’s vehicle is chosen in Daily routes.'),
    ('flota.bases', 'flota', 'titulo', 'Bases', 'Depots'),
    ('flota.base', 'flota', 'etiqueta', 'Base', 'Depot'),
    ('flota.base.nueva', 'flota', 'boton', 'Nueva base', 'New depot'),
    ('flota.base.editar', 'flota', 'titulo', 'Editar base', 'Edit depot'),
    ('flota.base.activa', 'flota', 'etiqueta', 'Activa: pueden salir rutas de ella', 'Active: routes can start from it'),
    ('flota.base.sin_mapa', 'flota', 'aviso', 'No se ha encontrado en el mapa. Revisa la dirección.', 'Not found on the map. Check the address.'),
    ('flota.bases.vacio', 'flota', 'mensaje', 'No hay ninguna base. Crea la primera.', 'There are no depots. Create the first one.'),
    ('flota.vehiculo.nuevo', 'flota', 'boton', 'Nuevo vehículo', 'New vehicle'),
    ('flota.vehiculo.editar', 'flota', 'titulo', 'Editar vehículo', 'Edit vehicle'),
    ('flota.vehiculo.baja', 'flota', 'etiqueta', 'De baja: no se puede poner en rutas nuevas', 'Out of service: cannot be used in new routes'),
    ('flota.vehiculos.vacio', 'flota', 'mensaje', 'No hay ningún vehículo. Crea el primero.', 'There are no vehicles. Create the first one.'),
    ('flota.tipo', 'flota', 'etiqueta', 'Tipo', 'Type'),
    ('flota.tipo.furgoneta', 'flota', 'etiqueta', 'Furgoneta', 'Van'),
    ('flota.tipo.monovolumen', 'flota', 'etiqueta', 'Monovolumen', 'Minivan'),
    ('flota.tipo.camion', 'flota', 'etiqueta', 'Camión', 'Lorry'),
    ('flota.tipo.moto', 'flota', 'etiqueta', 'Moto', 'Motorbike'),
    ('flota.carga', 'flota', 'etiqueta', 'Carga máxima (kg)', 'Maximum load (kg)'),
    ('flota.kilometros', 'flota', 'etiqueta', 'Kilómetros', 'Mileage (km)'),
    ('flota.proxima', 'flota', 'etiqueta', 'Próxima ruta', 'Next route'),
    ('flota.sin_ruta', 'flota', 'etiqueta', 'Sin ruta', 'No route'),
    ('flota.sin_base', 'flota', 'etiqueta', 'Sin base', 'No depot'),
    ('flota.borrar.titulo', 'flota', 'titulo', 'Eliminar {nombre}', 'Delete {nombre}'),
    ('flota.borrar.mensaje', 'flota', 'parrafo', 'No se puede deshacer.', 'This cannot be undone.'),
    ('flota.borrado', 'flota', 'mensaje', 'Se ha eliminado {nombre}.', '{nombre} has been deleted.'),
    ('altas.nuevo', 'altas_puntos', 'boton', 'Nuevo punto', 'New pickup point'),
    ('altas.nuevo.texto', 'altas_puntos', 'parrafo', 'Queda aprobado al guardarlo. En su primera entrada tendrá que cambiar la contraseña.', 'It is approved when you save it. They must change the password when they first sign in.'),
    ('altas.servicios', 'altas_puntos', 'etiqueta', 'Servicios', 'Services'),
    ('altas.servicios.ver', 'altas_puntos', 'etiqueta', 'Servicios que ofrece', 'Services offered'),
    ('altas.servicios.vacio', 'altas_puntos', 'mensaje', 'Aún no tiene servicios.', 'No services yet.'),
    ('altas.entregados', 'altas_puntos', 'etiqueta', 'Pedidos entregados', 'Orders delivered'),
    ('altas.recogidos', 'altas_puntos', 'etiqueta', 'Pedidos recogidos', 'Orders collected'),
    ('altas.servicio.codigo', 'altas_puntos', 'etiqueta', 'Código', 'Code'),
    ('altas.servicio.codigo.ayuda', 'altas_puntos', 'ayuda', 'El siguiente libre', 'Next available'),
    ('altas.servicio.descripcion', 'altas_puntos', 'etiqueta', 'Descripción', 'Description'),
    ('altas.servicio.nuevo', 'altas_puntos', 'boton', 'Añadir servicio', 'Add service'),
    ('altas.borrar.mensaje', 'altas_puntos', 'parrafo', 'Se elimina el punto y su cuenta deja de funcionar. No se puede deshacer.', 'The point is deleted and its account stops working. This cannot be undone.'),
    ('enviar.desde', 'enviar', 'etiqueta', 'Sale de', 'Sent from'),
    ('enviar.desde.direccion', 'enviar', 'etiqueta', 'Mi dirección', 'My address'),
    ('enviar.hasta', 'enviar', 'etiqueta', 'Se entrega en', 'Deliver to'),
    ('enviar.hasta.direccion', 'enviar', 'etiqueta', 'Una dirección', 'An address'),
    ('enviar.punto', 'enviar', 'etiqueta', '{nombre}, {direccion}, {ciudad}', '{nombre}, {direccion}, {ciudad}'),
    ('enviar.punto.igual', 'enviar', 'error', 'Elige un punto distinto del de origen.', 'Choose a different point from the one it is sent from.'),
    ('enviar.en_punto', 'enviar', 'parrafo', 'Lo dejas en el punto que has elegido y nosotros lo recogemos allí, sin coste.', 'Leave it at the point you chose and we will collect it there, free of charge.'),
    ('reparto.incidencia.foto', 'reparto', 'etiqueta', 'Foto del justificante', 'Photo as evidence'),
    ('reparto.incidencia.foto.alt', 'reparto', 'alt', 'Foto que se va a enviar', 'Photo to be sent'),
    ('reparto.incidencia.foto.mal', 'reparto', 'error', 'Esa foto no se puede abrir. Haz otra o elige un JPG o PNG.', 'That photo cannot be opened. Take another one or choose a JPG or PNG.'),
    ('reparto.incidencia.avisada', 'reparto', 'mensaje', 'Guardado. Logística ha recibido un correo con el aviso. El paquete sigue en tu ruta.', 'Saved. Logistics has received an email about it. The parcel stays on your route.'),
    ('pruebas.incidencias', 'pruebas_entrega', 'titulo', 'Entregas fallidas', 'Failed deliveries'),
    ('pruebas.incidencia.ver', 'pruebas_entrega', 'boton', 'Ver la foto', 'View photo'),
    ('pruebas.incidencia.foto', 'pruebas_entrega', 'alt', 'Foto de la entrega fallida del paquete {numero}', 'Photo of the failed delivery of parcel {numero}'),
    ('pruebas.incidencia.sin_foto', 'pruebas_entrega', 'etiqueta', 'Sin foto', 'No photo'),
    ('pruebas.incidencia.error', 'pruebas_entrega', 'error', 'No se ha podido abrir la foto. Inténtalo otra vez.', 'The photo could not be opened. Try again.'),
    ('oficina.documentos.compartir.con', 'oficina_documentos', 'etiqueta', 'Compartir con', 'Share with'),
    ('oficina.documentos.compartir.persona', 'oficina_documentos', 'etiqueta', 'Persona', 'Person'),
    ('oficina.caja.exportar', 'oficina_caja', 'boton', 'Exportar a CSV', 'Export to CSV'),
    ('oficina.caja.exportada', 'oficina_caja', 'mensaje', 'Se ha descargado todo lo que cumple el filtro.', 'Everything matching the filter has been downloaded.'),
    ('oficina.roles.titulo', 'oficina_empleados', 'titulo', 'Roles', 'Roles'),
    ('oficina.roles.intro', 'oficina_empleados', 'parrafo', 'Cada rol tiene su plantilla de permisos. Al dar de alta a alguien se le copian, y luego se pueden cambiar en su ficha.', 'Each role has its own permission template. It is copied to new staff, and can be changed later in their profile.'),
    ('oficina.roles.resumen', 'oficina_empleados', 'etiqueta', '{permisos} permisos, {personas} personas', '{permisos} permissions, {personas} people'),
    ('oficina.roles.nuevo', 'oficina_empleados', 'boton', 'Nuevo rol', 'New role'),
    ('oficina.roles.crear', 'oficina_empleados', 'boton', 'Crear rol', 'Create role'),
    ('oficina.roles.permisos', 'oficina_empleados', 'titulo', 'Permisos del rol', 'Role permissions');

-- Aplicación propia de logística
INSERT INTO t_texto (clave, pantalla, tipo, es, en) VALUES
    ('alerta.logistica.mensaje', 'logistica', 'mensaje', 'Logística: {mensaje}', 'Logistics: {mensaje}'),
    ('reparto.aviso.titulo', 'logistica', 'titulo', 'Aviso de logística', 'Message from logistics'),
    ('contacto_reparto.llamar', 'logistica', 'boton', 'Llamar al {telefono}', 'Call {telefono}'),
    ('contacto_reparto.sin_telefono', 'logistica', 'mensaje', 'Sin teléfono guardado', 'No phone number saved'),
    ('contacto_reparto.aviso', 'logistica', 'boton', 'Enviar un aviso', 'Send a message'),
    ('contacto_reparto.para', 'logistica', 'etiqueta', 'Aviso para {nombre}', 'Message for {nombre}'),
    ('contacto_reparto.enviar', 'logistica', 'boton', 'Enviar aviso', 'Send message'),
    ('contacto_reparto.enviado', 'logistica', 'mensaje', 'Aviso enviado. Le sale en su pantalla del reparto.', 'Message sent. It shows on their delivery screen.'),
    ('logistica_app.titulo', 'logistica', 'titulo', 'Logística', 'Logistics'),
    ('logistica_app.ir_hoy', 'logistica', 'enlace', 'Logística, ir a lo de hoy', 'Logistics, go to today'),
    ('logistica_app.acceso', 'logistica', 'titulo', 'Entrar en logística', 'Sign in to logistics'),
    ('logistica_app.acceso.entrada', 'logistica', 'parrafo', 'Entra una vez y gestiona pedidos, rutas, furgonetas y repartidores desde aquí.', 'Sign in once and manage orders, routes, vans and drivers from here.'),
    ('logistica_app.sin_permiso', 'logistica', 'titulo', 'Esta cuenta no lleva logística', 'This account does not manage logistics'),
    ('logistica_app.sin_permiso.texto', 'logistica', 'parrafo', 'Para entrar hacen falta los permisos de rutas y de paquetes. Pídeselos a administración o entra con otra cuenta.', 'You need the routes and parcels permissions. Ask administration for them or use another account.'),
    ('logistica_app.otra_cuenta', 'logistica', 'boton', 'Entrar con otra cuenta', 'Use another account'),
    ('logistica_app.hoy', 'logistica', 'menu', 'Hoy', 'Today'),
    ('logistica_app.envios', 'logistica', 'menu', 'Pedidos y envíos', 'Orders and shipments'),
    ('logistica_app.rutas', 'logistica', 'menu', 'Rutas', 'Routes'),
    ('logistica_app.mapa', 'logistica', 'menu', 'Mapa', 'Map'),
    ('logistica_app.furgonetas', 'logistica', 'menu', 'Furgonetas', 'Vans'),
    ('logistica_app.hoy.titulo', 'logistica', 'titulo', 'Qué hay que hacer hoy', 'What to do today'),
    ('logistica_app.buscar_numero', 'logistica', 'etiqueta', 'Ir a un envío por su número', 'Go to a shipment by its number'),
    ('logistica_app.hecho', 'logistica', 'mensaje', 'Nada pendiente', 'Nothing pending'),
    ('logistica_app.tarea.confirmar', 'logistica', 'titulo', 'Pedidos por confirmar', 'Orders to confirm'),
    ('logistica_app.tarea.confirmar.texto', 'logistica', 'parrafo', 'Compras de la tienda que esperan tu visto bueno.', 'Shop orders waiting for your approval.'),
    ('logistica_app.tarea.confirmar.boton', 'logistica', 'boton', 'Confirmar pedidos', 'Confirm orders'),
    ('logistica_app.tarea.repartir', 'logistica', 'titulo', 'Envíos sin ruta', 'Shipments without a route'),
    ('logistica_app.tarea.repartir.texto', 'logistica', 'parrafo', 'Falta decidir quién los lleva.', 'Someone has to be assigned to deliver them.'),
    ('logistica_app.tarea.repartir.boton', 'logistica', 'boton', 'Asignar rutas', 'Assign routes'),
    ('logistica_app.tarea.salir', 'logistica', 'titulo', 'Rutas por salir', 'Routes to dispatch'),
    ('logistica_app.tarea.salir.texto', 'logistica', 'parrafo', 'Hay que cargar la furgoneta y sacarla a la calle.', 'Load the van and send it out.'),
    ('logistica_app.tarea.salir.boton', 'logistica', 'boton', 'Ver las rutas', 'See the routes'),
    ('logistica_app.tarea.entregar', 'logistica', 'titulo', 'Entregas en la calle', 'Deliveries in progress'),
    ('logistica_app.tarea.entregar.texto', 'logistica', 'parrafo', 'Paquetes que llevan ahora los repartidores.', 'Parcels the drivers are carrying now.'),
    ('logistica_app.tarea.entregar.boton', 'logistica', 'boton', 'Ver las entregas', 'See the deliveries'),
    ('logistica_app.en_la_calle', 'logistica', 'titulo', 'En la calle ahora', 'On the road now'),
    ('logistica_app.ver_mapa', 'logistica', 'enlace', 'Ver en el mapa', 'See on the map'),
    ('logistica_app.nadie_en_calle', 'logistica', 'mensaje', 'No hay ninguna furgoneta en la calle.', 'There are no vans on the road.'),
    ('logistica_app.envios.buscar', 'logistica', 'etiqueta', 'Buscar por número, destinatario o dirección', 'Search by number, recipient or address'),
    ('logistica_app.envios.fases', 'logistica', 'etiqueta', 'Fase del envío', 'Shipment stage'),
    ('logistica_app.envios.todos', 'logistica', 'enlace', 'Todos', 'All'),
    ('logistica_app.envios.vacio', 'logistica', 'mensaje', 'No hay envíos aquí.', 'There are no shipments here.'),
    ('logistica_app.recoger_el', 'logistica', 'mensaje', 'Se recoge el {fecha}', 'Pickup on {fecha}'),
    ('logistica_app.recoger_en', 'logistica', 'mensaje', 'Hay que recogerlo en {origen}', 'To be picked up at {origen}'),
    ('logistica_app.con_incidencia', 'logistica', 'etiqueta', 'No se pudo entregar', 'Failed delivery'),
    ('logistica_app.tipo.compra', 'logistica', 'etiqueta', 'Compra en la tienda', 'Shop order'),
    ('logistica_app.tipo.envio', 'logistica', 'etiqueta', 'Envío de un cliente', 'Customer shipment'),
    ('logistica_app.tipo.empresa', 'logistica', 'etiqueta', 'Envío de empresa', 'Company shipment'),
    ('situacion.sin_pagar', 'logistica', 'estado', 'Sin pagar', 'Not paid'),
    ('situacion.por_confirmar', 'logistica', 'estado', 'Por confirmar', 'To confirm'),
    ('situacion.sin_ruta', 'logistica', 'estado', 'Sin ruta', 'No route'),
    ('situacion.preparado', 'logistica', 'estado', 'Con ruta, por salir', 'Assigned, not out yet'),
    ('situacion.en_calle', 'logistica', 'estado', 'En la calle', 'On the road'),
    ('situacion.en_punto', 'logistica', 'estado', 'En un punto', 'At a pickup point'),
    ('situacion.entregado', 'logistica', 'estado', 'Entregado', 'Delivered'),
    ('situacion.devuelto', 'logistica', 'estado', 'Devuelto', 'Returned'),
    ('situacion.cancelado', 'logistica', 'estado', 'Cancelado', 'Cancelled'),
    ('logistica_app.volver_envios', 'logistica', 'enlace', 'Volver a pedidos y envíos', 'Back to orders and shipments'),
    ('logistica_app.fases', 'logistica', 'etiqueta', 'Pasos del envío', 'Shipment steps'),
    ('logistica_app.fase.confirmar', 'logistica', 'etiqueta', 'Confirmar', 'Confirm'),
    ('logistica_app.fase.ruta', 'logistica', 'etiqueta', 'Asignar ruta', 'Assign route'),
    ('logistica_app.fase.cargar', 'logistica', 'etiqueta', 'Cargar', 'Load'),
    ('logistica_app.fase.salir', 'logistica', 'etiqueta', 'Sacar la ruta', 'Dispatch'),
    ('logistica_app.fase.entregar', 'logistica', 'etiqueta', 'Entregar', 'Deliver'),
    ('logistica_app.ahora.confirmar', 'logistica', 'titulo', 'Ahora toca confirmar el pedido', 'Now, confirm the order'),
    ('logistica_app.ahora.ruta', 'logistica', 'titulo', 'Ahora toca decidir quién lo lleva', 'Now, choose who takes it'),
    ('logistica_app.ahora.cargar', 'logistica', 'titulo', 'Ahora toca cargarlo', 'Now, load it'),
    ('logistica_app.ahora.salir', 'logistica', 'titulo', 'Ahora toca sacar la ruta', 'Now, dispatch the route'),
    ('logistica_app.ahora.entregar', 'logistica', 'titulo', 'Está en reparto: toca entregarlo', 'Out for delivery: deliver it'),
    ('logistica_app.ahora.dejar', 'logistica', 'titulo', 'Está en reparto: toca dejarlo en el punto', 'Out for delivery: leave it at the pickup point'),
    ('logistica_app.ahora.terminar', 'logistica', 'titulo', 'El envío está hecho', 'The shipment is done'),
    ('logistica_app.paso.confirmar', 'logistica', 'parrafo', 'Al confirmarlo se descuenta del almacén y ya se puede repartir.', 'Confirming takes it out of stock and makes it ready to deliver.'),
    ('logistica_app.paso.ruta_futura', 'logistica', 'parrafo', 'El cliente quiere que se recoja el {fecha}. Ese día podrás darle una ruta. Si hace falta antes, cambia el día en Otras opciones.', 'The customer wants it picked up on {fecha}. You can assign a route that day. If needed earlier, change the day in Other options.'),
    ('logistica_app.paso.recoger', 'logistica', 'parrafo', 'La furgoneta {matricula} pasa a por él: {origen}.', 'Van {matricula} picks it up at {origen}.'),
    ('logistica_app.paso.cargar', 'logistica', 'parrafo', 'Mete el paquete en la furgoneta {matricula} y márcalo.', 'Put the parcel in van {matricula} and mark it.'),
    ('logistica_app.paso.salir', 'logistica', 'parrafo', 'La ruta de {repartidor} sale con todo lo que ya está cargado.', 'The route of {repartidor} leaves with everything already loaded.'),
    ('logistica_app.paso.dejar', 'logistica', 'parrafo', 'El repartidor lo deja en {punto}. Allí lo recoge el cliente.', 'The driver leaves it at {punto}, where the customer collects it.'),
    ('logistica_app.paso.entregar', 'logistica', 'parrafo', 'Lo normal es que lo marque el repartidor. Si lo haces tú, pide al cliente su código, su DNI y su firma.', 'The driver usually does this. If you do it, ask the customer for their code, ID and signature.'),
    ('logistica_app.paso.terminar', 'logistica', 'parrafo', 'Si {repartidor} ya ha vuelto al almacén, termina su ruta para que pueda hacer otra.', 'If {repartidor} is back at the warehouse, finish the route so they can take another one.'),
    ('logistica_app.paso.nada.sin_pagar', 'logistica', 'parrafo', 'El cliente todavía no lo ha pagado. Cuando pague, aparecerá en Por confirmar o en Sin ruta.', 'The customer has not paid yet. Once paid, it will appear under To confirm or No route.'),
    ('logistica_app.paso.nada.preparado', 'logistica', 'parrafo', 'Su ruta sale el {fecha}. Ese día podrás cargarlo.', 'Its route leaves on {fecha}. You can load it that day.'),
    ('logistica_app.paso.nada.en_punto', 'logistica', 'parrafo', 'Espera al cliente en {punto}. Teléfono del punto: {telefono}', 'Waiting for the customer at {punto}. Pickup point phone: {telefono}'),
    ('logistica_app.paso.nada.entregado', 'logistica', 'parrafo', 'No queda nada que hacer.', 'Nothing left to do.'),
    ('logistica_app.paso.nada.devuelto', 'logistica', 'parrafo', 'Ha vuelto al almacén. El reembolso está en Devoluciones.', 'It is back at the warehouse. The refund is under Returns.'),
    ('logistica_app.paso.nada.cancelado', 'logistica', 'parrafo', 'No hay que repartirlo.', 'It must not be delivered.'),
    ('logistica_app.boton.confirmar', 'logistica', 'boton', 'Confirmar el pedido', 'Confirm the order'),
    ('logistica_app.boton.cargar', 'logistica', 'boton', 'Ya está en la furgoneta', 'It is in the van'),
    ('logistica_app.boton.salir', 'logistica', 'boton', 'Sacar la ruta a la calle', 'Dispatch the route'),
    ('logistica_app.boton.entregar', 'logistica', 'boton', 'Marcar como entregado', 'Mark as delivered'),
    ('logistica_app.boton.dejar', 'logistica', 'boton', 'Ya está en el punto', 'It is at the pickup point'),
    ('logistica_app.boton.terminar', 'logistica', 'boton', 'Terminar la ruta', 'Finish the route'),
    ('logistica_app.hecho.confirmar', 'logistica', 'mensaje', 'Pedido confirmado.', 'Order confirmed.'),
    ('logistica_app.hecho.cargar', 'logistica', 'mensaje', 'Paquete en la furgoneta.', 'Parcel in the van.'),
    ('logistica_app.hecho.salir', 'logistica', 'mensaje', 'La ruta ya está en la calle.', 'The route is on the road.'),
    ('logistica_app.hecho.entregar', 'logistica', 'mensaje', 'Envío entregado.', 'Shipment delivered.'),
    ('logistica_app.hecho.dejar', 'logistica', 'mensaje', 'Paquete en el punto de recogida.', 'Parcel at the pickup point.'),
    ('logistica_app.hecho.terminar', 'logistica', 'mensaje', 'Ruta terminada.', 'Route finished.'),
    ('logistica_app.hecho.fallida', 'logistica', 'mensaje', 'Entrega fallida apuntada. El paquete sigue en la ruta.', 'Failed delivery recorded. The parcel stays on the route.'),
    ('logistica_app.hecho.recogida', 'logistica', 'mensaje', 'Día de recogida cambiado.', 'Pickup day changed.'),
    ('logistica_app.hecho.cancelar', 'logistica', 'mensaje', 'Pedido cancelado.', 'Order cancelled.'),
    ('logistica_app.codigo', 'logistica', 'etiqueta', 'Código del cliente (4 cifras)', 'Customer code (4 digits)'),
    ('logistica_app.dni', 'logistica', 'etiqueta', 'DNI de quien lo recibe', 'ID of the recipient'),
    ('logistica_app.entrega.falta', 'logistica', 'error', 'Faltan el código, el DNI o la firma.', 'The code, the ID or the signature is missing.'),
    ('logistica_app.datos', 'logistica', 'titulo', 'Datos del envío', 'Shipment details'),
    ('logistica_app.para', 'logistica', 'etiqueta', 'Para', 'For'),
    ('logistica_app.punto', 'logistica', 'etiqueta', 'Punto de recogida', 'Pickup point'),
    ('logistica_app.origen', 'logistica', 'etiqueta', 'Se recoge en', 'Picked up at'),
    ('logistica_app.recogida', 'logistica', 'etiqueta', 'Día de recogida', 'Pickup day'),
    ('logistica_app.pedido', 'logistica', 'etiqueta', 'Tipo', 'Type'),
    ('logistica_app.contenido', 'logistica', 'etiqueta', 'Contenido', 'Contents'),
    ('logistica_app.peso', 'logistica', 'etiqueta', 'Peso', 'Weight'),
    ('logistica_app.repartidor', 'logistica', 'titulo', 'Quién lo lleva', 'Who is taking it'),
    ('logistica_app.historial', 'logistica', 'titulo', 'Historial', 'History'),
    ('logistica_app.incidencia', 'logistica', 'mensaje', 'No se pudo entregar: {motivo}', 'Could not be delivered: {motivo}'),
    ('logistica_app.mas', 'logistica', 'boton', 'Otras opciones', 'Other options'),
    ('logistica_app.fallida', 'logistica', 'titulo', 'No se ha podido entregar', 'It could not be delivered'),
    ('logistica_app.fallida.motivo', 'logistica', 'etiqueta', 'Qué ha pasado', 'What happened'),
    ('logistica_app.fallida.nota', 'logistica', 'etiqueta', 'Nota (opcional)', 'Note (optional)'),
    ('logistica_app.fallida.boton', 'logistica', 'boton', 'Apuntar entrega fallida', 'Record failed delivery'),
    ('logistica_app.recogida.cambiar', 'logistica', 'titulo', 'Cambiar el día de recogida', 'Change the pickup day'),
    ('logistica_app.recogida.franja', 'logistica', 'etiqueta', 'Franja', 'Time slot'),
    ('logistica_app.recogida.boton', 'logistica', 'boton', 'Cambiar el día', 'Change the day'),
    ('logistica_app.cancelar', 'logistica', 'boton', 'Cancelar el pedido', 'Cancel the order'),
    ('logistica_app.cancelar.titulo', 'logistica', 'titulo', '¿Cancelar el pedido de {numero}?', 'Cancel the order for {numero}?'),
    ('logistica_app.cancelar.texto', 'logistica', 'parrafo', 'Se cancela el pedido entero y, si se pagó con tarjeta, se devuelve el dinero. No se puede deshacer.', 'The whole order is cancelled and, if paid by card, refunded. This cannot be undone.'),
    ('elegir_ruta.quien', 'logistica', 'etiqueta', 'Quién lo lleva', 'Who takes it'),
    ('elegir_ruta.con', 'logistica', 'etiqueta', '{repartidor}, ya tiene ruta (paradas: {n})', '{repartidor}, already has a route (stops: {n})'),
    ('elegir_ruta.libre', 'logistica', 'etiqueta', '{repartidor}, libre', '{repartidor}, free'),
    ('elegir_ruta.furgoneta', 'logistica', 'etiqueta', 'Furgoneta', 'Van'),
    ('elegir_ruta.boton', 'logistica', 'boton', 'Asignar ({n})', 'Assign ({n})'),
    ('elegir_ruta.nadie', 'logistica', 'mensaje', 'No queda ningún repartidor con furgoneta libre. Termina una ruta o da de alta a alguien.', 'No driver with a free van is left. Finish a route or add someone.'),
    ('elegir_ruta.hecho', 'logistica', 'mensaje', 'Ya tiene ruta.', 'Route assigned.'),
    ('elegir_ruta.a_medias', 'logistica', 'error', 'Solo se han podido asignar {n} de {total}.', 'Only {n} of {total} could be assigned.'),
    ('rutas_app.sin_ruta', 'logistica', 'titulo', 'Sin ruta: {n}', 'Without a route: {n}'),
    ('rutas_app.todo_repartido', 'logistica', 'mensaje', 'Todo tiene ruta para este día.', 'Everything has a route for this day.'),
    ('rutas_app.solo', 'logistica', 'parrafo', 'Automático: reparte todo entre quienes están libres por el camino más corto.', 'Automatic: shares everything among the free drivers by the shortest way.'),
    ('rutas_app.solo.boton', 'logistica', 'boton', 'Repartir todo ({n})', 'Assign all ({n})'),
    ('rutas_app.solo.hecho', 'logistica', 'mensaje', 'Envíos con ruta: {n}.', 'Shipments assigned: {n}.'),
    ('rutas_app.solo.hecho_fuera', 'logistica', 'mensaje', 'Envíos con ruta: {n}. Se han quedado fuera: {fuera}', 'Shipments assigned: {n}. Left out: {fuera}'),
    ('rutas_app.a_mano', 'logistica', 'parrafo', 'A mano: marca los envíos en la lista y elige quién los lleva.', 'By hand: tick the shipments in the list and choose who takes them.'),
    ('rutas_app.devolucion', 'logistica', 'etiqueta', 'devolución', 'return'),
    ('rutas_app.resumen', 'logistica', 'parrafo', 'Ruta {id}, furgoneta {matricula}. Entregas: {n}. Recorrido: {km} km.', 'Route {id}, van {matricula}. Deliveries: {n}. Distance: {km} km.'),
    ('rutas_app.paso.cargar', 'logistica', 'parrafo', 'Paquetes por cargar: {n}.', 'Parcels to load: {n}.'),
    ('rutas_app.paso.salir', 'logistica', 'parrafo', 'Todo cargado. Puede salir.', 'All loaded. Ready to go.'),
    ('rutas_app.paso.terminar', 'logistica', 'parrafo', 'Entregas que quedan: {quedan}. Cuando vuelva al almacén, termina la ruta.', 'Deliveries left: {quedan}. Finish the route when the van is back.'),
    ('rutas_app.boton.cargar', 'logistica', 'boton', 'Está todo cargado', 'Everything is loaded'),
    ('rutas_app.boton.salir', 'logistica', 'boton', 'Sacar a la calle', 'Dispatch'),
    ('rutas_app.boton.terminar', 'logistica', 'boton', 'Terminar la ruta', 'Finish the route'),
    ('rutas_app.hecho.cargar', 'logistica', 'mensaje', 'Furgoneta de {repartidor} cargada.', 'Van of {repartidor} loaded.'),
    ('rutas_app.hecho.salir', 'logistica', 'mensaje', '{repartidor} ya está en la calle.', '{repartidor} is on the road.'),
    ('rutas_app.hecho.terminar', 'logistica', 'mensaje', 'Ruta de {repartidor} terminada. Ya puede hacer otra.', 'Route of {repartidor} finished. They can take another one.'),
    ('rutas_app.hecho.quitar', 'logistica', 'mensaje', 'Quitado de la ruta.', 'Removed from the route.'),
    ('rutas_app.hecho.devolucion', 'logistica', 'mensaje', 'Devolución recogida.', 'Return collected.'),
    ('rutas_app.hecho.deshacer', 'logistica', 'mensaje', 'Ruta deshecha. Sus envíos vuelven a estar sin ruta.', 'Route undone. Its shipments have no route again.'),
    ('rutas_app.terminar.titulo', 'logistica', 'titulo', '¿Terminar la ruta de {repartidor}?', 'Finish the route of {repartidor}?'),
    ('rutas_app.terminar.mensaje', 'logistica', 'mensaje', 'Entregas sin hacer: {n}. Volverán a estar sin ruta para llevarlas otro día.', 'Deliveries not done: {n}. They will be left without a route for another day.'),
    ('rutas_app.recoger_devolucion', 'logistica', 'boton', 'Ya está recogida', 'Collected'),
    ('rutas_app.quitar', 'logistica', 'boton', 'Quitar', 'Remove'),
    ('rutas_app.deshacer', 'logistica', 'boton', 'Deshacer esta ruta', 'Undo this route'),
    ('rutas_app.deshacer.titulo', 'logistica', 'titulo', '¿Deshacer la ruta de {repartidor}?', 'Undo the route of {repartidor}?'),
    ('rutas_app.deshacer.mensaje', 'logistica', 'mensaje', 'Sus envíos vuelven a quedar sin ruta. No se cancela ninguno.', 'Its shipments go back to having no route. None is cancelled.'),
    ('rutas_app.ajustar', 'logistica', 'enlace', 'Ordenar paradas, cambiar de repartidor o llevar furgonetas al taller', 'Reorder stops, change driver or send vans to the garage'),
    ('repartidores.titulo', 'logistica', 'menu', 'Repartidores', 'Drivers'),
    ('repartidores.nuevo', 'logistica', 'boton', 'Dar de alta un repartidor', 'Add a driver'),
    ('repartidores.editar', 'logistica', 'titulo', 'Datos de {nombre}', 'Details of {nombre}'),
    ('repartidores.apellidos', 'logistica', 'etiqueta', 'Apellidos', 'Surname'),
    ('repartidores.dni', 'logistica', 'etiqueta', 'DNI o NIE (opcional)', 'ID number (optional)'),
    ('repartidores.cuenta', 'logistica', 'etiqueta', 'Cuenta amaSón', 'amaSón account'),
    ('repartidores.cuenta.ayuda', 'logistica', 'ayuda', 'Solo lo de delante de @amason.com. Es con lo que entra.', 'Only the part before @amason.com. They sign in with it.'),
    ('repartidores.password', 'logistica', 'etiqueta', 'Contraseña provisional', 'Temporary password'),
    ('repartidores.password.ayuda', 'logistica', 'ayuda', 'Al menos 8 caracteres, con letras y números. La cambiará al entrar.', 'At least 8 characters, with letters and numbers. They change it when signing in.'),
    ('repartidores.alta', 'logistica', 'boton', 'Dar de alta', 'Add'),
    ('repartidores.creado', 'logistica', 'mensaje', '{nombre} ya está de alta.', '{nombre} has been added.'),
    ('repartidores.guardado', 'logistica', 'mensaje', 'Cambios de {nombre} guardados.', 'Changes to {nombre} saved.'),
    ('repartidores.vacio', 'logistica', 'mensaje', 'Todavía no hay repartidores.', 'There are no drivers yet.'),
    ('repartidores.en_calle', 'logistica', 'mensaje', 'En la calle con la {matricula}, ruta {id}', 'On the road with {matricula}, route {id}'),
    ('repartidores.con_ruta', 'logistica', 'mensaje', 'Hoy sale con la {matricula}, ruta {id}', 'Leaving today with {matricula}, route {id}'),
    ('repartidores.avisos', 'logistica', 'mensaje', 'Avisos sin leer: {n}', 'Unread messages: {n}'),
    ('repartidores.hoy', 'logistica', 'etiqueta', 'Hoy', 'Today'),
    ('repartidores.trabaja', 'logistica', 'etiqueta', 'Trabaja', 'Working'),
    ('repartidores.cambiar', 'logistica', 'boton', 'Cambiar datos', 'Edit details'),
    ('repartidores.dar_baja', 'logistica', 'boton', 'Dar de baja', 'Deactivate'),
    ('repartidores.dar_alta', 'logistica', 'boton', 'Volver a dar de alta', 'Reactivate'),
    ('repartidores.baja.titulo', 'logistica', 'titulo', '¿Dar de baja a {nombre}?', 'Deactivate {nombre}?'),
    ('repartidores.baja.mensaje', 'logistica', 'mensaje', 'No podrá entrar ni tendrá rutas. Lo puedes volver a dar de alta.', 'They will not be able to sign in or take routes. You can reactivate them.');

-- Se pasa todo a las tablas de textos
INSERT IGNORE INTO texto (clave, id_pantalla, tipo)
SELECT t.clave, p.id_pantalla, t.tipo FROM t_texto t LEFT JOIN pantalla p ON p.codigo = t.pantalla;

INSERT IGNORE INTO texto_traduccion (id_texto, id_idioma, valor, revisado)
SELECT x.id_texto, i.id_idioma, IF(i.codigo = 'es', t.es, t.en), TRUE
FROM t_texto t JOIN texto x ON x.clave = t.clave JOIN idioma i ON i.codigo IN ('es', 'en');

DROP TEMPORARY TABLE t_texto;
