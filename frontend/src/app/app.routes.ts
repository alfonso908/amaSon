import { Routes } from '@angular/router';
import { conCategoria, conPermiso, conRol, conSesion, sinSesion, soloEmpleados } from './core/guards';
import { CATEGORIAS } from './core/secciones';
import { LayoutPublico } from './marco/layout-publico';
import { LayoutEmpleado } from './marco/layout-empleado';

/** Los títulos son claves de texto: los traduce TituloTraducido (core/textos.ts) y les añade "· amaSón". */
const tienda = () => import('./paginas/tienda/tienda');
const compra = () => import('./paginas/tienda/compra');
const panel = () => import('./paginas/admin/panel');
const pedidos = () => import('./paginas/admin/pedidos');
const facturacion = () => import('./paginas/admin/facturacion');
const fichas = () => import('./paginas/admin/fichas');
const compras = () => import('./paginas/admin/compras');
const oficina = () => import('./paginas/oficina');
/** Pantalla de fichas: la misma para clientes, empresas, categorías, proveedores y productos. */
const ficha = (path: string, permiso: string) => ({
  path, title: `admin.${path.split('/')[1]}.titulo`, canActivate: [conPermiso(permiso)], data: { ficha: path.split('/')[1] },
  loadComponent: () => fichas().then((m) => m.Fichas),
});

