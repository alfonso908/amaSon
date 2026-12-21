import { HttpErrorResponse, HttpInterceptorFn, HttpRequest } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { SesionServicio } from './sesion';

/** Además del token, dice en qué dirección está abierta la web, para volver a ella tras pagar y en los enlaces de los correos. */
const conToken = (req: HttpRequest<unknown>, token: string | null) =>
  req.clone({ setHeaders: { 'X-Direccion-Web': location.origin, ...(token && { Authorization: `Bearer ${token}` }) } });

/**
 * Añade el token a las peticiones a la API. Si caduca (401), lo renueva una vez y repite la petición;
 * si tampoco se puede renovar, cierra la sesión.
 */
export const interceptorSesion: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api/')) return next(req);
  const sesion = inject(SesionServicio);
  const esDeSesion = req.url.startsWith('/api/auth/login') || req.url.startsWith('/api/auth/refresh');

  return next(conToken(req, esDeSesion ? null : sesion.tokenAcceso)).pipe(
    catchError((error: unknown) => {
      if (!(error instanceof HttpErrorResponse) || error.status !== 401 || esDeSesion || !sesion.conSesion())
        return throwError(() => error);
      return sesion.refrescar().pipe(
        catchError((e: unknown) => {
          sesion.cerrar('/acceso');
          return throwError(() => e);
        }),
        switchMap((token) => next(conToken(req, token))),
      );
    }),
  );
};
