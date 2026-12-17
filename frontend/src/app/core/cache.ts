import { HttpEvent, HttpInterceptorFn, HttpResponse } from '@angular/common/http';
import { of, tap } from 'rxjs';

/** Lo que tiene que estar siempre al día: sesión, correo, reparto y el mapa en tiempo real. */
const SIN_CACHE = ['/api/auth/', '/api/correo', '/api/reparto', '/api/logistica/mapa', '/api/logistica/simulador'];
const DURACION_MS = 10_000;

const guardadas = new Map<string, { hasta: number; respuesta: HttpResponse<unknown> }>();

/**
 * Volver a una pantalla vista hace menos de 10 s es inmediato: se enseña lo que se recibió entonces.
 * Cualquier cambio (POST, PUT, DELETE), también entrar o salir de la sesión, lo olvida todo, así que
 * después de guardar siempre se ve lo último.
 */
export const interceptorCache: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api/')) return next(req);
  if (req.method !== 'GET') {
    guardadas.clear();
    return next(req);
  }
  if (req.responseType !== 'json' || SIN_CACHE.some((p) => req.url.startsWith(p))) return next(req);

  const clave = req.urlWithParams;
  const guardada = guardadas.get(clave);
  // Copia: las pantallas editan a veces lo que reciben (formularios) y no debe quedarse en la caché
  if (guardada && guardada.hasta > Date.now()) return of(guardada.respuesta.clone({ body: structuredClone(guardada.respuesta.body) }));
  return next(req).pipe(
    tap((e: HttpEvent<unknown>) => {
      if (e instanceof HttpResponse && e.ok) guardadas.set(clave, { hasta: Date.now() + DURACION_MS, respuesta: e.clone({ body: structuredClone(e.body) }) });
    }),
  );
};