export const routes: Routes = [
  {
    path: '',
    component: LayoutPublico,
    children: [
      { path: '', loadComponent: () => import('./paginas/publico/inicio').then((m) => m.Inicio) },
      { path: 'seguimiento', title: 'titulo.seguimiento', loadComponent: () => import('./paginas/publico/seguimiento').then((m) => m.Seguimiento) },
      { path: 'seguimiento/:numero', title: 'titulo.seguimiento', loadComponent: () => import('./paginas/publico/seguimiento').then((m) => m.Seguimiento) },
      { path: 'puntos', title: 'titulo.puntos', loadComponent: () => import('./paginas/publico/puntos').then((m) => m.Puntos) },
      { path: 'contacto', title: 'titulo.contacto', loadComponent: () => import('./paginas/publico/informativas').then((m) => m.Contacto) },
      { path: 'sobre-nosotros', title: 'titulo.sobre_nosotros', loadComponent: () => import('./paginas/publico/informativas').then((m) => m.SobreNosotros) },
      { path: 'privacidad', title: 'titulo.privacidad', loadComponent: () => import('./paginas/publico/legales').then((m) => m.Privacidad) },
      { path: 'terminos', title: 'titulo.terminos', loadComponent: () => import('./paginas/publico/legales').then((m) => m.Terminos) },

      { path: 'acceso', title: 'titulo.acceso', canActivate: [sinSesion], loadComponent: () => import('./paginas/acceso/acceso').then((m) => m.Acceso) },
      { path: 'registro', title: 'titulo.registro', canActivate: [sinSesion], loadComponent: () => import('./paginas/acceso/registro').then((m) => m.Registro) },
      { path: 'recuperar', title: 'titulo.recuperar', canActivate: [sinSesion], loadComponent: () => import('./paginas/acceso/recuperar').then((m) => m.Recuperar) },
      { path: 'restablecer', title: 'titulo.restablecer', loadComponent: () => import('./paginas/acceso/recuperar').then((m) => m.Restablecer) },

      { path: 'cuenta', title: 'titulo.cuenta', canActivate: [conRol('cliente', 'puntorecogida')], loadComponent: () => import('./paginas/cuenta').then((m) => m.Cuenta) },
      { path: 'cuenta/avisos', title: 'avisos.titulo', canActivate: [conRol('cliente')], loadComponent: () => import('./paginas/avisos').then((m) => m.Avisos) },
      { path: 'cuenta/empresa', title: 'empresa.titulo', canActivate: [conRol('cliente')], loadComponent: () => import('./paginas/colaboradores').then((m) => m.EmpresaFacturas) },
      { path: 'enviar', title: 'enviar.titulo', canActivate: [conRol('cliente')], loadComponent: () => import('./paginas/enviar').then((m) => m.Enviar) },
      { path: 'cuenta/vender', title: 'vender.titulo', canActivate: [conRol('cliente')], loadComponent: () => import('./paginas/vendedor').then((m) => m.Vender) },
      { path: 'punto', title: 'punto.titulo', canActivate: [conRol('puntorecogida')], loadComponent: () => import('./paginas/punto/punto').then((m) => m.Punto) },
      { path: 'cuenta/pedidos', title: 'titulo.mis_pedidos', canActivate: [conRol('cliente')], loadComponent: () => compra().then((m) => m.MisPedidos) },
      { path: 'cuenta/pedidos/:id', title: 'titulo.mis_pedidos', canActivate: [conRol('cliente')], loadComponent: () => compra().then((m) => m.MisPedidos) },

      { path: 'productos', title: 'titulo.productos', loadComponent: () => tienda().then((m) => m.Productos) },
      { path: 'productos/:id', title: 'titulo.producto', loadComponent: () => tienda().then((m) => m.FichaProducto) },
      { path: 'carrito', title: 'titulo.carrito', loadComponent: () => tienda().then((m) => m.Carrito) },
      { path: 'pedido', title: 'titulo.pedido', canActivate: [conRol('cliente')], loadComponent: () => compra().then((m) => m.Pedido) },
      { path: 'pedido/resultado', title: 'titulo.pedido_resultado', loadComponent: () => compra().then((m) => m.ResultadoPago) },
    ],
  },
  {
    path: '',
    component: LayoutEmpleado,
    canActivate: [soloEmpleados],
    children: [
      { path: 'empleado', title: 'titulo.cuenta', loadComponent: () => import('./paginas/cuenta').then((m) => m.EmpleadoInicio) },
      // Resumen de cada categoría (Ventas, Compras…): sus secciones salen en el menú de la izquierda
      ...CATEGORIAS.map((c) => ({
        path: `area/${c.id}`, title: c.texto, canActivate: [conCategoria(c.id)], data: { categoriaId: c.id },
        loadComponent: () => import('./paginas/area').then((m) => m.Area),
      })),
      { path: 'logistica', title: 'mapa_logistica.titulo', canActivate: [conPermiso('rutas')], loadComponent: () => import('./paginas/logistica/mapa-logistica').then((m) => m.MapaLogistica) },
      { path: 'logistica/rutas', title: 'rutas.titulo', canActivate: [conPermiso('rutas')], loadComponent: () => import('./paginas/logistica/rutas-dia').then((m) => m.RutasDia) },
      { path: 'logistica/devoluciones', title: 'devoluciones.titulo', canActivate: [conPermiso('rutas')], loadComponent: () => import('./paginas/logistica/devoluciones').then((m) => m.Devoluciones) },
      { path: 'logistica/flota', title: 'flota.titulo', canActivate: [conPermiso('vehiculos')], loadComponent: () => import('./paginas/logistica/flota').then((m) => m.Flota) },
      { path: 'logistica/puntos', title: 'altas.titulo', canActivate: [conPermiso('puntos')], loadComponent: () => import('./paginas/colaboradores').then((m) => m.AltaPuntos) },
      { path: 'logistica/pruebas-entrega', title: 'pruebas.titulo', canActivate: [conPermiso('paquetes')], loadComponent: () => import('./paginas/logistica/rutas-dia').then((m) => m.PruebasEntrega) },
      { path: 'correo', pathMatch: 'full', redirectTo: 'correo/entrada' },
      { path: 'correo/escribir', title: 'correo.escribir', canActivate: [conPermiso('correo')], loadComponent: () => import('./paginas/correo/escribir').then((m) => m.Escribir) },
      { path: 'correo/contactos', title: 'contactos.titulo', canActivate: [conPermiso('correo')], loadComponent: () => import('./paginas/correo/contactos').then((m) => m.ContactosCorreo) },
      { path: 'correo/:carpeta', title: 'correo.titulo', canActivate: [conPermiso('correo')], loadComponent: () => import('./paginas/correo/bandeja').then((m) => m.Bandeja) },
      { path: 'correo/:carpeta/:id', title: 'correo.titulo', canActivate: [conPermiso('correo')], loadComponent: () => import('./paginas/correo/bandeja').then((m) => m.Bandeja) },
      { path: 'lista-confianza', title: 'lista_confianza.titulo', canActivate: [conPermiso('lista_confianza')], loadComponent: () => import('./paginas/correo/lista-confianza').then((m) => m.ListaConfianza) },
      { path: 'admin', title: 'admin.panel.titulo', canActivate: [conPermiso('panel')], loadComponent: () => panel().then((m) => m.Panel) },
      { path: 'admin/buscar', title: 'admin.buscar.titulo', canActivate: [conPermiso('panel')], loadComponent: () => panel().then((m) => m.Buscar) },
      { path: 'admin/alertas', title: 'admin.alertas.titulo', canActivate: [conPermiso('panel')], loadComponent: () => panel().then((m) => m.Alertas) },
      { path: 'admin/pedidos', title: 'admin.pedidos.titulo', canActivate: [conPermiso('pedidos')], loadComponent: () => pedidos().then((m) => m.PedidosAdmin) },
      { path: 'admin/pedidos/nuevo', title: 'admin.pedidos.nuevo', canActivate: [conPermiso('pedidos', 'editar')], loadComponent: () => pedidos().then((m) => m.NuevoPedido) },
      { path: 'admin/pedidos/:id', title: 'admin.pedidos.titulo', canActivate: [conPermiso('pedidos')], loadComponent: () => pedidos().then((m) => m.PedidoAdminFicha) },
      { path: 'admin/albaranes', title: 'admin.albaranes.titulo', canActivate: [conPermiso('albaranes')], loadComponent: () => facturacion().then((m) => m.Albaranes) },
      { path: 'admin/albaranes/:id', title: 'admin.albaranes.titulo', canActivate: [conPermiso('albaranes')], loadComponent: () => facturacion().then((m) => m.AlbaranFicha) },
      { path: 'admin/facturas', title: 'admin.facturas.titulo', canActivate: [conPermiso('facturas')], loadComponent: () => facturacion().then((m) => m.Facturas) },
      { path: 'admin/facturas/nueva', title: 'factura_manual.titulo', canActivate: [conPermiso('facturas', 'editar')], loadComponent: () => facturacion().then((m) => m.FacturaManual) },
      { path: 'admin/facturas/:id', title: 'admin.facturas.titulo', canActivate: [conPermiso('facturas')], loadComponent: () => facturacion().then((m) => m.FacturaFicha) },
      { path: 'admin/pagos', title: 'admin.pagos.titulo', canActivate: [conPermiso('pagos')], loadComponent: () => facturacion().then((m) => m.Pagos) },
      { path: 'admin/comisiones', title: 'comisiones.titulo', canActivate: [conPermiso('pagos')], loadComponent: () => facturacion().then((m) => m.Comisiones) },
      ficha('admin/clientes', 'clientes'),
      ficha('admin/empresas', 'empresas'),
      { path: 'admin/vendedores', title: 'vendedores.titulo', canActivate: [conPermiso('empresas')], loadComponent: () => import('./paginas/admin/vendedores').then((m) => m.Vendedores) },
      ficha('admin/categorias', 'productos'),
      ficha('admin/proveedores', 'proveedores'),
      ficha('admin/productos', 'productos'),
      { path: 'admin/productos/:id', title: 'admin.productos.titulo', canActivate: [conPermiso('productos')], loadComponent: () => fichas().then((m) => m.ProductoAdminFicha) },
      { path: 'admin/compras', title: 'admin.compras.titulo', canActivate: [conPermiso('proveedores')], loadComponent: () => compras().then((m) => m.Compras) },
      { path: 'admin/compras/nueva', title: 'admin.compras.nueva', canActivate: [conPermiso('proveedores', 'editar')], loadComponent: () => compras().then((m) => m.NuevaCompra) },
      { path: 'admin/compras/:id', title: 'admin.compras.titulo', canActivate: [conPermiso('proveedores')], loadComponent: () => compras().then((m) => m.CompraFicha) },
      { path: 'admin/documentos', title: 'oficina.documentos.titulo', canActivate: [conPermiso('documentos')], loadComponent: () => oficina().then((m) => m.Documentos) },
      { path: 'admin/informes', title: 'oficina.informes.titulo', canActivate: [conPermiso('informes')], loadComponent: () => oficina().then((m) => m.Informes) },
      { path: 'admin/solicitudes', title: 'oficina.solicitudes.titulo', canActivate: [conPermiso('solicitudes')], loadComponent: () => oficina().then((m) => m.BandejaSolicitudes) },
      { path: 'admin/caja-negra', title: 'oficina.caja.titulo', canActivate: [conPermiso('caja_negra')], loadComponent: () => oficina().then((m) => m.CajaNegra) },
      { path: 'admin/empleados', title: 'oficina.empleados.titulo', canActivate: [conPermiso('empleados')], loadComponent: () => oficina().then((m) => m.Empleados) },
      { path: 'admin/empleados/:id', title: 'oficina.empleados.titulo', canActivate: [conPermiso('empleados')], loadComponent: () => oficina().then((m) => m.EmpleadoFicha) },
      { path: 'admin/ajustes', title: 'oficina.ajustes.titulo', canActivate: [conPermiso('ajustes')], loadComponent: () => oficina().then((m) => m.AjustesOficina) },
      { path: 'reclamaciones', title: 'titulo.reclamaciones', canActivate: [conPermiso('reclamaciones')], loadComponent: () => import('./paginas/reclamaciones').then((m) => m.Reclamaciones) },
      { path: 'reparto', title: 'titulo.reparto', canActivate: [conRol('repartidor')], loadComponent: () => import('./paginas/reparto/reparto').then((m) => m.Reparto) },
    ],
  },
  {
    path: '**',
    component: LayoutPublico,
    children: [{ path: '', title: 'no_encontrada.titulo', loadComponent: () => import('./paginas/publico/informativas').then((m) => m.NoEncontrada) }],
  },
];
