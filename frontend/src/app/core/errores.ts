import { HttpErrorResponse } from '@angular/common/http';
import { t } from './textos';

/**
 * Mensaje para el usuario a partir de un error de la API (ProblemDetails, con el mensaje en "title").
 * shortcut: los mensajes que escribe la propia API siguen en español; si hace falta, pasarlos también a claves de texto.
 */
export function mensajeDeError(error: unknown, porDefecto = t('comun.error.accion')): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) return t('comun.error.conexion');
    const titulo = (error.error as { title?: unknown } | null)?.title;
    if (typeof titulo === 'string' && titulo) return titulo;
    if (error.status >= 500) return t('comun.error.inesperado');
  }
  return porDefecto;
}
