import { Routes } from '@angular/router';
import { conPermiso, conRol, sinSesion, soloEmpleados } from './core/guards';
import { LayoutPublico } from './marco/layout-publico';
import { LayoutEmpleado } from './marco/layout-empleado';

/** Los títulos son claves de texto: los traduce TituloTraducido (core/textos.ts) y les añade "· amaSón". */
const proximamente = (titulo: string) => ({
  loadComponent: () => import('./paginas/publico/informativas').then((m) => m.Proximamente),
  data: { titulo },
});
const tienda = () => import('./paginas/tienda/tienda');
const compra = () => import('./paginas/tienda/compra');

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

      { path: 'cuenta', title: 'titulo.cuenta', canActivate: [conRol('cliente', 'empresa', 'punto_colaborador')], loadComponent: () => import('./paginas/cuenta').then((m) => m.Cuenta) },
      { path: 'cuenta/pedidos', title: 'titulo.mis_pedidos', canActivate: [conRol('cliente', 'empresa')], loadComponent: () => compra().then((m) => m.MisPedidos) },
      { path: 'cuenta/pedidos/:id', title: 'titulo.mis_pedidos', canActivate: [conRol('cliente', 'empresa')], loadComponent: () => compra().then((m) => m.MisPedidos) },

      { path: 'productos', title: 'titulo.productos', loadComponent: () => tienda().then((m) => m.Productos) },
      { path: 'productos/:id', title: 'titulo.producto', loadComponent: () => tienda().then((m) => m.FichaProducto) },
      { path: 'carrito', title: 'titulo.carrito', loadComponent: () => tienda().then((m) => m.Carrito) },
      { path: 'pedido', title: 'titulo.pedido', canActivate: [conRol('cliente', 'empresa')], loadComponent: () => compra().then((m) => m.Pedido) },
      { path: 'pedido/resultado', title: 'titulo.pedido_resultado', loadComponent: () => compra().then((m) => m.ResultadoPago) },
    ],
  },
  {
    path: '',
    component: LayoutEmpleado,
    canActivate: [soloEmpleados],
    children: [
      { path: 'empleado', title: 'titulo.empleado', loadComponent: () => import('./paginas/cuenta').then((m) => m.EmpleadoInicio) },
      { path: 'logistica', title: 'mapa_logistica.titulo', canActivate: [conPermiso('rutas')], loadComponent: () => import('./paginas/logistica/mapa-logistica').then((m) => m.MapaLogistica) },
      { path: 'correo', pathMatch: 'full', redirectTo: 'correo/entrada' },
      { path: 'correo/escribir', title: 'correo.escribir', canActivate: [conPermiso('correo')], loadComponent: () => import('./paginas/correo/escribir').then((m) => m.Escribir) },
      { path: 'correo/:carpeta', title: 'correo.titulo', canActivate: [conPermiso('correo')], loadComponent: () => import('./paginas/correo/bandeja').then((m) => m.Bandeja) },
      { path: 'correo/:carpeta/:id', title: 'correo.titulo', canActivate: [conPermiso('correo')], loadComponent: () => import('./paginas/correo/bandeja').then((m) => m.Bandeja) },
      { path: 'lista-confianza', title: 'lista_confianza.titulo', canActivate: [conPermiso('lista_confianza')], loadComponent: () => import('./paginas/correo/lista-confianza').then((m) => m.ListaConfianza) },
      { path: 'reparto', title: 'titulo.reparto', canActivate: [conRol('repartidor')], ...proximamente('proximamente.reparto') },
    ],
  },
  {
    path: '**',
    component: LayoutPublico,
    children: [{ path: '', title: 'no_encontrada.titulo', loadComponent: () => import('./paginas/publico/informativas').then((m) => m.NoEncontrada) }],
  },
];
