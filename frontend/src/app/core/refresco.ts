import { DestroyRef, inject } from '@angular/core';

/** Repite algo mientras la pantalla está abierta y a la vista; al volver a la pestaña, lo hace en el momento. */
export function cadaSegundos(segundos: number, hacer: () => void): void {
  const siSeVe = () => {
    if (!document.hidden) hacer();
  };
  const reloj = setInterval(siSeVe, segundos * 1000);
  document.addEventListener('visibilitychange', siSeVe);
  inject(DestroyRef).onDestroy(() => {
    clearInterval(reloj);
    document.removeEventListener('visibilitychange', siSeVe);
  });
}
