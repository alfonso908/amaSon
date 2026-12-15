/** Secciones del área de empleado y el permiso que hace falta para cada una (la API lo vuelve a comprobar). */
export interface Seccion {
  ruta: string;
  texto: string;
  permiso: string;
}

export const SECCIONES: Seccion[] = [
  { ruta: '/admin', texto: 'admin.panel.titulo', permiso: 'panel' },
  { ruta: '/correo', texto: 'correo.titulo', permiso: 'correo' },
  { ruta: '/admin/pedidos', texto: 'admin.pedidos.titulo', permiso: 'pedidos' },
  { ruta: '/admin/albaranes', texto: 'admin.albaranes.titulo', permiso: 'albaranes' },
  { ruta: '/admin/facturas', texto: 'admin.facturas.titulo', permiso: 'facturas' },
  { ruta: '/admin/pagos', texto: 'admin.pagos.titulo', permiso: 'pagos' },
  { ruta: '/admin/clientes', texto: 'admin.clientes.titulo', permiso: 'clientes' },
  { ruta: '/admin/empresas', texto: 'admin.empresas.titulo', permiso: 'empresas' },
  { ruta: '/admin/productos', texto: 'admin.productos.titulo', permiso: 'productos' },
  { ruta: '/admin/categorias', texto: 'admin.categorias.titulo', permiso: 'productos' },
  { ruta: '/admin/proveedores', texto: 'admin.proveedores.titulo', permiso: 'proveedores' },
  { ruta: '/admin/compras', texto: 'admin.compras.titulo', permiso: 'proveedores' },
  { ruta: '/admin/alertas', texto: 'admin.alertas.titulo', permiso: 'panel' },
  { ruta: '/lista-confianza', texto: 'lista_confianza.titulo', permiso: 'lista_confianza' },
  { ruta: '/reclamaciones', texto: 'titulo.reclamaciones', permiso: 'reclamaciones' },
  { ruta: '/logistica', texto: 'mapa_logistica.titulo', permiso: 'rutas' },
  { ruta: '/logistica/rutas', texto: 'rutas.titulo', permiso: 'rutas' },
  { ruta: '/logistica/pruebas-entrega', texto: 'pruebas.titulo', permiso: 'paquetes' },
  { ruta: '/logistica/puntos', texto: 'altas.titulo', permiso: 'puntos' },
  { ruta: '/admin/solicitudes', texto: 'oficina.solicitudes.titulo', permiso: 'solicitudes' },
  { ruta: '/admin/documentos', texto: 'oficina.documentos.titulo', permiso: 'documentos' },
  { ruta: '/admin/informes', texto: 'oficina.informes.titulo', permiso: 'informes' },
  { ruta: '/admin/empleados', texto: 'oficina.empleados.titulo', permiso: 'empleados' },
  { ruta: '/admin/ajustes', texto: 'oficina.ajustes.titulo', permiso: 'ajustes' },
  { ruta: '/admin/caja-negra', texto: 'oficina.caja.titulo', permiso: 'caja_negra' },
];
