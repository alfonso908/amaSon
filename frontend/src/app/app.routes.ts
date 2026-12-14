import { Routes } from '@angular/router';
import { conPermiso, conRol, conSesion, sinSesion, soloEmpleados } from './core/guards';
import { LayoutPublico } from './marco/layout-publico';
import { LayoutEmpleado } from './marco/layout-empleado';

const proximamente = (titulo: string) => ({
  loadComponent: () => import('./paginas/publico/informativas').then((m) => m.Proximamente),
  data: { titulo },
});

export const routes: Routes = [
  {
    path: '',
    component: LayoutPublico,
    children: [
      { path: '', title: 'amaSón', loadComponent: () => import('./paginas/publico/inicio').then((m) => m.Inicio) },
      { path: 'seguimiento', title: 'Seguimiento · amaSón', loadComponent: () => import('./paginas/publico/seguimiento').then((m) => m.Seguimiento) },
      { path: 'seguimiento/:numero', title: 'Seguimiento · amaSón', loadComponent: () => import('./paginas/publico/seguimiento').then((m) => m.Seguimiento) },
      { path: 'puntos', title: 'Puntos de recogida · amaSón', loadComponent: () => import('./paginas/publico/puntos').then((m) => m.Puntos) },
      { path: 'contacto', title: 'Contacto · amaSón', loadComponent: () => import('./paginas/publico/informativas').then((m) => m.Contacto) },
      { path: 'sobre-nosotros', title: 'Sobre nosotros · amaSón', loadComponent: () => import('./paginas/publico/informativas').then((m) => m.SobreNosotros) },
      { path: 'privacidad', title: 'Política de privacidad · amaSón', loadComponent: () => import('./paginas/publico/legales').then((m) => m.Privacidad) },
      { path: 'terminos', title: 'Términos y condiciones · amaSón', loadComponent: () => import('./paginas/publico/legales').then((m) => m.Terminos) },

      { path: 'acceso', title: 'Iniciar sesión · amaSón', canActivate: [sinSesion], loadComponent: () => import('./paginas/acceso/acceso').then((m) => m.Acceso) },
      { path: 'registro', title: 'Crear cuenta · amaSón', canActivate: [sinSesion], loadComponent: () => import('./paginas/acceso/registro').then((m) => m.Registro) },
      { path: 'recuperar', title: 'Recuperar contraseña · amaSón', canActivate: [sinSesion], loadComponent: () => import('./paginas/acceso/recuperar').then((m) => m.Recuperar) },
      { path: 'restablecer', title: 'Nueva contraseña · amaSón', loadComponent: () => import('./paginas/acceso/recuperar').then((m) => m.Restablecer) },

      { path: 'cuenta', title: 'Mi cuenta · amaSón', canActivate: [conRol('cliente', 'empresa', 'punto_colaborador')], loadComponent: () => import('./paginas/cuenta').then((m) => m.Cuenta) },

      { path: 'productos', title: 'Productos · amaSón', loadComponent: () => import('./paginas/tienda/productos').then((m) => m.Productos) },
      { path: 'productos/:id', title: 'Productos · amaSón', loadComponent: () => import('./paginas/tienda/productos').then((m) => m.Productos) },
      { path: 'carrito', title: 'Carrito · amaSón', loadComponent: () => import('./paginas/tienda/carrito').then((m) => m.Carrito) },
      { path: 'tramitar', title: 'Tramitar pedido · amaSón', canActivate: [conSesion], loadComponent: () => import('./paginas/tienda/tramitar').then((m) => m.Tramitar) },
    ],
  },
  {
    path: '',
    component: LayoutEmpleado,
    canActivate: [soloEmpleados],
    children: [
      { path: 'empleado', title: 'Área de empleado · amaSón', loadComponent: () => import('./paginas/cuenta').then((m) => m.EmpleadoInicio) },
      { path: 'logistica', title: 'Mapa de logística · amaSón', canActivate: [conPermiso('rutas')], loadComponent: () => import('./paginas/logistica/mapa-logistica').then((m) => m.MapaLogistica) },
      { path: 'correo', pathMatch: 'full', redirectTo: 'correo/entrada' },
      { path: 'correo/escribir', title: 'Escribir correo · amaSón', canActivate: [conPermiso('correo')], loadComponent: () => import('./paginas/correo/escribir').then((m) => m.Escribir) },
      { path: 'correo/:carpeta', title: 'Correo · amaSón', canActivate: [conPermiso('correo')], loadComponent: () => import('./paginas/correo/bandeja').then((m) => m.Bandeja) },
      { path: 'correo/:carpeta/:id', title: 'Correo · amaSón', canActivate: [conPermiso('correo')], loadComponent: () => import('./paginas/correo/bandeja').then((m) => m.Bandeja) },
      { path: 'lista-confianza', title: 'Lista de confianza · amaSón', canActivate: [conPermiso('lista_confianza')], loadComponent: () => import('./paginas/correo/lista-confianza').then((m) => m.ListaConfianza) },
      { path: 'reclamaciones', title: 'Reclamaciones · amaSón', canActivate: [conPermiso('reclamaciones')], loadComponent: () => import('./paginas/reclamaciones').then((m) => m.Reclamaciones) },
      { path: 'reparto', title: 'Reparto · amaSón', canActivate: [conRol('repartidor')], ...proximamente('Mi ruta de hoy') },
    ],
  },
  {
    path: '**',
    component: LayoutPublico,
    children: [{ path: '', title: 'Página no encontrada · amaSón', loadComponent: () => import('./paginas/publico/informativas').then((m) => m.NoEncontrada) }],
  },
];
