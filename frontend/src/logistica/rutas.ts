import { inject } from '@angular/core';
import { CanActivateFn, Router, Routes } from '@angular/router';
import { conPermiso, sinSesion } from '../app/core/guards';
import { SesionServicio } from '../app/core/sesion';
import { Marco } from './marco';

/** Solo entra quien lleva logística; la API lo comprueba en cada petición. */
const soloLogistica: CanActivateFn = (_, estado) => {
  const sesion = inject(SesionServicio);
  const router = inject(Router);
  if (!sesion.conSesion()) return router.createUrlTree(['/acceso'], { queryParams: { volver: estado.url } });
  return (sesion.tienePermiso('rutas') && sesion.tienePermiso('paquetes')) || router.parseUrl('/sin-permiso');
};

export const rutasLogistica: Routes = [
  { path: 'acceso', title: 'logistica_app.titulo', canActivate: [sinSesion], loadComponent: () => import('../app/paginas/acceso/acceso').then((m) => m.Acceso) },
  { path: 'restablecer', title: 'logistica_app.titulo', loadComponent: () => import('../app/paginas/acceso/recuperar').then((m) => m.Restablecer) },
  { path: 'sin-permiso', title: 'logistica_app.titulo', loadComponent: () => import('./sin-permiso').then((m) => m.SinPermiso) },
  {
    path: '',
    component: Marco,
    canActivate: [soloLogistica],
    children: [
      { path: '', pathMatch: 'full', title: 'logistica_app.hoy', loadComponent: () => import('./hoy').then((m) => m.Hoy) },
      { path: 'envios', title: 'logistica_app.envios', loadComponent: () => import('./envios').then((m) => m.Envios) },
      { path: 'envios/:numero', title: 'logistica_app.envios', loadComponent: () => import('./envio').then((m) => m.Envio) },
      { path: 'rutas', title: 'logistica_app.rutas', loadComponent: () => import('./rutas-dia').then((m) => m.Rutas) },
      { path: 'rutas/ajustar', title: 'rutas.titulo', loadComponent: () => import('../app/paginas/logistica/rutas-dia').then((m) => m.RutasDia) },
      { path: 'mapa', title: 'logistica_app.mapa', loadComponent: () => import('../app/paginas/logistica/mapa-logistica').then((m) => m.MapaLogistica) },
      { path: 'altas', pathMatch: 'full', redirectTo: 'altas/repartidores' },
      { path: 'altas/repartidores', title: 'repartidores.titulo', canActivate: [conPermiso('repartidores')], loadComponent: () => import('./repartidores').then((m) => m.Repartidores) },
      { path: 'altas/furgonetas', title: 'flota.titulo', canActivate: [conPermiso('vehiculos')], loadComponent: () => import('../app/paginas/logistica/flota').then((m) => m.Flota) },
      { path: 'altas/puntos', title: 'altas.titulo', canActivate: [conPermiso('puntos')], loadComponent: () => import('../app/paginas/colaboradores').then((m) => m.AltaPuntos) },
      { path: 'devoluciones', title: 'devoluciones.titulo', loadComponent: () => import('../app/paginas/logistica/devoluciones').then((m) => m.Devoluciones) },
      { path: 'entregas', title: 'pruebas.titulo', loadComponent: () => import('../app/paginas/logistica/rutas-dia').then((m) => m.PruebasEntrega) },
      // Direcciones de la web a las que llevan pantallas y correos compartidos
      { path: 'seguimiento/:numero', redirectTo: 'envios/:numero' },
      { path: 'logistica/pruebas-entrega', redirectTo: 'entregas' },
      { path: '**', redirectTo: '' },
    ],
  },
];
