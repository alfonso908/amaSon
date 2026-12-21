/**
 * Categorías del área de empleado y sus secciones, con el permiso que hace falta para cada una
 * (la API lo vuelve a comprobar). Una categoría solo se ve si se tiene alguna de sus secciones.
 * Inicio (el panel del día), el buscador, las alertas, el correo y los documentos no son categorías:
 * van fijos en la barra superior.
 */
export interface Seccion {
  ruta: string;
  texto: string;
  descripcion: string;
  permiso: string;
}

export interface Categoria {
  id: string;
  texto: string;
  descripcion: string;
  secciones: Seccion[];
}

export const CATEGORIAS: Categoria[] = [
  {
    id: 'ventas', texto: 'categoria.ventas', descripcion: 'categoria.ventas.texto',
    secciones: [
      { ruta: '/admin/pedidos', texto: 'admin.pedidos.titulo', descripcion: 'seccion.pedidos.texto', permiso: 'pedidos' },
      { ruta: '/admin/clientes', texto: 'admin.clientes.titulo', descripcion: 'seccion.clientes.texto', permiso: 'clientes' },
      { ruta: '/admin/empresas', texto: 'admin.empresas.titulo', descripcion: 'seccion.empresas.texto', permiso: 'empresas' },
      { ruta: '/admin/vendedores', texto: 'vendedores.titulo', descripcion: 'seccion.vendedores.texto', permiso: 'empresas' },
      { ruta: '/reclamaciones', texto: 'titulo.reclamaciones', descripcion: 'seccion.reclamaciones.texto', permiso: 'reclamaciones' },
    ],
  },
  {
    id: 'compras', texto: 'categoria.compras', descripcion: 'categoria.compras.texto',
    secciones: [
      { ruta: '/admin/productos', texto: 'admin.productos.titulo', descripcion: 'seccion.productos.texto', permiso: 'productos' },
      { ruta: '/admin/categorias', texto: 'admin.categorias.titulo', descripcion: 'seccion.categorias.texto', permiso: 'productos' },
      { ruta: '/admin/proveedores', texto: 'admin.proveedores.titulo', descripcion: 'seccion.proveedores.texto', permiso: 'proveedores' },
      { ruta: '/admin/compras', texto: 'seccion.compras', descripcion: 'seccion.compras.texto', permiso: 'proveedores' },
    ],
  },
  {
    id: 'contabilidad', texto: 'categoria.contabilidad', descripcion: 'categoria.contabilidad.texto',
    secciones: [
      { ruta: '/admin/albaranes', texto: 'admin.albaranes.titulo', descripcion: 'seccion.albaranes.texto', permiso: 'albaranes' },
      { ruta: '/admin/facturas', texto: 'admin.facturas.titulo', descripcion: 'seccion.facturas.texto', permiso: 'facturas' },
      { ruta: '/admin/pagos', texto: 'admin.pagos.titulo', descripcion: 'seccion.pagos.texto', permiso: 'pagos' },
      { ruta: '/admin/comisiones', texto: 'comisiones.titulo', descripcion: 'seccion.comisiones.texto', permiso: 'pagos' },
      { ruta: '/admin/informes', texto: 'oficina.informes.titulo', descripcion: 'seccion.informes.texto', permiso: 'informes' },
    ],
  },
  {
    id: 'logistica', texto: 'categoria.logistica', descripcion: 'categoria.logistica.texto',
    secciones: [
      { ruta: '/logistica', texto: 'mapa_logistica.titulo', descripcion: 'seccion.mapa.texto', permiso: 'rutas' },
      { ruta: '/logistica/rutas', texto: 'rutas.titulo', descripcion: 'seccion.rutas.texto', permiso: 'rutas' },
      { ruta: '/logistica/devoluciones', texto: 'devoluciones.titulo', descripcion: 'seccion.devoluciones.texto', permiso: 'rutas' },
      { ruta: '/logistica/pruebas-entrega', texto: 'pruebas.titulo', descripcion: 'seccion.pruebas.texto', permiso: 'paquetes' },
      { ruta: '/logistica/flota', texto: 'flota.titulo', descripcion: 'seccion.flota.texto', permiso: 'vehiculos' },
      { ruta: '/logistica/puntos', texto: 'altas.titulo', descripcion: 'seccion.puntos.texto', permiso: 'puntos' },
    ],
  },
  {
    id: 'administracion', texto: 'categoria.administracion', descripcion: 'categoria.administracion.texto',
    secciones: [
      { ruta: '/admin/empleados', texto: 'oficina.empleados.titulo', descripcion: 'seccion.empleados.texto', permiso: 'empleados' },
      { ruta: '/admin/solicitudes', texto: 'oficina.solicitudes.titulo', descripcion: 'seccion.solicitudes.texto', permiso: 'solicitudes' },
      { ruta: '/lista-confianza', texto: 'lista_confianza.titulo', descripcion: 'seccion.lista_confianza.texto', permiso: 'lista_confianza' },
      { ruta: '/admin/ajustes', texto: 'oficina.ajustes.titulo', descripcion: 'seccion.ajustes.texto', permiso: 'ajustes' },
      { ruta: '/admin/caja-negra', texto: 'oficina.caja.titulo', descripcion: 'seccion.caja_negra.texto', permiso: 'caja_negra' },
    ],
  },
];

/** La página resumen de una categoría. */
export const rutaCategoria = (c: Categoria): string => `/area/${c.id}`;

/** Las categorías con solo las secciones que permite tienePermiso; las que se quedan vacías no salen. */
export function categoriasVisibles(tienePermiso: (codigo: string) => boolean): Categoria[] {
  return CATEGORIAS.map((c) => ({ ...c, secciones: c.secciones.filter((s) => tienePermiso(s.permiso)) })).filter((c) => c.secciones.length);
}

/**
 * Dónde cae una dirección: su categoría y, si es una sección o una pantalla dentro de ella
 * (/admin/pedidos/12 está en Pedidos), esa sección. Gana la ruta más larga: /logistica/rutas no es el mapa.
 */
export function ubicar(url: string, categorias: Categoria[] = CATEGORIAS): { categoria: Categoria; seccion: Seccion | null } | null {
  const ruta = url.split(/[?#]/)[0].replace(/\/+$/, '') || '/';
  let mejor: { categoria: Categoria; seccion: Seccion | null } | null = null;
  for (const categoria of categorias) {
    if (ruta === rutaCategoria(categoria)) return { categoria, seccion: null };
    for (const seccion of categoria.secciones) {
      const dentro = ruta === seccion.ruta || ruta.startsWith(seccion.ruta + '/');
      if (dentro && (!mejor?.seccion || seccion.ruta.length > mejor.seccion.ruta.length)) mejor = { categoria, seccion };
    }
  }
  return mejor;
}
