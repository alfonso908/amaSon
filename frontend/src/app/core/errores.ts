import { HttpErrorResponse } from '@angular/common/http';

/** Mensaje para el usuario a partir de un error de la API (ProblemDetails, con el mensaje en "title"). */
export function mensajeDeError(error: unknown, porDefecto = 'No se ha podido completar la acción. Inténtalo de nuevo.'): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) return 'No hay conexión con el servidor. Comprueba tu conexión e inténtalo de nuevo.';
    const titulo = (error.error as { title?: unknown } | null)?.title;
    if (typeof titulo === 'string' && titulo) return titulo;
    if (error.status >= 500) return 'Ha ocurrido un error inesperado. Inténtalo de nuevo más tarde.';
  }
  return porDefecto;
}
