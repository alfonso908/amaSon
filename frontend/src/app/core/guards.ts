import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Nivel } from './modelos';
import { CATEGORIAS, categoriasVisibles } from './secciones';
import { SesionServicio } from './sesion';

/**
 * Guards de navegación. Solo evitan mostrar pantallas que no tocan:
 * la seguridad real está en la API, que comprueba cada petición.
 */

export const conSesion: CanActivateFn = (_, estado) => {
  const sesion = inject(SesionServicio);
  return sesion.conSesion() || inject(Router).createUrlTree(['/acceso'], { queryParams: { volver: estado.url } });
};

export const sinSesion: CanActivateFn = () => {
  const sesion = inject(SesionServicio);
  return !sesion.conSesion() || inject(Router).parseUrl(sesion.inicioDe());
};

export const conRol =
  (...roles: string[]): CanActivateFn =>
  (_, estado) => {
    const sesion = inject(SesionServicio);
    const router = inject(Router);
    if (!sesion.conSesion()) return router.createUrlTree(['/acceso'], { queryParams: { volver: estado.url } });
    return sesion.tieneRol(...roles) || router.parseUrl(sesion.inicioDe());
  };

export const soloEmpleados: CanActivateFn = (_, estado) => {
  const sesion = inject(SesionServicio);
  const router = inject(Router);
  if (!sesion.conSesion()) return router.createUrlTree(['/acceso'], { queryParams: { volver: estado.url } });
  return sesion.esEmpleado() || router.parseUrl(sesion.inicioDe());
};

/** El resumen de una categoría: hace falta poder abrir alguna de sus secciones. */
export const conCategoria =
  (id: string): CanActivateFn =>
  (ruta, estado) => {
    const sesion = inject(SesionServicio);
    const soloEmpleado = soloEmpleados(ruta, estado);
    if (soloEmpleado !== true) return soloEmpleado;
    if (categoriasVisibles((codigo) => sesion.tienePermiso(codigo)).some((c) => c.id === id)) return true;
    const permiso = CATEGORIAS.find((c) => c.id === id)?.secciones[0]?.permiso ?? id;
    return inject(Router).createUrlTree(['/empleado'], { queryParams: { sinPermiso: permiso } });
  };

/** Sin el permiso, vuelve al inicio del área de empleado, que explica qué permisos tiene. */
export const conPermiso =
  (codigo: string, nivel: Nivel = 'leer'): CanActivateFn =>
  (ruta, estado) => {
    const sesion = inject(SesionServicio);
    const soloEmpleado = soloEmpleados(ruta, estado);
    if (soloEmpleado !== true) return soloEmpleado;
    return sesion.tienePermiso(codigo, nivel) || inject(Router).createUrlTree(['/empleado'], { queryParams: { sinPermiso: codigo } });
  };
